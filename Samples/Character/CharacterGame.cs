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
/// <c>Idle</c> and <c>Run</c> clips.
/// </summary>
internal sealed class CharacterGame : Game
{
	private const string IdleClip = "Idle";
	private const string RunClip = "Run";
	private const string JumpStartClip = "JumpStart";
	private const string JumpEndClip = "JumpEnd";

	private const float TurnPerPixel = 0.005f;
	private const float PitchPerPixel = 0.004f;
	private const float MinPitch = -0.2f;
	private const float MaxPitch = 1f;
	private const float CameraDistance = 4.5f;
	private const float CameraHeight = 1.2f;

	/// <summary>Blend time when switching between the idle and run clips.</summary>
	private static readonly TimeSpan CrossfadeDuration = TimeSpan.FromMilliseconds(200);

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
		Window.Title = "Character - WASD: move, mouse: turn, Escape: toggle mouse lock";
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

		CreateUI();
		PlayClip(IdleClip, AnimationFlags.Loop);

		// Start locked so the mouse drives the camera immediately.
		Mouse.SetPosition(
			GraphicsDevice.Viewport.Width / 2,
			GraphicsDevice.Viewport.Height / 2);
		_controlsPanel?.SetMouseLocked(_mouseLocked);
		_previousMouse = Mouse.GetState();
	}

	protected override void Update(GameTime gameTime)
	{
		if (_scene is null)
		{
			return;
		}

		KeyboardState keyboard = Keyboard.GetState();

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

		if (!IsMouseOverGui() && _mouseLocked)
		{
			TurnFromMouse();
		}

		Vector2 moveInput = GetMoveInput(keyboard);
		bool moving = moveInput != Vector2.Zero;

		UpdateJump(
			keyboard.IsKeyDown(Keys.Space),
			moving,
			gameTime.ElapsedGameTime,
			deltaSeconds);

		_scene.Move(moveInput, deltaSeconds);

		if (!_isJumping)
		{
			PlayClip(moving ? RunClip : IdleClip, AnimationFlags.Loop);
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

		if (spaceDown && !_spaceWasDown && !_isJumping)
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
					EndJump(RunClip);
				}
			}

			return;
		}

		// On the ground: let the landing clip settle, then hand back to idle. A player who starts
		// moving during the settle resumes the run immediately instead of sliding on planted feet.
		_landingTime += deltaTime;

		if (moving)
		{
			EndJump(RunClip);
			return;
		}

		bool landingFinished = _animation is null
			|| !_animation.IsPlaying
			|| _animation.Time >= _animation.Duration;

		if (_landingTime >= MinLandingHold && landingFinished)
		{
			EndJump(IdleClip);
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
