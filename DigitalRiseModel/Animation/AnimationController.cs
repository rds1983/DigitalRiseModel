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
/// filters.
/// </remarks>
public sealed class AnimationController
{
	private readonly DrModelInstance _instance;
	private AnimationTreeNode? _currentTree;
	private TimeSpan _time;
	private bool _isPlaying;
	private float _speed = 1f;

	private AnimationTreeNode? _fadeFromTree;
	private AnimationFlags _fadeFromFlags;
	private TimeSpan _fadeFromTime;
	private TimeSpan _fadeDuration;
	private TimeSpan _fadeElapsed;
	private SrtTransform[] _fadePoses = [];
	private bool[] _fadeHasPose = [];
	private readonly List<int> _fadeTouched = [];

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
	/// </summary>
	public AnimationTreeNode? CurrentTree => _currentTree;

	/// <summary>
	/// Gets the time within <see cref="CurrentTree"/>.
	/// </summary>
	public TimeSpan Time => _time;

	/// <summary>
	/// Gets the duration of <see cref="CurrentTree"/>, or <see cref="TimeSpan.Zero"/> when nothing
	/// is active.
	/// </summary>
	public TimeSpan Duration => _currentTree is null
		? TimeSpan.Zero
		: TimeSpan.FromSeconds(_currentTree.Duration);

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
	public bool IsCrossfading => _fadeFromTree is not null;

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

		Flags = flags;
		ResetToBindPose();
		_fadeFromTree = null;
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
	/// The outgoing tree keeps advancing during the blend, so both poses are sampled at their
	/// own times. The incoming tree starts from its first frame and is played from there.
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

		// Capture the pose that is on screen right now; it becomes the outgoing side of the
		// blend so the transition starts exactly where the previous tree left off. Its flags
		// are captured too, so the outgoing tree keeps its own loop/reverse behaviour while
		// the incoming tree uses the flags passed in.
		_fadeFromTree = _currentTree;
		_fadeFromFlags = Flags;
		_fadeFromTime = _time;
		_fadeDuration = crossfadeDuration;
		_fadeElapsed = TimeSpan.Zero;

		Flags = flags;

		_currentTree = tree;
		_time = PlayBackwards
			? TimeSpan.FromSeconds(tree.Duration)
			: TimeSpan.Zero;
		_isPlaying = true;

