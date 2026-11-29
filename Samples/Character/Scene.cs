using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Character;

/// <summary>
/// Holds everything the sample draws: the field built with <see cref="MeshPrimitives"/>, the
/// skinned character, and the state that describes where the character is and how it moves.
/// </summary>
internal sealed class Scene : IDisposable
{
	public const float FieldSize = 40f;

	private const float MoveSpeed = 4f;
	private const float FieldMargin = 0.5f;

	// The Mixamo character stands with its back to -Z after the loader's winding fix, so it walks
	// toward +Z. In its own space +X is its left and -X is its right.
	private static readonly Vector3 ModelForward = Vector3.UnitZ;

	/// <summary>
	/// The bone the sword is strapped to. The sword rides the spine so it follows the torso as
	/// the character animates.
	/// </summary>
	private const string SwordBoneName = "mixamorig:Spine2";

	/// <summary>
	/// How the sword hangs on the back, in character space. The pommel sits just above the head
	/// with the grip and crossguard stacked below it at the neck, and the blade drops diagonally
	/// across the back to the opposite knee, which is how the reference image carries it. +X is
	/// the character's left and -X its right; -Z is its back.
	/// </summary>
	private static readonly Vector3 SwordPommelAnchor = new(-0.18f, 1.85f, -0.18f);

	/// <summary>
	/// Lean of the blade away from vertical. Positive tips the tip toward +X, the character's
	/// left. The reference hangs the blade at roughly 10-12 degrees.
	/// </summary>
	private const float SwordTiltRadians = 0.20f;

	/// <summary>
	/// Length of the carried sword in world units. The character is about 1.75 units tall, and a
	/// greatsword on the back covers roughly three quarters of that.
	/// </summary>
	private const float SwordWorldLength = 1.40f;

	/// <summary>
	/// The character's facing angle around the Y axis, in radians.
	/// </summary>
	private float _facing;

	/// <summary>
	/// Sword geometry to mount space: grip to origin, scaled to the character, blade stood upright.
	/// </summary>
	private readonly Matrix _swordShape;

	/// <summary>
	/// Inverse of the spine bone's bind-pose transform, used to re-express the fixed mount in the
	/// bone's animated frame.
	/// </summary>
	private readonly Matrix _spineBindInverse;

	/// <summary>
	/// The fixed mount in bind-pose character space.
	/// </summary>
	private readonly Matrix _swordMount;

	/// <summary>
	/// Index of the spine bone, or -1 when the rig has no such bone.
	/// </summary>
	private readonly int _spineIndex;

	public Scene(
		GraphicsDevice device,
		DrModel characterModel,
		DrModel swordModel)
	{
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(characterModel);
		ArgumentNullException.ThrowIfNull(swordModel);

		Model = characterModel;
		Instance = new DrModelInstance(characterModel);
		Sword = swordModel;

		_spineIndex = FindBoneIndex(SwordBoneName);

		// A second instance stays at the bind pose, which gives the mount a stable reference frame
		// independent of whatever clip is playing.
		var bindInstance = new DrModelInstance(characterModel);
		_spineBindInverse = _spineIndex >= 0
			? Matrix.Invert(bindInstance.AbsoluteBoneTransforms[_spineIndex])
			: Matrix.Identity;

		// Scale the sword's blade to a realistic carried length rather than deriving it from the
		// character's bounds, which are inflated by the T-pose and by sphere bounds in this rig.
		float swordLength = MeasureLength(swordModel);
		float scale = swordLength > 0f ? SwordWorldLength / swordLength : 1f;

		Matrix nodeTransform = GetMeshLocalTransform(swordModel);
		Matrix gripToOrigin = GetSwordHiltOffset(swordModel);

		// Grip end to the origin in raw mesh units, scaled, the blade stood upright, then turned
		// over so the pommel is up, tilted across the back and moved onto the shoulder.
		_swordShape =
			gripToOrigin
			* Matrix.CreateScale(scale)
			* nodeTransform
			* Matrix.CreateRotationZ(MathHelper.Pi + SwordTiltRadians);

		_swordMount =
			_swordShape
			* Matrix.CreateTranslation(SwordPommelAnchor);

		// The field is a wireframe grid so the ground reads as an outline without hiding the
		// character behind a solid plane.
		Field = MeshPrimitives.CreatePlaneLines(device, FieldSize, FieldSize, segmentsX: 40, segmentsZ: 40);
		Field.Material = new DrMaterial
		{
			Name = "Field",
			BaseColorFactor = new Vector4(0.35f, 0.55f, 0.35f, 1f)
		};
	}

