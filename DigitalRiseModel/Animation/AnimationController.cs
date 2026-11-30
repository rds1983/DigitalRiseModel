using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Animation;

/// <summary>
/// Plays an <see cref="AnimationTreeNode"/> on a <see cref="DrModelInstance"/> by evaluating the
/// tree at the current time and writing the resulting poses into the instance's local bone
/// transforms.
/// </summary>
/// <remarks>
/// The controller owns time, looping, reverse playback and crossfading. The pose itself comes from
/// the tree, so the same controller can play a single clip or a blend of clips layered with bone
/// filters. A crossfade is itself a two-layer <see cref="AnimationBlendNode"/> that the controller
/// drops once the blend completes, handing the pose over to the incoming tree.
/// </remarks>
public sealed class AnimationController
{
	private readonly DrModelInstance _instance;
	private AnimationTreeNode? _currentTree;
	private TimeSpan _time;
	private bool _isPlaying;
	private float _speed = 1f;

	private AnimationBlendNode? _fadeBlend;
	private AnimationTreeNode? _newTree;
	private TimeSpan _fadeFromTime;
	private TimeSpan _fadeDuration;
	private TimeSpan _fadeElapsed;

	private readonly PoseWriter _writer;

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationController"/> class.
	/// </summary>
	/// <param name="instance">The model instance to animate.</param>
	/// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
	public AnimationController(DrModelInstance instance)
	{
		ArgumentNullException.ThrowIfNull(instance);

		_instance = instance;
		_writer = new PoseWriter(this);
	}

	/// <summary>
	/// Gets the animated model instance.
	/// </summary>
	public DrModelInstance Instance => _instance;

	/// <summary>
	/// Gets the tree that is currently playing, or <see langword="null"/> when nothing is active.
	/// During a crossfade this is the blend node; when the blend finishes it switches to the
	/// incoming tree.
	/// </summary>
	public AnimationTreeNode? CurrentTree => _currentTree;

	/// <summary>
	/// Gets the tree playback settles on: the incoming tree while a crossfade is running, or
	/// <see cref="CurrentTree"/> when no blend is active. Use this to decide whether the animation
	/// you want is already on its way, since <see cref="CurrentTree"/> is the blend node during a
	/// crossfade.
	/// </summary>
	public AnimationTreeNode? PendingTree => _newTree ?? _currentTree;

	/// <summary>
	/// Gets the time within <see cref="CurrentTree"/>.
	/// </summary>
	public TimeSpan Time => _time;

	/// <summary>
	/// Gets the duration of the playing clip, or <see cref="TimeSpan.Zero"/> when nothing is
	/// active. While a crossfade is running this is the incoming clip's duration, because that is
	/// the clip playback continues with once the blend finishes.
	/// </summary>
	public TimeSpan Duration => (_newTree ?? _currentTree) is { } tree
		? TimeSpan.FromSeconds(tree.Duration)
		: TimeSpan.Zero;

	/// <summary>
	/// Gets a value indicating whether the animation is currently advancing.
	/// </summary>
	public bool IsPlaying => _isPlaying;

	/// <summary>
	/// Gets or sets the flags that control playback: <see cref="AnimationFlags.Loop"/> and
	/// <see cref="AnimationFlags.PlayBackwards"/>. Defaults to <see cref="AnimationFlags.None"/>,
	/// which plays once, forwards.
	/// </summary>
	public AnimationFlags Flags { get; set; }

	/// <summary>
	/// Gets a value indicating whether playback is looping.
	/// </summary>
	private bool Loop => (Flags & AnimationFlags.Loop) != 0;

	/// <summary>
	/// Gets a value indicating whether playback runs in reverse.
	/// </summary>
	private bool PlayBackwards => (Flags & AnimationFlags.PlayBackwards) != 0;

	/// <summary>
	/// Gets or sets the playback speed multiplier. The value must be non-negative;
	/// use <see cref="AnimationFlags.PlayBackwards"/> for reverse playback. Defaults to 1.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The assigned value is negative.</exception>
	public float Speed
	{
		get => _speed;
		set
		{
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			_speed = value;
		}
	}

	/// <summary>
	/// Gets a value indicating whether a crossfade is currently in progress.
	/// </summary>
	public bool IsCrossfading => _fadeBlend is not null;

	/// <summary>
	/// Plays a clip by name from <see cref="DrModel.Animations"/>.
	/// </summary>
	/// <param name="clipName">The clip name.</param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <returns>
	/// <see langword="true"/> if the clip was found and started; otherwise, <see langword="false"/>.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="clipName"/> is <see langword="null"/>.</exception>
	public bool Play(string clipName, AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clipName);