		_fadeTouched.Clear();
		ApplyPose();
	}

	/// <summary>
	/// Stops playback, clears the current tree and resets the instance to the bind pose.
	/// </summary>
	public void Stop()
	{
		_currentTree = null;
		_time = TimeSpan.Zero;
		_isPlaying = false;
		_fadeFromTree = null;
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

		// The outgoing tree keeps advancing even while playback is paused, so a crossfade can
		// finish without the incoming tree moving. It advances with the flags it was playing
		// under, not the ones the incoming tree was started with.
		if (_fadeFromTree is not null)
		{
			bool fadeFromBackwards = (_fadeFromFlags & AnimationFlags.PlayBackwards) != 0;

			_fadeElapsed += deltaTime;
			_fadeFromTime += TimeSpan.FromTicks(
				(long)(deltaTime.Ticks * (double)Speed * (fadeFromBackwards ? -1.0 : 1.0)));

			if (_fadeElapsed >= _fadeDuration)
			{
				_fadeFromTree = null;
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

		float blend = EvaluateBlend();

		if (blend >= 1f)
		{
			_currentTree.Evaluate(_time, _writer);
			return;
		}

		ApplyCrossfadePose(blend);
	}

	/// <summary>
	/// Evaluates the incoming tree once, then blends its bones onto the captured outgoing pose.
	/// Bones only the outgoing tree animates keep the outgoing pose for the rest of the blend, so
	/// they do not snap back to the bind pose.
	/// </summary>
	private void ApplyCrossfadePose(float blend)
	{
		if (_currentTree is null)
		{
			return;
		}

		CaptureFadePoses();

		var recorder = new PoseRecorder();
		_currentTree.Evaluate(_time, recorder);

		foreach (PoseRecorder.Entry entry in recorder.Entries)
		{
			SrtTransform pose = entry.Pose;

			if ((uint)entry.BoneIndex < (uint)_fadeHasPose.Length
				&& _fadeHasPose[entry.BoneIndex])
			{
				pose = SrtTransform.Interpolate(
					_fadePoses[entry.BoneIndex],
					pose,
					blend,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear);
			}

			_instance.SetLocalTransform(entry.BoneIndex, pose.ToMatrix());
		}

		// Bones the incoming tree never touches would otherwise keep last frame's pose.
		foreach (int boneIndex in _fadeTouched)
		{
			if (!recorder.Contains(boneIndex))
			{
				_instance.SetLocalTransform(boneIndex, _fadePoses[boneIndex].ToMatrix());
			}
		}
	}

	/// <summary>
	/// Writes the outgoing tree's pose into the fade buffers and applies any bones the incoming
	/// tree does not touch.
	/// </summary>
	private void CaptureFadePoses()
	{
		int boneCount = _instance.BoneCount;

		if (_fadePoses.Length < boneCount)
		{
			_fadePoses = new SrtTransform[boneCount];
			_fadeHasPose = new bool[boneCount];
		}

		foreach (int boneIndex in _fadeTouched)
		{
			_fadeHasPose[boneIndex] = false;
		}

		_fadeTouched.Clear();

		if (_fadeFromTree is null)
		{
			return;
		}

		TimeSpan outgoingTime = ClampFadeTime(
			_fadeFromTime,
			TimeSpan.FromSeconds(_fadeFromTree.Duration));

		var captureWriter = new FadeCaptureWriter(this);
		_fadeFromTree.Evaluate(outgoingTime, captureWriter);

		// Bones the incoming tree leaves alone would otherwise keep the previous frame's pose;
		// apply the outgoing pose for them while the blend lasts.
		foreach (int boneIndex in _fadeTouched)
		{
			if (!AnimatesBone(_currentTree, boneIndex))
			{
				_instance.SetLocalTransform(boneIndex, _fadePoses[boneIndex].ToMatrix());
			}
		}
	}

	private float EvaluateBlend()
	{
		if (_fadeFromTree is null || _fadeDuration <= TimeSpan.Zero)
		{
			return 1f;
		}

		float amount = (float)(_fadeElapsed.Ticks / (double)_fadeDuration.Ticks);
		return Math.Clamp(amount, 0f, 1f);
	}

	/// <summary>
	/// Maps the outgoing tree's time onto its range using the flags it was playing under, so a
	/// looping tree wraps and a non-looping one holds on its end frame.
	/// </summary>
	private TimeSpan ClampFadeTime(TimeSpan time, TimeSpan duration)
	{
		if (duration <= TimeSpan.Zero)
		{
			return TimeSpan.Zero;
		}

		if ((_fadeFromFlags & AnimationFlags.Loop) != 0)
		{
			long ticks = time.Ticks % duration.Ticks;

			if (ticks < 0)
			{
				ticks += duration.Ticks;
			}

			return TimeSpan.FromTicks(ticks);
		}

		if (time < TimeSpan.Zero)
		{
			return TimeSpan.Zero;
		}

		return time > duration ? duration : time;
	}

	/// <summary>
	/// Determines whether a tree animates the specified bone, used while blending to decide which
	/// bones the outgoing tree still controls.
	/// </summary>
	private static bool AnimatesBone(AnimationTreeNode? tree, int boneIndex)
	{
		if (tree is null)
		{
			return false;
		}

		var probe = new BoneProbe(boneIndex);
		tree.Evaluate(TimeSpan.Zero, probe);
		return probe.Found;
	}

	/// <summary>
	/// Writes every bone straight to the instance. Used for the incoming tree outside a crossfade.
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

	/// <summary>
	/// Records a tree's poses in evaluation order so a crossfade can blend them once per bone.
	/// </summary>
	private sealed class PoseRecorder : IAnimationPoseWriter
	{
		private readonly Dictionary<int, int> _indices = [];
		private readonly List<Entry> _entries = [];

		public IReadOnlyList<Entry> Entries => _entries;

		public void Write(int boneIndex, SrtTransform pose)
		{
			if (_indices.TryGetValue(boneIndex, out int index))
			{
				_entries[index] = new Entry(boneIndex, pose);
				return;
			}

			_indices[boneIndex] = _entries.Count;
			_entries.Add(new Entry(boneIndex, pose));
		}

		public bool Contains(int boneIndex)
		{
			return _indices.ContainsKey(boneIndex);
		}

		public readonly struct Entry
		{
			public Entry(int boneIndex, SrtTransform pose)
			{
				BoneIndex = boneIndex;
				Pose = pose;
			}

			public int BoneIndex { get; }

			public SrtTransform Pose { get; }
		}
	}

	/// <summary>
	/// Captures the outgoing tree's pose into the fade buffers.
	/// </summary>
	private sealed class FadeCaptureWriter : IAnimationPoseWriter
	{
		private readonly AnimationController _controller;

		public FadeCaptureWriter(AnimationController controller)
		{
			_controller = controller;
		}

		public void Write(int boneIndex, SrtTransform pose)
		{
			AnimationController controller = _controller;

			if ((uint)boneIndex >= (uint)controller._instance.BoneCount)
			{
				return;
			}

			if (!controller._fadeHasPose[boneIndex])
			{
				controller._fadeHasPose[boneIndex] = true;
				controller._fadeTouched.Add(boneIndex);
			}

			controller._fadePoses[boneIndex] = pose;
		}
	}

	/// <summary>
	/// Detects whether a tree animates a bone without changing any state.
	/// </summary>
	private sealed class BoneProbe : IAnimationPoseWriter
	{
		private readonly int _boneIndex;

		public BoneProbe(int boneIndex)
		{
			_boneIndex = boneIndex;
		}

		public bool Found { get; private set; }

		public void Write(int boneIndex, SrtTransform pose)
		{
			if (boneIndex == _boneIndex)
			{
				Found = true;
			}
		}
	}
}