	/// <summary>
	/// Gets the character model.
	/// </summary>
	public DrModel Model { get; }

	/// <summary>
	/// Gets the character instance whose pose is animated.
	/// </summary>
	public DrModelInstance Instance { get; }

	/// <summary>
	/// Gets the field mesh part.
	/// </summary>
	public DrModelMeshPart Field { get; }

	/// <summary>
	/// Gets the sword model carried on the character's back.
	/// </summary>
	public DrModel Sword { get; }

	/// <summary>
	/// Gets the character's position on the field. The Y component is always zero; use
	/// <see cref="Height"/> for the vertical offset.
	/// </summary>
	public Vector3 Position { get; private set; }

	/// <summary>
	/// Gets or sets the character's height above the field, used while jumping.
	/// </summary>
	public float Height { get; set; }

	/// <summary>
	/// Gets the character's facing direction in world space.
	/// </summary>
	public Vector3 Forward => Vector3.TransformNormal(ModelForward, Matrix.CreateRotationY(_facing));

	/// <summary>
	/// Gets a value indicating whether the character moved this frame.
	/// </summary>
	public bool IsMoving { get; private set; }

	/// <summary>
	/// Draws the field, the character and the sword through the renderer. The renderer must have
	/// a frame open, that is, it must be called between <see cref="Renderer.BeginFrame"/> and
	/// <see cref="Renderer.EndFrame"/>.
	/// </summary>
	public void Draw(Renderer renderer)
	{
		ArgumentNullException.ThrowIfNull(renderer);

		renderer.DrawPart(Field, Matrix.Identity);
		renderer.DrawInstance(Instance);
		DrawSword(renderer);
	}

	/// <summary>
	/// Draws the sword rigidly attached to its carrier bone, so it follows the posed spine.
	/// </summary>
	private void DrawSword(Renderer renderer)
	{
		Matrix world = GetSwordWorld();

		foreach (DrModelMesh mesh in Sword.Meshes)
		{
			foreach (DrModelMeshPart part in mesh.MeshParts)
			{
				renderer.DrawPart(part, world);
			}
		}
	}

	/// <summary>
	/// Gets the sword's world matrix. The mount is defined once in bind-pose character space, so
	/// each frame it is re-expressed through the spine bone's current pose. That keeps the sword
	/// glued to the back without having to hand-tune values in the bone's rotated local frame.
	/// </summary>
	private Matrix GetSwordWorld()
	{
		if (_spineIndex < 0)
		{
			// No spine to hang it from; lay it near the character rather than at the origin.
			return _swordMount
				* Matrix.CreateRotationY(_facing)
				* Matrix.CreateTranslation(Position + Vector3.Up * Height);
		}

		Matrix spinePose = Instance.AbsoluteBoneTransforms[_spineIndex];

		// boneAtBindToBoneNow maps bind-pose character space into the current posed space.
		Matrix bindToPosed = _spineBindInverse * spinePose;

		return _swordMount * bindToPosed;
	}

	/// <summary>
	/// Gets the local transform of a single-node model, so its authored orientation is preserved.
	/// </summary>
	private static Matrix GetMeshLocalTransform(DrModel model)
	{
		foreach (DrModelMesh mesh in model.Meshes)
		{
			DrModelBone? bone = mesh.ParentBone;

			if (bone is not null)
			{
				return bone.Transform;
			}
		}

		return Matrix.Identity;
	}

