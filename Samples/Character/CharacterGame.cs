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
	/// Where the sword currently is: on the back, moving to the hand, held, or moving back.
	/// </summary>
	private enum WeaponState
	{
		Sheathed,
		Drawing,
		Drawn,
		Sheathing
	}

	/// <summary>
	/// Actions the character can perform with the drawn sword. Each is layered over locomotion:
	/// the action owns the upper body while the run or idle clip keeps the legs moving.
	/// </summary>
	private enum WeaponAction
	{
		None,
		Drawing,
		Sheathing,
		Slashing
	}

	/// <summary>
	/// One action, in the two forms it plays: layered over the run cycle while moving, or the
	/// action clip alone while standing still.
	/// </summary>
	private sealed class ActionBlend
	{
		private readonly AnimationBlendLayer _runAction;
		private readonly AnimationClipNode _idleClip;

		public ActionBlend(
			AnimationBlendNode overRun,
			AnimationClipNode idleClip,
			AnimationBlendLayer runAction)
		{
			OverRun = overRun;
			_idleClip = idleClip;
			_runAction = runAction;
			Duration = TimeSpan.FromSeconds(idleClip.Clip.Duration);
		}

		/// <summary>Gets the action layered over the run cycle.</summary>
		public AnimationBlendNode OverRun { get; }

		/// <summary>Gets the action alone while standing still.</summary>
		public AnimationClipNode IdleClip => _idleClip;

		/// <summary>Gets the action's own length, which can be shorter than a looping base.</summary>
		public TimeSpan Duration { get; }

		/// <summary>Gets the tree that matches whether the character is moving.</summary>
		public AnimationTreeNode For(bool moving)
		{
			return moving ? OverRun : _idleClip;
		}

		/// <summary>
		/// Returns this action with its clip played backwards, which turns the draw into the
		/// sheath. Both forms are flipped, so switching between running and standing mid-action
		/// does not change its direction.
		/// </summary>
		public ActionBlend WithReversedAction()
		{
			_runAction.Flags = AnimationFlags.PlayBackwards;
			_idleClip.Flags = AnimationFlags.PlayBackwards;
			return this;
		}
	}

	private const float TurnPerPixel = 0.005f;
	private const float PitchPerPixel = 0.004f;
	private const float MinPitch = -0.2f;
	private const float MaxPitch = 1f;
	private const float CameraDistance = 4.5f;
	private const float CameraHeight = 1.2f;

	/// <summary>
	/// How quickly the camera catches up to the character's jump height. Higher follows more
	/// tightly; this value keeps the ground from snapping while still tracking the arc.
	/// </summary>
	private const float CameraFollowSharpness = 10f;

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

	/// <summary>
	/// Upward speed at takeoff. With the gravity below this gives an apex of about 1.75 m and an
	/// air time of about one second.
	/// </summary>
	private const float JumpSpeed = 7f;

	/// <summary>Downward acceleration while airborne.</summary>
	private const float Gravity = 14f;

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
	private TreePanel? _treePanel;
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

	/// <summary>Draw, sheath and slash blends, each over the run and idle bases.</summary>
	private ActionBlend? _drawBlend;
	private ActionBlend? _sheathBlend;
	private ActionBlend? _slashBlend;

	/// <summary>The upper-body action currently layered over locomotion, if any.</summary>
	private WeaponAction _action;

	/// <summary>Time elapsed in the current layered action, used to end it and to re-seek on a base switch.</summary>
	private TimeSpan _actionElapsed;

	/// <summary>Length of the current layered action.</summary>
	private TimeSpan _actionDuration;

	/// <summary>True while the R key is held, so a press is handled once.</summary>
	private bool _drawWasDown;

	/// <summary>True while the left mouse button is held, so a click slashes once.</summary>
	private bool _slashWasDown;

	/// <summary>Elapsed time of the current frame, used to advance the slash independently of the clip.</summary>
	private TimeSpan _lastDeltaTime;

	/// <summary>
	/// Smoothed vertical offset the camera adds to its target so it rises and falls with a jump
	/// instead of snapping to the character's height.
	/// </summary>
	private float _cameraHeightOffset;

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

		CreateActionBlends(model);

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
	/// Builds the draw, sheath and slash actions. Each of those clips animates the whole body, so
	/// while running it becomes the upper-body layer with the run clip underneath it as the lower
	/// body; while standing still the action clip plays on its own, because it already poses the
	/// whole body from a standstill. That lets the character act while running, start or stop
	/// moving mid-action without interrupting it, and settle back to idle.
	/// </summary>
	/// <param name="model">The character model that provides the clips and bones.</param>
	private void CreateActionBlends(DrModel model)
	{
		if (!model.Animations.TryGetValue(DrawGreatSwordClip, out AnimationClip? draw)
			|| !model.Animations.TryGetValue(SlashGreatSwordClip, out AnimationClip? slash)
			|| !model.Animations.TryGetValue(RunClip, out AnimationClip? run)
			|| !model.Animations.TryGetValue(RunGreatSwordClip, out AnimationClip? runGreatSword))
		{
			return;
		}

		HashSet<int> lowerBody = GetLowerBodyBones(model);
		HashSet<int> upperBody = GetUpperBodyBones(model, lowerBody);

		// Drawing starts sheathed, so its run blend uses the plain run clip; sheathing and the
		// slash need the greatsword in hand, so they use the greatsword run clip.
		_drawBlend = CreateActionBlend(draw, run, lowerBody, upperBody);
		_sheathBlend = CreateActionBlend(draw, runGreatSword, lowerBody, upperBody)
			.WithReversedAction();
		_slashBlend = CreateActionBlend(slash, runGreatSword, lowerBody, upperBody);
	}

	/// <summary>
	/// Creates one action: while moving it layers the action over <paramref name="runBase"/>
	/// (the action owns the upper body, the base the lower body); while standing still it plays
	/// <paramref name="actionClip"/> alone.
	/// </summary>
	/// <param name="actionClip">The action's clip.</param>
	/// <param name="runBase">The run clip used as the lower body while moving.</param>
	/// <param name="lowerBody">The bones the base clip owns.</param>
	/// <param name="upperBody">The bones the action clip owns.</param>
	private static ActionBlend CreateActionBlend(
		AnimationClip actionClip,
		AnimationClip runBase,
		HashSet<int> lowerBody,
		HashSet<int> upperBody)
	{
		AnimationBlendNode overRun = CreateBlend(actionClip, runBase, lowerBody, upperBody, out AnimationBlendLayer runAction);

		// Standing still, the action clip plays on its own. The clip node carries its own flags, so
		// nothing is layered and no blend node is needed.
		return new ActionBlend(overRun, new AnimationClipNode(actionClip), runAction);
	}

	/// <summary>
	/// Creates one blend: the looping base owns the lower body and the action owns the upper body.
	/// </summary>
	private static AnimationBlendNode CreateBlend(
		AnimationClip actionClip,
		AnimationClip baseClip,
		HashSet<int> lowerBody,
		HashSet<int> upperBody,
		out AnimationBlendLayer actionLayer)
	{
		var baseLayer = new AnimationBlendLayer(baseClip)
		{
			Flags = AnimationFlags.Loop
		};

		foreach (int boneIndex in lowerBody)
		{
			baseLayer.AddToBoneFilter(boneIndex);
		}

		actionLayer = new AnimationBlendLayer(actionClip);

		foreach (int boneIndex in upperBody)
		{
			actionLayer.AddToBoneFilter(boneIndex);
		}

		var blended = new AnimationBlendNode();
		blended.Layers.Add(baseLayer);
		blended.Layers.Add(actionLayer);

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

		HandleWeaponInput(keyboard.IsKeyDown(Keys.R), _isJumping, moving);

		bool slashPressed = mouse.LeftButton == ButtonState.Pressed && !_slashWasDown;
		_slashWasDown = mouse.LeftButton == ButtonState.Pressed;

		if (slashPressed && !IsMouseOverGui())
		{
			StartAction(WeaponAction.Slashing, _isJumping, moving);
		}

		UpdateWeaponState();

		UpdateJump(
			keyboard.IsKeyDown(Keys.Space),
			moving,
			gameTime.ElapsedGameTime,
			deltaSeconds);

		_scene.Move(moveInput, deltaSeconds);

		// A layered action owns the upper body while locomotion keeps the legs moving, so the
		// character keeps travelling; a jump clip owns the whole body and replaces the pose.
		if (!_isJumping)
		{
			if (_action != WeaponAction.None)
			{
				PlayAction(moving);
			}
			else
			{
				PlayClip(GetLocomotionClip(moving), AnimationFlags.Loop);
			}
		}

		_animation?.Update(gameTime.ElapsedGameTime);

		// The clip drives local transforms, so movement is applied afterwards.
		_scene.ApplyTransform();

		UpdateCameraFollow(deltaSeconds);
		UpdateTreePanel();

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
			// A jump replaces the whole body, so an upper-body action cannot continue over it.
			// Ending it settles the weapon state so the sword stays where it actually is.
			CancelAction();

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
	/// settled states, matching the tutorial sample; presses during an action or a jump are
	/// ignored, as are presses that merely hold R down. Drawing and sheathing are layered over
	/// locomotion, so they also play while the character is moving.
	/// </summary>
	/// <param name="drawDown">Whether R is held this frame.</param>
	/// <param name="isJumping">Whether the character is airborne or landing.</param>
	/// <param name="moving">Whether the character is moving.</param>
	private void HandleWeaponInput(bool drawDown, bool isJumping, bool moving)
	{
		if (drawDown && !_drawWasDown && !isJumping)
		{
			if (_weaponState == WeaponState.Sheathed)
			{
				_weaponState = WeaponState.Drawing;
				StartAction(WeaponAction.Drawing, isJumping, moving);
			}
			else if (_weaponState == WeaponState.Drawn)
			{
				_weaponState = WeaponState.Sheathing;
				StartAction(WeaponAction.Sheathing, isJumping, moving);
			}
		}

		_drawWasDown = drawDown;
	}

	/// <summary>
	/// Starts a layered upper-body action. Actions need the sword in the right state (in hand to
	/// slash, on the back to draw, in hand to sheathe), and only one action runs at a time. The
	/// blend starts over the base that matches whether the character is moving.
	/// </summary>
	/// <param name="action">The action to start.</param>
	/// <param name="isJumping">Whether the character is airborne or landing.</param>
	/// <param name="moving">Whether the character is moving.</param>
	private void StartAction(WeaponAction action, bool isJumping, bool moving)
	{
		if (isJumping
			|| _action != WeaponAction.None
			|| _animation is null
			|| !CanStart(action))
		{
			return;
		}

		ActionBlend? blend = GetBlend(action);

		if (blend is null)
		{
			return;
		}

		_action = action;
		_actionElapsed = TimeSpan.Zero;
		_actionDuration = blend.Duration;

		// PlayClip tracks the current clip by name, and a blend is not in that table, so clear it
		// or the return to locomotion after the action would be treated as a no-op.
		_currentClip = string.Empty;
		_animation.Crossfade(blend.For(moving), SlashTransition, AnimationFlags.None);
	}

	/// <summary>
	/// Gets whether the weapon state matches the action: drawing only starts from the sheathed
	/// state, sheathing only from drawn, and slashing only with the sword already in hand. The
	/// caller sets <see cref="WeaponState"/> to the in-progress state before calling this.
	/// </summary>
	private bool CanStart(WeaponAction action)
	{
		return action switch
		{
			WeaponAction.Drawing => _weaponState == WeaponState.Drawing,
			WeaponAction.Sheathing => _weaponState == WeaponState.Sheathing,
			WeaponAction.Slashing => _weaponState == WeaponState.Drawn,
			_ => false
		};
	}

	/// <summary>
	/// Keeps the action playing and switches its base between the run cycle and the idle as the
	/// character starts or stops moving. Only the locomotion layer changes; re-seeking to the
	/// action's elapsed time keeps the action itself where it was.
	/// </summary>
	/// <param name="moving">Whether the character is moving.</param>
	private void PlayAction(bool moving)
	{
		ActionBlend? blend = GetBlend(_action);

		if (blend is null || _animation is null)
		{
			return;
		}

		AnimationTreeNode target = blend.For(moving);

		// PendingTree, not CurrentTree: during a crossfade CurrentTree is the blend node, so
		// comparing against it would restart the blend every frame.
		if (ReferenceEquals(_animation.PendingTree, target))
		{
			return;
		}

		_animation.Crossfade(target, SlashTransition, AnimationFlags.None);
		_animation.Seek(_actionElapsed);
	}

	/// <summary>
	/// Gets the blend for a specific action, or <see langword="null"/> when that action has no
	/// clips in the model.
	/// </summary>
	private ActionBlend? GetBlend(WeaponAction action)
	{
		return action switch
		{
			WeaponAction.Drawing => _drawBlend,
			WeaponAction.Sheathing => _sheathBlend,
			WeaponAction.Slashing => _slashBlend,
			_ => null
		};
	}

	/// <summary>
	/// Stops the running layered action, settling the weapon state from where the sword actually
	/// is so an interrupted draw or sheath does not leave the state machine stuck mid-transition.
	/// </summary>
	private void CancelAction()
	{
		if (_action == WeaponAction.None)
		{
			return;
		}

		_action = WeaponAction.None;

		if (_scene is not null)
		{
			_weaponState = _scene.SwordInHand ? WeaponState.Drawn : WeaponState.Sheathed;
		}
	}

	/// <summary>
	/// Advances draw, sheath and slash. The sword moves to the hand a third of the way through the
	/// draw; the sheath plays that clip backwards, so the sword stays in hand until two thirds of
	/// the way through it. Each action ends on its own clip's duration, which can be shorter than a
	/// looping base.
	/// </summary>
	private void UpdateWeaponState()
	{
		if (_scene is null || _animation is null)
		{
			return;
		}

		if (_action == WeaponAction.None)
		{
			return;
		}

		_actionElapsed += _lastDeltaTime;

		// Draw and sheath run the same clip in opposite directions. In the forward draw the sword
		// reaches the hand a third of the way in; playing it backwards, that moment is two thirds
		// of the way through, so the sheath must keep the sword in hand that long.
		if (_action is WeaponAction.Drawing or WeaponAction.Sheathing)
		{
			bool drawing = _action == WeaponAction.Drawing;
			TimeSpan switchPoint = TimeSpan.FromTicks((_actionDuration.Ticks / 3) * (drawing ? 1 : 2));
			bool pastSwitchPoint = _actionElapsed >= switchPoint;

			if (drawing && !_scene.SwordInHand && pastSwitchPoint)
			{
				_scene.SwordInHand = true;
			}
			else if (!drawing && _scene.SwordInHand && pastSwitchPoint)
			{
				_scene.SwordInHand = false;
			}
		}

		if (_actionElapsed < _actionDuration)
		{
			return;
		}

		WeaponAction finished = _action;
		_action = WeaponAction.None;

		if (finished == WeaponAction.Drawing)
		{
			_scene.SwordInHand = true;
			_weaponState = WeaponState.Drawn;
		}
		else if (finished == WeaponAction.Sheathing)
		{
			_scene.SwordInHand = false;
			_weaponState = WeaponState.Sheathed;
		}
		else if (finished == WeaponAction.Slashing)
		{
			_weaponState = WeaponState.Drawn;
		}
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

		_treePanel = new TreePanel
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(8)
		};
		root.Widgets.Add(_treePanel);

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
	/// Smoothly tracks the character's jump height so the camera rises and falls with it. The
	/// exponential smoothing is frame-rate independent, so the follow feels the same at any frame
	/// time, and it settles exactly on the ground height when the character lands.
	/// </summary>
	/// <param name="deltaSeconds">Elapsed time in seconds.</param>
	private void UpdateCameraFollow(float deltaSeconds)
	{
		float targetHeight = _scene?.Height ?? 0f;
		float amount = 1f - MathF.Exp(-CameraFollowSharpness * deltaSeconds);
		_cameraHeightOffset += (targetHeight - _cameraHeightOffset) * amount;
	}

	/// <summary>
	/// Points the tree panel at whatever the controller is playing and moves its sliders to the
	/// current progress.
	/// </summary>
	private void UpdateTreePanel()
	{
		if (_treePanel is null || _animation is null)
		{
			return;
		}

		// Show the tree playback settles on, so a crossfade does not flash the transient blend
		// node. The blend's own progress is the controller's time within the pending tree.
		AnimationTreeNode? tree = _animation.PendingTree;
		_treePanel.UpdateTree(tree);
		_treePanel.SetTime(tree, _animation.Time);
	}

	/// <summary>
	/// The camera orbits behind the character's back. Pitch lifts it above or below the shoulder
	/// line while the look direction stays aimed at the character, and the target rises with a
	/// jump so the character stays framed.
	/// </summary>
	private Matrix GetView()
	{
		Vector3 position = _scene?.Position ?? Vector3.Zero;
		Vector3 forward = _scene?.Forward ?? Vector3.UnitZ;

		Vector3 target = position + Vector3.Up * (CameraHeight + _cameraHeightOffset);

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
