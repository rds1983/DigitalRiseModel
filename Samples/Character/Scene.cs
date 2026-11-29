using DigitalRiseModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Character;

/// <summary>
/// Holds everything the sample draws: the field built with <see cref="MeshPrimitives"/>, the
/// skinned character, the sword mounted on the spine or held in the right hand, and the state
/// that describes where the character is and how it moves.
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
	/// The bone the sword rides while sheathed on the back. Matches the tutorial's <c>StepX</c>
	/// sample, which mounts the sheathed sword to <c>mixamorig:Spine</c>.
	/// </summary>
	private const string SwordBoneName = "mixamorig:Spine";

	/// <summary>
	/// The bone the sword is held in while drawn.
	/// </summary>
	private const string SwordHandBoneName = "mixamorig:RightHand";

	/// <summary>
	/// Sword mount while sheathed on the back, relative to the spine bone. Copied from the
	/// tutorial's <c>StepX</c> sample: offset (-12, 0, -20), 16x scale and a 180 degree turn about
	/// Z so the pommel rises above the shoulder and the blade crosses the back.
	/// </summary>
	private static readonly Matrix SwordSheathedMount =
		ToMatrix(new Vector3(-12f, 0f, -20f), new Vector3(16f), 0f, 0f, 180f);

	/// <summary>
	/// Sword mount while drawn in the right hand, relative to the hand bone. Copied from the
	/// tutorial's <c>StepX</c> sample: offset (50, 0, 0), 16x scale and a 270 degree turn about Z.
	/// </summary>
	private static readonly Matrix SwordDrawnMount =
		ToMatrix(new Vector3(50f, 0f, 0f), new Vector3(16f), 0f, 0f, 270f);

	/// <summary>
	/// The sword mesh's own node transform, kept separate because the sword is drawn as a static
	/// part whose world matrix must include the authored orientation.
	/// </summary>
	private readonly Matrix _swordNodeTransform;

	/// <summary>
	/// Index of the spine bone, or -1 when the rig has no such bone.
	/// </summary>
	private readonly int _spineIndex;

	/// <summary>
	/// Index of the right-hand bone, or -1 when the rig has no such bone.
	/// </summary>
	private readonly int _handIndex;

	/// <summary>
	/// The character's facing angle around the Y axis, in radians.
	/// </summary>
	private float _facing;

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
		_handIndex = FindBoneIndex(SwordHandBoneName);
		_swordNodeTransform = GetMeshLocalTransform(swordModel);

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
	/// Gets the sword model, carried on the back or held in the right hand.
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
	/// Gets or sets a value indicating whether the sword is held in the right hand rather than
	/// sheathed on the back.
	/// </summary>
	public bool SwordInHand { get; set; }

	/// <summary>
	/// Draws the sword rigidly attached to its carrier bone, so it follows the posed spine or hand.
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
	/// Gets the sword's world matrix. The sheathed mount hangs off the spine and the drawn mount
	/// follows the right hand, both expressed in the carrier bone's local space, matching the
	/// tutorial's <c>StepX</c> sample. The sword's own node transform is applied first because it
	/// is drawn as a static part whose authored orientation is not baked into the bone poses.
	/// </summary>
	private Matrix GetSwordWorld()
	{
		int boneIndex = SwordInHand ? _handIndex : _spineIndex;

		if (boneIndex < 0)
		{
			// No carrier bone; lay it near the character rather than at the origin.
			Matrix fallback = SwordInHand ? SwordDrawnMount : SwordSheathedMount;
			return _swordNodeTransform
				* fallback
				* Matrix.CreateRotationY(_facing)
				* Matrix.CreateTranslation(Position + Vector3.Up * Height);
		}

		Matrix mount = SwordInHand ? SwordDrawnMount : SwordSheathedMount;
		Matrix bonePose = Instance.AbsoluteBoneTransforms[boneIndex];

		return _swordNodeTransform * mount * bonePose;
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
	/// Builds a transform from position, scale and Euler angles in degrees, in scale, rotation,
	/// translation order. Mirrors the helper in the tutorial's <c>StepX</c> sample.
	/// </summary>
	private static Matrix ToMatrix(
		Vector3 position,
		Vector3 scale,
		float yaw,
		float pitch,
		float roll)
	{
		Matrix scaleTransform = Matrix.CreateScale(scale);
		Matrix rotation = Matrix.CreateFromYawPitchRoll(
			MathHelper.ToRadians(yaw),
			MathHelper.ToRadians(pitch),
			MathHelper.ToRadians(roll));
		Matrix translation = Matrix.CreateTranslation(position);

		return scaleTransform * rotation * translation;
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