		if (!_instance.Model.Animations.TryGetValue(clipName, out AnimationClip? clip))
		{
			return false;
		}

		Play(new AnimationClipNode(clip), flags);
		return true;
	}

	/// <summary>
	/// Plays a clip from its beginning. The clip is wrapped in an <see cref="AnimationClipNode"/>,
	/// so this is the same as calling <see cref="Play(AnimationTreeNode, AnimationFlags)"/> with
	/// that node.
	/// </summary>
	/// <param name="clip">The clip to play.</param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public void Play(AnimationClip clip, AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clip);

		Play(new AnimationClipNode(clip), flags);
	}

	/// <summary>
	/// Plays a tree from its beginning. All bones are first reset to the model's bind pose, then
	/// the tree's first frame is applied.
	/// </summary>
	/// <param name="tree">The tree to play.</param>
	/// <param name="flags">
	/// Playback flags applied before the tree starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
	public void Play(AnimationTreeNode tree, AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(tree);

		ClearCrossfade();
		Flags = flags;
		ResetToBindPose();
		_currentTree = tree;
		_time = PlayBackwards
			? TimeSpan.FromSeconds(tree.Duration)
			: TimeSpan.Zero;
		_isPlaying = true;
		ApplyPose();
	}

	/// <summary>
	/// Crossfades to a clip by name from <see cref="DrModel.Animations"/>. The current pose is
	/// blended into the new tree's pose over <paramref name="crossfadeDuration"/>.
	/// </summary>
	/// <param name="clipName">The clip name.</param>
	/// <param name="crossfadeDuration">
	/// The blend duration. Zero or negative starts the clip immediately without blending.
	/// </param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <returns>
	/// <see langword="true"/> if the clip was found and started; otherwise, <see langword="false"/>.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="clipName"/> is <see langword="null"/>.</exception>
	public bool Crossfade(
		string clipName,
		TimeSpan crossfadeDuration,
		AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clipName);

		if (!_instance.Model.Animations.TryGetValue(clipName, out AnimationClip? clip))
		{
			return false;
		}

		Crossfade(new AnimationClipNode(clip), crossfadeDuration, flags);
		return true;
	}

	/// <summary>
	/// Crossfades to a clip. The clip is wrapped in an <see cref="AnimationClipNode"/>, so this is
	/// the same as calling <see cref="Crossfade(AnimationTreeNode, TimeSpan, AnimationFlags)"/>
	/// with that node.
	/// </summary>
	/// <param name="clip">The clip to crossfade to.</param>
	/// <param name="crossfadeDuration">
	/// The blend duration. Zero or negative starts the clip immediately without blending.
	/// </param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <remarks>
	/// Passing the clip that is already playing is a no-op, even though each call wraps the clip
	/// in a new node, because two <see cref="AnimationClipNode"/> instances over the same clip
	/// count as the same tree.
	/// </remarks>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public void Crossfade(
		AnimationClip clip,
		TimeSpan crossfadeDuration,
		AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clip);

		Crossfade(new AnimationClipNode(clip), crossfadeDuration, flags);
	}

	/// <summary>
	/// Crossfades to a tree. The current pose is blended into the new tree's pose over
	/// <paramref name="crossfadeDuration"/>.
	/// </summary>
	/// <param name="tree">The tree to crossfade to.</param>
	/// <param name="crossfadeDuration">
	/// The blend duration. Zero or negative starts the tree immediately without blending.
	/// </param>
	/// <param name="flags">
	/// Playback flags applied before the tree starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <remarks>
	/// <para>
	/// The blend is a two-layer <see cref="AnimationBlendNode"/>: the outgoing tree fades out and
	/// the incoming tree fades in. Both keep their own time advancing during the blend — the
	/// outgoing tree continues from where it was, the incoming tree starts from its first frame —
	/// so all timings are preserved. When the blend duration elapses the controller drops the
	/// blend and evaluates the incoming tree directly at the time it already reached, so the
	/// hand-off is seamless.
	/// </para>
	/// <para>
	/// Passing the tree that is already playing is a no-op, so a state machine can call this
	/// every frame without restarting the animation.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentNullException"><paramref name="tree"/> is <see langword="null"/>.</exception>
	public void Crossfade(
		AnimationTreeNode tree,
		TimeSpan crossfadeDuration,
		AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(tree);

		// Settle any running fade first, which hands playback to its incoming tree and releases the
		// blend's layers. Chaining fades would otherwise nest a blend that nobody ends, leaving the
		// trees inside it owned by layers that are never detached.
		if (_fadeBlend is not null)
		{
			EndCrossfade();
		}

		if (IsSameTree(_currentTree, tree))
		{
			// Already playing this tree; restarting would jump the animation, so do nothing.
			return;
		}

		if (crossfadeDuration <= TimeSpan.Zero || _currentTree is null)
		{
			Play(tree, flags);
			return;
		}

		// The outgoing layer carries the full flags it was playing under, so PlayBackwards and Loop
		// are applied by the layer itself. Its start is stored in the layer's forward
		// parameterization (a reversed layer plays a time `duration - p`), which lets the blend
		// advance it forward unconditionally and removes any need for a separate copy of the
		// flags. The incoming layer needs no offset because _time already tracks its playhead.
		AnimationFlags outgoingFlags = Flags;
		bool outgoingBackwards = (outgoingFlags & AnimationFlags.PlayBackwards) != 0;
		double outgoingDuration = _currentTree.Duration;

		_fadeFromTime = outgoingBackwards
			? TimeSpan.FromSeconds(outgoingDuration) - _time
			: _time;

		var oldLayer = new AnimationBlendLayer(_currentTree)
		{
			Flags = outgoingFlags,
			Weight = 1f
		};
		var newLayer = new AnimationBlendLayer(tree)
		{
			Weight = 0f
		};

		_fadeBlend = new AnimationBlendNode();
		_fadeBlend.AddLayer(oldLayer);
		_fadeBlend.AddLayer(newLayer);

		_fadeDuration = crossfadeDuration;
		_fadeElapsed = TimeSpan.Zero;

		Flags = flags;

		// The blend node is what plays while the fade runs; _newTree is what takes over when it
		// finishes.
		_newTree = tree;
		_currentTree = _fadeBlend;
		_time = PlayBackwards
			? TimeSpan.FromSeconds(tree.Duration)
			: TimeSpan.Zero;
		_isPlaying = true;

		ApplyPose();
	}

	/// <summary>
	/// Stops playback, clears the current tree and resets the instance to the bind pose.
	/// </summary>
	public void Stop()
	{
		ClearCrossfade();
		_currentTree = null;
		_time = TimeSpan.Zero;
		_isPlaying = false;
		ResetToBindPose();
	}

	/// <summary>
	/// Pauses playback without clearing the current tree.
	/// </summary>
	public void Pause()
	{
		_isPlaying = false;
	}

	/// <summary>
	/// Resumes the current tree from its current time. If it has finished, playback restarts from
	/// its beginning.
	/// </summary>
	public void Resume()
	{
		if (_currentTree is null)
		{
			return;
		}

		if (PlayBackwards)
		{
			if (_time <= TimeSpan.Zero)
			{
				_time = Duration;
			}
		}
		else if (_time >= Duration)
		{
			_time = TimeSpan.Zero;
		}

		_isPlaying = true;
		ApplyPose();
	}

	/// <summary>
	/// Moves playback to the specified time and applies that pose. The time is clamped
	/// to the tree's duration. Playback state is not changed.
	/// </summary>
	/// <param name="time">The time within the current tree.</param>
	public void Seek(TimeSpan time)
	{
		if (_currentTree is null)
		{
			return;
		}

		TimeSpan duration = Duration;

		if (time < TimeSpan.Zero)
		{
			time = TimeSpan.Zero;
		}
		else if (time > duration)
		{
			time = duration;
		}

		_time = time;
		ApplyPose();
	}

	/// <summary>
	/// Advances the current tree and applies its pose to the instance.
	/// </summary>
	/// <param name="deltaTime">The elapsed time.</param>
	/// <exception cref="ArgumentOutOfRangeException">
	/// <paramref name="deltaTime"/> is negative.
	/// </exception>
	public void Update(TimeSpan deltaTime)
	{
		if (deltaTime < TimeSpan.Zero)
		{
			throw new ArgumentOutOfRangeException(
				nameof(deltaTime),
				deltaTime,
				"The elapsed time must not be negative.");
		}

		// The outgoing layer keeps advancing even while playback is paused, so a crossfade can
		// finish without the incoming tree moving. Its time is stored in the layer's forward
		// parameterization, so it always advances forward; the layer's PlayBackwards flag does the
		// reversing.
		if (_fadeBlend is not null)
		{
			_fadeElapsed += deltaTime;
			_fadeFromTime += TimeSpan.FromTicks((long)(deltaTime.Ticks * (double)Speed));

			if (_fadeElapsed >= _fadeDuration)
			{
				EndCrossfade();
			}
		}

		if (!_isPlaying || _currentTree is null)
		{
			ApplyPose();
			return;
		}

		TimeSpan duration = Duration;

		if (duration <= TimeSpan.Zero)
		{
			_time = TimeSpan.Zero;
			_isPlaying = false;
			ApplyPose();
			return;
		}

		double ticks = deltaTime.Ticks * (double)Speed * (PlayBackwards ? -1.0 : 1.0);
		_time += TimeSpan.FromTicks((long)ticks);

		if (_time < TimeSpan.Zero)
		{
			if (Loop)
			{
				_time = TimeSpan.FromTicks(NormalizeTicks(_time.Ticks, duration.Ticks));
			}
			else
			{
				_time = TimeSpan.Zero;
				_isPlaying = false;
			}
		}
		else if (_time >= duration)
		{
			if (Loop)
			{
				_time = TimeSpan.FromTicks(_time.Ticks % duration.Ticks);
			}
			else
			{
				_time = duration;
				_isPlaying = false;
			}
		}

		ApplyPose();
	}

	/// <summary>
	/// Drops the crossfade blend and switches to the incoming tree, which has been advancing in
	/// step with the blend. The current time is left untouched.
	/// </summary>
	private void EndCrossfade()
	{
		if (_newTree is not null)
		{
			_currentTree = _newTree;
			_newTree = null;
		}

		ReleaseFadeBlend();
	}

	/// <summary>
	/// Abandons any crossfade without switching to the incoming tree, used when playback is
	/// replaced outright or stopped.
	/// </summary>
	private void ClearCrossfade()
	{
		_newTree = null;
		ReleaseFadeBlend();
	}

	/// <summary>
	/// Drops the fade blend and releases the trees it wraps. A layer links its node back to itself
	/// (see <see cref="AnimationTreeNode.ParentLayer"/>), so the blend must be emptied rather than
	/// only forgotten; otherwise its trees stay owned by a blend nobody plays and cannot be layered
	/// again.
	/// </summary>
	private void ReleaseFadeBlend()
	{
		_fadeBlend?.RemoveAllLayers();
		_fadeBlend = null;
	}

	private static long NormalizeTicks(long ticks, long period)
	{
		long remainder = ticks % period;
		return remainder < 0 ? remainder + period : remainder;
	}

	/// <summary>
	/// Gets whether two trees represent the same animation. Trees are compared by reference, and
	/// clip nodes additionally count as the same tree when they wrap the same clip. That keeps
	/// the by-name <see cref="Play(string, AnimationFlags)"/> and
	/// <see cref="Crossfade(string, TimeSpan, AnimationFlags)"/> overloads idempotent even though
	/// they wrap the clip in a new node on every call.
	/// </summary>
	private static bool IsSameTree(AnimationTreeNode? left, AnimationTreeNode right)
	{
		if (ReferenceEquals(left, right))
		{
			return true;
		}

		return left is AnimationClipNode leftClip
			&& right is AnimationClipNode rightClip
			&& ReferenceEquals(leftClip.Clip, rightClip.Clip);
	}

	private void ResetToBindPose()
	{
		for (int i = 0; i < _instance.BoneCount; i++)
		{
			_instance.SetLocalTransform(i, _instance.Model.Bones[i].Transform);
		}
	}

	private void ApplyPose()
	{
		if (_currentTree is null)
		{
			return;
		}

		// While a crossfade runs, its two layers are driven from the current time: the incoming
		// layer tracks the incoming playhead (_time, via the blend's own evaluation time) and the
		// outgoing layer tracks its own captured playhead through TimeOffset, so each keeps
		// advancing at its own rate. The weights fade the outgoing layer out as the blend elapses.
		// This runs here, after time has advanced, because both the weights and the offset depend
		// on it.
		if (_fadeBlend is not null)
		{
			AnimationBlendLayer oldLayer = _fadeBlend.GetLayer(0);
			AnimationBlendLayer newLayer = _fadeBlend.GetLayer(1);

			float blend = _fadeDuration > TimeSpan.Zero
				? Math.Clamp((float)(_fadeElapsed.Ticks / (double)_fadeDuration.Ticks), 0f, 1f)
				: 1f;

			oldLayer.Weight = 1f - blend;
			newLayer.Weight = blend;

			// _fadeFromTime is the outgoing layer's forward parameter, and MapTime applies the
			// layer's PlayBackwards reversal itself, so the plain difference yields the outgoing
			// playhead for forward and reversed playback alike.
			oldLayer.TimeOffset = _time - _fadeFromTime;
		}

		_currentTree.Evaluate(_time, _writer);
	}

	/// <summary>
	/// Writes every bone straight to the instance.
	/// </summary>
	private sealed class PoseWriter : IAnimationPoseWriter
	{
		private readonly AnimationController _controller;

		public PoseWriter(AnimationController controller)
		{
			_controller = controller;
		}

		public void Write(int boneIndex, SrtTransform pose)
		{
			_controller._instance.SetLocalTransform(boneIndex, pose.ToMatrix());
		}
	}
}

