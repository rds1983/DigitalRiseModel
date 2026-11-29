using System.Diagnostics;
using AssetManagementBase;
using Character.UI;
using DigitalRiseModel;
using DigitalRiseModel.Animation;
using DigitalRiseModel.Samples;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Character;

/// <summary>
/// Character movement sample. WASD drives the character across a flat field, the mouse turns
/// the character, and the camera follows behind its back. Movement switches between the
/// <c>Idle</c> and <c>Run</c> clips, R draws or sheathes the sword, switching to the
/// greatsword idle and run clips while it is held, and a left click slashes with the drawn
/// sword.
/// </summary>
internal sealed class CharacterGame : Game
{
	private const string IdleClip = "Idle";
	private const string RunClip = "Run";
	private const string JumpStartClip = "JumpStart";
	private const string JumpEndClip = "JumpEnd";
	private const string IdleGreatSwordClip = "IdleGreatSword";
	private const string RunGreatSwordClip = "RunGreatSword";
	private const string DrawGreatSwordClip = "DrawGreatSword";
	private const string SlashGreatSwordClip = "SlashGreatSword";

	/// <summary>
	/// Where the sword currently is: on the back, moving to the hand, held, moving back, or
	/// swinging.
	/// </summary>
	private enum WeaponState
	{
		Sheathed,
		Drawing,
		Drawn,
		Sheathing,
		Slashing
	}

	private const float TurnPerPixel = 0.005f;
	private const float PitchPerPixel = 0.004f;
	private const float MinPitch = -0.2f;
	private const float MaxPitch = 1f;
	private const float CameraDistance = 4.5f;
	private const float CameraHeight = 1.2f;

	/// <summary>Blend time when switching between the idle and run clips.</summary>
	private static readonly TimeSpan CrossfadeDuration = TimeSpan.FromMilliseconds(200);

	/// <summary>Blend time when entering or leaving a layered slash.</summary>
	private static readonly TimeSpan SlashTransition = TimeSpan.FromMilliseconds(120);

	/// <summary>
	/// Bone name prefixes that make up the lower body. Everything else is the upper body. The
	/// slash is layered over locomotion by giving the locomotion layer the lower body and the
	/// slash layer the upper body, so the legs keep moving while the arms swing.
	/// </summary>
	private static readonly string[] LowerBodyBonePrefixes =
	[
		"mixamorig:Hips",
		"mixamorig:LeftUpLeg",
		"mixamorig:LeftLeg",
		"mixamorig:LeftFoot",
		"mixamorig:LeftToe",
		"mixamorig:RightUpLeg",
		"mixamorig:RightLeg",
		"mixamorig:RightFoot",
		"mixamorig:RightToe"
	];

	/// <summary>Upward speed at takeoff.</summary>
	private const float JumpSpeed = 5f;

	/// <summary>Downward acceleration while airborne.</summary>
	private const float Gravity = 16f;

	/// <summary>Shortest time the landing pose is held after touch-down.</summary>
	private static readonly TimeSpan MinLandingHold = TimeSpan.FromMilliseconds(120);

	private readonly GraphicsDeviceManager _graphics;
	private readonly CommandLineOptions _options;

	private AssetManager? _assetManager;
	private Scene? _scene;
	private AnimationController? _animation;
	private Renderer? _renderer;
	private Desktop? _desktop;
	private MouseState _previousMouse;
	private string _currentClip = string.Empty;
	private StatsPanel? _statsPanel;
	private ControlsPanel? _controlsPanel;
	private long _lastFrameTimestamp;
	private double _smoothedFrameTimeMs;
	private float _cameraPitch = 0.25f;
	private bool _mouseLocked = true;
	private bool _escapeWasDown;
	private bool _spaceWasDown;

	/// <summary>Current vertical speed while airborne.</summary>
	private float _verticalSpeed;

	/// <summary>True while the character is in the air or playing the landing clip.</summary>
	private bool _isJumping;