	/// <summary>
	/// Gets a translation that moves the model origin to the grip. On a sword the guard, grip and
	/// pommel are all at the end where the mesh widens, which for this asset is the positive end
	/// of the longest axis. Returns identity when the mesh gives nothing to measure.
	/// </summary>
	private static Matrix GetSwordHiltOffset(DrModel model)
	{
		if (!TryGetBounds(model, out BoundingBox bounds))
		{
			return Matrix.Identity;
		}

		Vector3 size = bounds.Max - bounds.Min;
		Vector3 center = (bounds.Min + bounds.Max) * 0.5f;

		if (size.Z >= size.X && size.Z >= size.Y)
		{
			return Matrix.CreateTranslation(-center.X, -center.Y, -bounds.Max.Z);
		}

		if (size.Y >= size.X)
		{
			return Matrix.CreateTranslation(-center.X, -bounds.Max.Y, -center.Z);
		}

		return Matrix.CreateTranslation(-bounds.Max.X, -center.Y, -center.Z);
	}

	/// <summary>
	/// Finds a bone by name, or returns -1 when the model has no such bone.
	/// </summary>
	private int FindBoneIndex(string name)
	{
		foreach (DrModelBone bone in Model.Bones)
		{
			if (string.Equals(bone.Name, name, StringComparison.Ordinal))
			{
				return bone.Index;
			}
		}

		return -1;
	}

	/// <summary>
	/// Measures a model's vertical extent from the union of its mesh bounds.
	/// </summary>
	private static float MeasureHeight(DrModel model)
	{
		if (!TryGetBounds(model, out BoundingBox bounds))
		{
			return 1f;
		}

		return bounds.Max.Y - bounds.Min.Y;
	}

	/// <summary>
	/// Measures a model's longest axis, which is the blade direction for a sword.
	/// </summary>
	private static float MeasureLength(DrModel model)
	{
		if (!TryGetBounds(model, out BoundingBox bounds))
		{
			return 1f;
		}

		Vector3 size = bounds.Max - bounds.Min;
		return MathF.Max(size.X, MathF.Max(size.Y, size.Z));
	}

	/// <summary>
	/// Unions the bounds of every mesh part in the model.
	/// </summary>
	private static bool TryGetBounds(DrModel model, out BoundingBox bounds)
	{
		bounds = default;
		bool found = false;

		foreach (DrModelMesh mesh in model.Meshes)
		{
			foreach (DrModelMeshPart part in mesh.MeshParts)
			{
				BoundingSphere sphere = part.BoundingSphere;
				BoundingBox partBounds = BoundingBox.CreateFromSphere(sphere);

				bounds = found ? BoundingBox.CreateMerged(bounds, partBounds) : partBounds;
				found = true;
			}
		}

		return found;
	}

	/// <summary>
	/// Turns the character by the given angle in radians.
	/// </summary>
	public void Turn(float angle)
	{
		_facing += angle;
	}

	/// <summary>
	/// Moves the character relative to its facing. The input has Y for forward and X for strafe
	/// right.
	/// </summary>
	public void Move(Vector2 input, float deltaSeconds)
	{
		IsMoving = input != Vector2.Zero;

		if (!IsMoving)
		{
			return;
		}

		input.Normalize();

		Vector3 forward = Forward;
		Vector3 right = Vector3.Cross(Vector3.Up, forward);

		Position += (forward * input.Y + right * input.X) * (MoveSpeed * deltaSeconds);

		float limit = FieldSize * 0.5f - FieldMargin;
		Position = new Vector3(
			Math.Clamp(Position.X, -limit, limit),
			0f,
			Math.Clamp(Position.Z, -limit, limit));
	}

	/// <summary>
	/// Writes the character's position and facing into the root bone. Call after the animation
	/// controller samples the clip so movement and animation compose.
	/// </summary>
	public void ApplyTransform()
	{
		if (Model.Root is not { } root)
		{
			return;
		}

		Matrix transform =
			Matrix.CreateRotationY(_facing)
			* Matrix.CreateTranslation(Position + Vector3.Up * Height);

		Instance.SetLocalTransform(root.Index, transform);
	}

	public void Dispose()
	{
		Field.Dispose();

		foreach (DrModelMesh mesh in Model.Meshes)
		{
			mesh.Dispose();
		}

		foreach (DrModelMesh mesh in Sword.Meshes)
		{
			mesh.Dispose();
		}
	}
}