	/// <summary>Time spent playing the landing clip after touching down.</summary>
	private TimeSpan _landingTime;

	/// <summary>True once the character has started descending and the landing clip is playing.</summary>
	private bool _descentStarted;

	/// <summary>Current weapon state; the sword is sheathed on the back by default.</summary>
	private WeaponState _weaponState = WeaponState.Sheathed;

	/// <summary>True while the R key is held, so a press is handled once.</summary>
	private bool _drawWasDown;

	/// <summary>True while the left mouse button is held, so a click slashes once.</summary>
	private bool _slashWasDown;

	/// <summary>Slash over the run cycle, used while the character is moving.</summary>
	private BlendedAnimationClip? _slashRunBlend;

	/// <summary>Slash over the greatsword idle, used while the character stands still.</summary>
	private BlendedAnimationClip? _slashIdleBlend;

	/// <summary>Time elapsed in the current slash, used to end it and to re-seek after a base switch.</summary>
	private TimeSpan _slashElapsed;

	/// <summary>Length of the slash clip, which is shorter than the idle it can be layered over.</summary>
	private TimeSpan _slashDuration;

	/// <summary>Elapsed time of the current frame, used to advance the slash independently of the clip.</summary>
	private TimeSpan _lastDeltaTime;

	public CharacterGame(CommandLineOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		_options = options;

		MyraEnvironment.Game = this;

		_graphics = new GraphicsDeviceManager(this)
		{
			PreferredBackBufferWidth = 1280,
			PreferredBackBufferHeight = 720,
			SynchronizeWithVerticalRetrace = options.ScreenshotPath is null
		};

		IsMouseVisible = false;
		Window.AllowUserResizing = true;
		Window.Title = "Character - WASD: move, Left click: slash, R: draw/sheath sword, mouse: turn, Escape: toggle mouse lock";
	}

	protected override void LoadContent()
	{
		string modelPath = Path.Combine(AppContext.BaseDirectory, "Content", "mixamo.gltf");
		string directory = Path.GetDirectoryName(modelPath)
			?? throw new InvalidOperationException("The model path has no directory.");

		_assetManager = AssetManager.CreateFileAssetManager(directory);
		DrModel model = _assetManager.LoadDrModel(GraphicsDevice, Path.GetFileName(modelPath));
		DrModel sword = _assetManager.LoadDrModel(GraphicsDevice, "sword.gltf");

		_scene = new Scene(GraphicsDevice, model, sword);
		_animation = new AnimationController(_scene.Instance);
		_renderer = new Renderer(GraphicsDevice);

		CreateSlashBlends(model);

		CreateUI();
		PlayClip(IdleClip, AnimationFlags.Loop);

		// Start locked so the mouse drives the camera immediately.
		Mouse.SetPosition(
			GraphicsDevice.Viewport.Width / 2,
			GraphicsDevice.Viewport.Height / 2);
		_controlsPanel?.SetMouseLocked(_mouseLocked);
		_previousMouse = Mouse.GetState();
	}

	/// <summary>
	/// Builds the two layered slash clips: the slash on top of the run cycle and on top of the
	/// greatsword idle. The slash clip animates the whole body, so it is the layer that owns the
	/// upper body and locomotion owns the lower body. Both base layers loop so the legs keep
	/// cycling while the slash plays, and the controller re-seeks the blended time to switch
	/// between the two bases without restarting the swing.
	/// </summary>
	/// <param name="model">The character model that provides the clips and bones.</param>
	private void CreateSlashBlends(DrModel model)
	{
		if (!model.Animations.TryGetValue(SlashGreatSwordClip, out AnimationClip? slash)
			|| !model.Animations.TryGetValue(RunGreatSwordClip, out AnimationClip? run)
			|| !model.Animations.TryGetValue(IdleGreatSwordClip, out AnimationClip? idle))
		{
			return;
		}

		HashSet<int> lowerBody = GetLowerBodyBones(model);
		HashSet<int> upperBody = GetUpperBodyBones(model, lowerBody);

		_slashDuration = TimeSpan.FromSeconds(slash.Duration);
		_slashRunBlend = CreateSlashBlend(run, slash, lowerBody, upperBody);
		_slashIdleBlend = CreateSlashBlend(idle, slash, lowerBody, upperBody);
	}

	/// <summary>
	/// Creates one blended slash clip: <paramref name="baseClip"/> owns the lower body and
	/// <paramref name="slashClip"/> owns the upper body.
	/// </summary>
	private static BlendedAnimationClip CreateSlashBlend(
		AnimationClip baseClip,
		AnimationClip slashClip,
		HashSet<int> lowerBody,
		HashSet<int> upperBody)
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(baseClip)
		{
			BoneFilter = lowerBody,
			Flags = AnimationFlags.Loop
		});
		blended.Layers.Add(new AnimationBlendLayer(slashClip)
		{
			BoneFilter = upperBody
		});

		return blended;
	}

	/// <summary>
	/// Collects the bones of the legs and hips, from <see cref="LowerBodyBonePrefixes"/>.
	/// </summary>
	private static HashSet<int> GetLowerBodyBones(DrModel model)
	{
		var bones = new HashSet<int>();

		foreach (DrModelBone bone in model.Bones)
		{
			foreach (string prefix in LowerBodyBonePrefixes)
			{
				if (bone.Name.StartsWith(prefix, StringComparison.Ordinal))
				{
					bones.Add(bone.Index);
					break;
				}
			}
		}

		return bones;
	}

	/// <summary>
	/// Collects everything that is not a lower-body bone, so the slash owns the spine, arms,
	/// hands and head.
	/// </summary>
	private static HashSet<int> GetUpperBodyBones(DrModel model, HashSet<int> lowerBody)
	{
		var bones = new HashSet<int>();

		foreach (DrModelBone bone in model.Bones)
		{
			if (!lowerBody.Contains(bone.Index))
			{
				bones.Add(bone.Index);
			}
		}

		return bones;
	}

	protected override void Update(GameTime gameTime)
	{
		if (_scene is null)
		{
			return;
		}

		KeyboardState keyboard = Keyboard.GetState();
		MouseState mouse = Mouse.GetState();

		if (keyboard.IsKeyDown(Keys.Escape))
		{
			if (!_escapeWasDown)
			{
				ToggleMouseLock();
			}

			_escapeWasDown = true;
		}
		else
		{
			_escapeWasDown = false;
		}

		float deltaSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
		_lastDeltaTime = gameTime.ElapsedGameTime;

		if (!IsMouseOverGui() && _mouseLocked)
		{
			TurnFromMouse();
		}

		Vector2 moveInput = GetMoveInput(keyboard);
		bool moving = moveInput != Vector2.Zero;

		HandleWeaponInput(keyboard.IsKeyDown(Keys.R), _isJumping);

		bool slashPressed = mouse.LeftButton == ButtonState.Pressed && !_slashWasDown;
		_slashWasDown = mouse.LeftButton == ButtonState.Pressed;

		if (slashPressed && !IsMouseOverGui())
		{
			StartSlash(_isJumping, moving);
		}

		// The draw and sheath clips animate the whole body, so the character stands still while
		// they play rather than sliding on planted feet. The slash is layered over locomotion, so
		// it does not stop movement.
		bool actionPlaying = _weaponState is WeaponState.Drawing or WeaponState.Sheathing;

		if (actionPlaying)
		{
			moving = false;
			moveInput = Vector2.Zero;
		}

		UpdateWeaponState();

		UpdateJump(
			keyboard.IsKeyDown(Keys.Space),
			moving,
			gameTime.ElapsedGameTime,
			deltaSeconds);

		_scene.Move(moveInput, deltaSeconds);

		// Locomotion drives the pose in the settled states. While slashing, the layered blend
		// owns the pose and swaps its base as the character starts or stops moving.
		if (!_isJumping && !actionPlaying)
		{
			if (_weaponState == WeaponState.Slashing)
			{
				PlaySlash(moving);
			}
			else
			{
				PlayClip(GetLocomotionClip(moving), AnimationFlags.Loop);
			}
		}

		_animation?.Update(gameTime.ElapsedGameTime);

		// The clip drives local transforms, so movement is applied afterwards.
		_scene.ApplyTransform();

		base.Update(gameTime);
	}

	/// <summary>
	/// Runs the jump on Space: a vertical arc driven by simple gravity. <c>JumpStart</c> plays on
	/// takeoff and <c>JumpEnd</c> takes over at the apex, because that clip is itself the fall and
	/// landing. Playing it only at touch-down would show the descent twice.
	/// </summary>
	/// <param name="spaceDown">Whether Space is held this frame.</param>
	/// <param name="moving">
	/// Whether the player is asking to move. Landing while this is set returns to the run clip
	/// immediately instead of holding the landing pose, so the feet do not slide.
	/// </param>
	/// <param name="deltaTime">Elapsed time.</param>
	/// <param name="deltaSeconds">Elapsed time in seconds.</param>
	private void UpdateJump(
		bool spaceDown,
		bool moving,
		TimeSpan deltaTime,
		float deltaSeconds)
	{
		if (_scene is null)
		{
			return;
		}

		// A draw or sheath transition owns the upper body, so jumping only starts once the sword
		// has settled in the back or the hand, matching the tutorial sample.
		bool weaponSettled = _weaponState is WeaponState.Sheathed or WeaponState.Drawn;

		if (spaceDown && !_spaceWasDown && !_isJumping && weaponSettled)
		{
			_isJumping = true;
			_verticalSpeed = JumpSpeed;
			_landingTime = TimeSpan.Zero;
			_descentStarted = false;
			PlayClip(JumpStartClip, AnimationFlags.None);
		}

		_spaceWasDown = spaceDown;

		if (!_isJumping)
		{
			return;
		}

		if (_scene.Height > 0f || _verticalSpeed > 0f)
		{
			// Airborne: integrate the arc.
			_verticalSpeed -= Gravity * deltaSeconds;
			_scene.Height = MathF.Max(0f, _scene.Height + _verticalSpeed * deltaSeconds);

			// JumpEnd is itself the fall-and-land animation, so it starts at the apex where the
			// physical descent begins. Starting it at touch-down would show the descent twice:
			// once from gravity, then again from the clip.
			if (!_descentStarted && _verticalSpeed <= 0f)
			{
				_descentStarted = true;
				PlayClip(JumpEndClip, AnimationFlags.None);
			}

			if (_scene.Height <= 0f && _verticalSpeed <= 0f)
			{
				_scene.Height = 0f;
				_verticalSpeed = 0f;
				_landingTime = TimeSpan.Zero;

				// The arc ended without passing through an apex (for example a tiny delta time),
				// so the landing clip still has to be started.
				if (!_descentStarted)
				{
					_descentStarted = true;
					PlayClip(JumpEndClip, AnimationFlags.None, hardCut: true);
				}

				// Running landings hand straight back to the run cycle. Holding the landing pose
				// while the character keeps travelling would drag planted feet across the ground.
				if (moving)
				{
					EndJump(GetLocomotionClip(moving: true));
				}
			}

			return;
		}

		// On the ground: let the landing clip settle, then hand back to idle. A player who starts
		// moving during the settle resumes the run immediately instead of sliding on planted feet.
		_landingTime += deltaTime;

		if (moving)
		{
			EndJump(GetLocomotionClip(moving: true));
			return;
		}

		bool landingFinished = _animation is null
			|| !_animation.IsPlaying
			|| _animation.Time >= _animation.Duration;

		if (_landingTime >= MinLandingHold && landingFinished)
		{
			EndJump(GetLocomotionClip(moving: false));
		}
	}

	/// <summary>
	/// Leaves the jump state and returns to a locomotion clip.
	/// </summary>
	/// <param name="clipName">The locomotion clip to crossfade into.</param>
	private void EndJump(string clipName)
	{
		_isJumping = false;
		PlayClip(clipName, AnimationFlags.Loop);
	}

	/// <summary>
	/// Gets the settled locomotion clip for the current weapon state.
	/// </summary>
	/// <param name="moving">Whether the character is moving.</param>
	private string GetLocomotionClip(bool moving)
	{
		return _weaponState == WeaponState.Drawn
			? moving ? RunGreatSwordClip : IdleGreatSwordClip
			: moving ? RunClip : IdleClip;
	}

	/// <summary>
	/// Starts a draw or sheath from the R key. Pressing R only toggles once between the two
	/// settled states, matching the tutorial sample; presses during a transition or a jump are
	/// ignored, as are presses that merely hold R down.
	/// </summary>
	/// <param name="drawDown">Whether R is held this frame.</param>
	/// <param name="isJumping">Whether the character is airborne or landing.</param>
	private void HandleWeaponInput(bool drawDown, bool isJumping)
	{
		if (drawDown && !_drawWasDown && !isJumping)
		{
			if (_weaponState == WeaponState.Sheathed)
			{
				_weaponState = WeaponState.Drawing;
				PlayClip(DrawGreatSwordClip, AnimationFlags.None);
			}
			else if (_weaponState == WeaponState.Drawn)
			{
				_weaponState = WeaponState.Sheathing;
				PlayClip(DrawGreatSwordClip, AnimationFlags.PlayBackwards);
			}
		}

		_drawWasDown = drawDown;
	}

	/// <summary>
	/// Starts a slash from a left click. The swing needs the greatsword in hand, so a click while
	/// the sword is sheathed is ignored, as is a click during a draw or sheath. The slash is
	/// layered over locomotion, so it also plays while the character is running; the first base
	/// matches whether the character is moving.
	/// </summary>
	/// <param name="isJumping">Whether the character is airborne or landing.</param>
	/// <param name="moving">Whether the character is moving.</param>
	private void StartSlash(bool isJumping, bool moving)
	{
		if (_weaponState != WeaponState.Drawn || isJumping || _animation is null)
		{
			return;
		}

		BlendedAnimationClip? blend = moving ? _slashRunBlend : _slashIdleBlend;

		if (blend is null)
		{
			return;
		}

		_weaponState = WeaponState.Slashing;
		_slashElapsed = TimeSpan.Zero;

		// PlayClip tracks the current clip by name; a blend has no name from that table, so clear
		// it or the return to locomotion after the slash would be treated as a no-op.
		_currentClip = string.Empty;
		_animation.Crossfade(blend, SlashTransition, AnimationFlags.None);
	}

	/// <summary>
	/// Keeps the slash blend playing and switches its base between the run cycle and the
	/// greatsword idle as the character starts or stops moving. Only the locomotion layer changes,
	/// and re-seeking to the slash's elapsed time keeps the swing where it was.
	/// </summary>
	/// <param name="moving">Whether the character is moving.</param>
	private void PlaySlash(bool moving)
	{
		BlendedAnimationClip? blend = moving ? _slashRunBlend : _slashIdleBlend;

		if (blend is null || _animation is null || ReferenceEquals(_animation.CurrentClip, blend))
		{
			return;
		}

		_animation.Crossfade(blend, SlashTransition, AnimationFlags.None);
		_animation.Seek(_slashElapsed);
	}

	/// <summary>
	/// Advances the draw, sheath and slash transitions. The sword moves to the hand a third of
	/// the way through the draw clip and stays there until the reversed sheath clip finishes,
	/// matching the tutorial's <c>StepX</c> sample. The slash ends when the slash clip's own
	/// duration elapses, which is before a longer looping base would end.
	/// </summary>
	private void UpdateWeaponState()
	{
		if (_scene is null || _animation is null)
		{
			return;
		}

		if (_weaponState == WeaponState.Drawing)
		{
			TimeSpan drawPoint = TimeSpan.FromTicks(_animation.Duration.Ticks / 3);

			if (!_scene.SwordInHand && _animation.Time >= drawPoint)
			{
				_scene.SwordInHand = true;
			}

			if (HasFinished())
			{
				_weaponState = WeaponState.Drawn;
			}
		}
		else if (_weaponState == WeaponState.Sheathing && HasFinished())
		{
			_scene.SwordInHand = false;
			_weaponState = WeaponState.Sheathed;
		}
		else if (_weaponState == WeaponState.Slashing)
		{
			_slashElapsed += _lastDeltaTime;

			if (_slashElapsed >= _slashDuration)
			{
				_weaponState = WeaponState.Drawn;
			}
		}
	}

	/// <summary>
	/// Gets a value indicating whether the current clip has played to its end and stopped. A
	/// reverse clip finishes at the start of its range, not the end.
	/// </summary>
	private bool HasFinished()
	{
		if (_animation is null || !_animation.IsPlaying)
		{
			return true;
		}

		return (_animation.Flags & AnimationFlags.PlayBackwards) != 0
			? _animation.Time <= TimeSpan.Zero
			: _animation.Time >= _animation.Duration;
	}

	protected override void Draw(GameTime gameTime)
	{
		GraphicsDevice.Clear(new Color(24, 28, 36));

		if (_scene is not null && _renderer is not null)
		{
			_renderer.BeginFrame(GetView(), GetProjection());
			_scene.Draw(_renderer);
			_renderer.EndFrame();
		}

		UpdateStats();
		_desktop?.Render();

		base.Draw(gameTime);

		++_drawFrame;

		if (_options.ScreenshotPath is { } screenshotPath
			&& _drawFrame == _options.ScreenshotFrame)
		{
			ScreenshotWriter.Save(GraphicsDevice, screenshotPath);
			Exit();
		}
	}

	private int _drawFrame;

	private void UpdateStats()
	{
		long now = Stopwatch.GetTimestamp();

		if (_lastFrameTimestamp != 0)
		{
			double frameTimeMs = Stopwatch.GetElapsedTime(_lastFrameTimestamp, now)
				.TotalMilliseconds;
			_smoothedFrameTimeMs = _smoothedFrameTimeMs <= 0
				? frameTimeMs
				: _smoothedFrameTimeMs * 0.9 + frameTimeMs * 0.1;
		}

		_lastFrameTimestamp = now;

		if (_statsPanel is null)
		{
			return;
		}

		int drawCalls = _renderer?.Statistics.DrawCalls ?? 0;
		int triangles = _renderer?.Statistics.Triangles ?? 0;
		double fps = _smoothedFrameTimeMs > 0 ? 1000.0 / _smoothedFrameTimeMs : 0.0;

		_statsPanel.SetValues(fps, _smoothedFrameTimeMs, drawCalls, triangles);
	}

	protected override void UnloadContent()
	{
		_desktop?.Dispose();
		_desktop = null;

		_renderer?.Dispose();
		_renderer = null;

		_scene?.Dispose();
		_scene = null;

		_animation = null;

		_assetManager?.Unload();

		base.UnloadContent();
	}

	private void CreateUI()
	{
		_desktop = new Desktop();

		var root = new Panel();
		_controlsPanel = new ControlsPanel
		{
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(8)
		};

		root.Widgets.Add(_controlsPanel);

		_statsPanel = new StatsPanel
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(8)
		};
		root.Widgets.Add(_statsPanel);

		_desktop.Root = root;
	}

	private bool IsMouseOverGui()
	{
		return _desktop?.IsMouseOverGUI == true;
	}

	/// <summary>
	/// Toggles mouse lock. While locked, the cursor is hidden and re-centred each frame so
	/// horizontal motion turns the character and vertical motion pitches the camera.
	/// </summary>
	private void ToggleMouseLock()
	{
		_mouseLocked = !_mouseLocked;
		IsMouseVisible = !_mouseLocked;
		_controlsPanel?.SetMouseLocked(_mouseLocked);

		if (_mouseLocked)
		{
			Mouse.SetPosition(
				GraphicsDevice.Viewport.Width / 2,
				GraphicsDevice.Viewport.Height / 2);
			_previousMouse = Mouse.GetState();
		}
	}

	/// <summary>
	/// Mouse-look while locked. Horizontal motion turns the character, vertical motion pitches
	/// the camera around it like a third-person game. The cursor is re-centred every frame.
	/// </summary>
	private void TurnFromMouse()
	{
		MouseState mouse = Mouse.GetState();
		int centerX = GraphicsDevice.Viewport.Width / 2;
		int centerY = GraphicsDevice.Viewport.Height / 2;

		int deltaX = mouse.X - _previousMouse.X;
		int deltaY = mouse.Y - _previousMouse.Y;

		if (deltaX != 0)
		{
			_scene?.Turn(-deltaX * TurnPerPixel);
		}

		if (deltaY != 0)
		{
			_cameraPitch = Math.Clamp(
				_cameraPitch + deltaY * PitchPerPixel,
				MinPitch,
				MaxPitch);
		}

		Mouse.SetPosition(centerX, centerY);
		_previousMouse = Mouse.GetState();
	}

	private static Vector2 GetMoveInput(KeyboardState keyboard)
	{
		var input = Vector2.Zero;

		if (keyboard.IsKeyDown(Keys.W))
		{
			input.Y += 1f;
		}

		if (keyboard.IsKeyDown(Keys.S))
		{
			input.Y -= 1f;
		}

		if (keyboard.IsKeyDown(Keys.A))
		{
			input.X -= 1f;
		}

		if (keyboard.IsKeyDown(Keys.D))
		{
			input.X += 1f;
		}

		return input;
	}

	/// <param name="clipName">The clip to play.</param>
	/// <param name="flags">Playback flags for the clip.</param>
	/// <param name="hardCut">
	/// If <see langword="true"/>, cuts to the clip instead of crossfading into it.
	/// </param>
	private void PlayClip(
		string clipName,
		AnimationFlags flags,
		bool hardCut = false)
	{
		if (_animation is null || _currentClip == clipName)
		{
			return;
		}

		bool applied = hardCut
			? _animation.Play(clipName, flags)
			: _animation.Crossfade(clipName, CrossfadeDuration, flags);

		if (applied)
		{
			_currentClip = clipName;
		}
	}

	/// <summary>
	/// The camera orbits behind the character's back. Pitch lifts it above or below the shoulder
	/// line while the look direction stays aimed at the character.
	/// </summary>
	private Matrix GetView()
	{
		Vector3 position = _scene?.Position ?? Vector3.Zero;
		Vector3 forward = _scene?.Forward ?? Vector3.UnitZ;

		Vector3 target = position + Vector3.Up * CameraHeight;

		// Orbit behind the character, lifting the camera as pitch grows. The camera options let
		// automated captures frame the character without touching the sample's code.
		Vector3 right = Vector3.Cross(forward, Vector3.Up);
		Vector3 offset = Vector3.Transform(
			-forward * (_options.CameraDistanceScale ?? CameraDistance),
			Matrix.CreateFromAxisAngle(right, -(_options.Pitch ?? _cameraPitch)));
		Vector3 cameraPosition = target + offset;

		return Matrix.CreateLookAt(cameraPosition, target, Vector3.Up);
	}

	private Matrix GetProjection()
	{
		return Matrix.CreatePerspectiveFieldOfView(
			MathHelper.PiOver4,
			GraphicsDevice.Viewport.AspectRatio,
			0.1f,
			200f);
	}
}
