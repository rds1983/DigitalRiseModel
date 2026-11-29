using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Animation;

/// <summary>
/// Plays animation clips from a <see cref="DrModelInstance"/> model by writing keyframe
/// poses into the instance's local bone transforms.
/// </summary>
public sealed class AnimationController
{
	private readonly DrModelInstance _instance;
	private IAnimationClip? _currentClip;
	private TimeSpan _time;
	private bool _isPlaying;
	private float _speed = 1f;

	private IAnimationClip? _fadeFromClip;
	private AnimationFlags _fadeFromFlags;
	private TimeSpan _fadeFromTime;
	private TimeSpan _fadeDuration;
	private TimeSpan _fadeElapsed;
	private SrtTransform[] _fadePoses = [];
	private bool[] _fadeHasPose = [];
	private readonly List<int> _fadeTouched = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationController"/> class.
	/// </summary>
	/// <param name="instance">The model instance to animate.</param>
	/// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
	public AnimationController(DrModelInstance instance)
	{
		ArgumentNullException.ThrowIfNull(instance);

		_instance = instance;
	}

	/// <summary>
	/// Gets the animated model instance.
	/// </summary>
	public DrModelInstance Instance => _instance;

	/// <summary>
	/// Gets the clip that is currently playing, or <see langword="null"/> when no clip is active.
	/// </summary>
	public IAnimationClip? CurrentClip => _currentClip;

	/// <summary>
	/// Gets the current time within <see cref="CurrentClip"/>.
	/// </summary>
	public TimeSpan Time => _time;

	/// <summary>
	/// Gets the duration of <see cref="CurrentClip"/>, or <see cref="TimeSpan.Zero"/>
	/// when no clip is active.
	/// </summary>
	public TimeSpan Duration => _currentClip is null
		? TimeSpan.Zero
		: TimeSpan.FromSeconds(_currentClip.Duration);

	/// <summary>
	/// Gets a value indicating whether a clip is currently advancing.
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
	/// use <see cref="PlayBackwards"/> for reverse playback. Defaults to 1.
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
	public bool IsCrossfading => _fadeFromClip is not null;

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

		Play(clip, flags);
		return true;
	}

	/// <summary>
	/// Plays a clip from its beginning. All bones are first reset to the model's bind pose,
	/// then the clip's first frame is applied.
	/// </summary>
	/// <param name="clip">The clip to play.</param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public void Play(IAnimationClip clip, AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clip);

		Flags = flags;
		ResetToBindPose();
		_fadeFromClip = null;
		_currentClip = clip;
		_time = PlayBackwards
			? TimeSpan.FromSeconds(clip.Duration)
			: TimeSpan.Zero;
		_isPlaying = true;
		ApplyPose();
	}

	/// <summary>
	/// Crossfades to a clip by name from <see cref="DrModel.Animations"/>. The current pose is
	/// blended into the new clip's pose over <paramref name="crossfadeDuration"/>.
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

		Crossfade(clip, crossfadeDuration, flags);
		return true;
	}

	/// <summary>
	/// Crossfades to a clip. The current pose is blended into the new clip's pose over
	/// <paramref name="crossfadeDuration"/>.
	/// </summary>
	/// <param name="clip">The clip to crossfade to.</param>
	/// <param name="crossfadeDuration">
	/// The blend duration. Zero or negative starts the clip immediately without blending.
	/// </param>
	/// <param name="flags">
	/// Playback flags applied before the clip starts. Defaults to <see cref="AnimationFlags.None"/>.
	/// </param>
	/// <remarks>
	/// <para>
	/// The outgoing clip keeps advancing during the blend, so both poses are sampled at their
	/// own times. The incoming clip starts from its first frame and is played from there.
	/// </para>
	/// <para>
	/// Passing the clip that is already playing is a no-op, so a state machine can call this
	/// every frame without restarting the animation.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public void Crossfade(
		IAnimationClip clip,
		TimeSpan crossfadeDuration,
		AnimationFlags flags = AnimationFlags.None)
	{
		ArgumentNullException.ThrowIfNull(clip);

		if (ReferenceEquals(_currentClip, clip))
		{
			// Already playing this clip; restarting would jump the animation, so do nothing.
			return;
		}

		if (crossfadeDuration <= TimeSpan.Zero || _currentClip is null)
		{
			Play(clip, flags);
			return;
		}

		// Capture the pose that is on screen right now; it becomes the outgoing side of the
		// blend so the transition starts exactly where the previous clip left off. Its flags
		// are captured too, so the outgoing clip keeps its own loop/reverse behaviour while
		// the incoming clip uses the flags passed in.
		_fadeFromClip = _currentClip;
		_fadeFromFlags = Flags;
		_fadeFromTime = _time;
		_fadeDuration = crossfadeDuration;
		_fadeElapsed = TimeSpan.Zero;

		Flags = flags;

		_currentClip = clip;
		_time = PlayBackwards
			? TimeSpan.FromSeconds(clip.Duration)
			: TimeSpan.Zero;
		_isPlaying = true;

		_fadeTouched.Clear();
		ApplyPose();
	}

	/// <summary>
	/// Stops playback, clears the current clip and resets the instance to the bind pose.
	/// </summary>
	public void Stop()
	{
		_currentClip = null;
		_time = TimeSpan.Zero;
		_isPlaying = false;
		_fadeFromClip = null;
		ResetToBindPose();
	}

	/// <summary>
	/// Pauses playback without clearing the current clip.
	/// </summary>
	public void Pause()
	{
		_isPlaying = false;
	}

	/// <summary>
	/// Resumes the current clip from its current time. If the clip has finished,
	/// playback restarts from its beginning.
	/// </summary>
	public void Resume()
	{
		if (_currentClip is null)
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
	/// to the clip's duration. Playback state is not changed.
	/// </summary>
	/// <param name="time">The time within the current clip.</param>
	public void Seek(TimeSpan time)
	{
		if (_currentClip is null)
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
	/// Advances the current clip and applies its pose to the instance.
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

		// The outgoing clip keeps advancing even while playback is paused, so a crossfade can
		// finish without the incoming clip moving. It advances with the flags it was playing
		// under, not the ones the incoming clip was started with.
		if (_fadeFromClip is not null)
		{
			bool fadeFromBackwards = (_fadeFromFlags & AnimationFlags.PlayBackwards) != 0;

			_fadeElapsed += deltaTime;
			_fadeFromTime += TimeSpan.FromTicks(
				(long)(deltaTime.Ticks * (double)Speed * (fadeFromBackwards ? -1.0 : 1.0)));

			if (_fadeElapsed >= _fadeDuration)
			{
				_fadeFromClip = null;
			}
		}

		if (!_isPlaying || _currentClip is null)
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

	private void ResetToBindPose()
	{
		for (int i = 0; i < _instance.BoneCount; i++)
		{
			_instance.SetLocalTransform(i, _instance.Model.Bones[i].Transform);
		}
	}

	private void ApplyPose()
	{
		if (_currentClip is null)
		{
			return;
		}

		float blend = EvaluateBlend();

		if (blend >= 1f)
		{
			foreach (AnimationChannel channel in _currentClip.Channels)
			{
				if (channel.Keyframes.Length == 0)
				{
					continue;
				}

				SrtTransform pose = channel.Sample(_time);
				_instance.SetLocalTransform(channel.BoneIndex, pose.ToMatrix());
			}

			return;
		}

		// Collect the outgoing pose once, then blend the incoming clip over it. Channels that
		// only the outgoing clip animates must keep their pose, so blend onto the captured
		// values rather than sampling the incoming clip alone.
		CaptureFadePoses();

		foreach (AnimationChannel channel in _currentClip.Channels)
		{
			if (channel.Keyframes.Length == 0)
			{
				continue;
			}

			SrtTransform incoming = channel.Sample(_time);
			int boneIndex = channel.BoneIndex;

			if ((uint)boneIndex < (uint)_fadeHasPose.Length && _fadeHasPose[boneIndex])
			{
				incoming = SrtTransform.Interpolate(
					_fadePoses[boneIndex],
					incoming,
					blend,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear);
			}

			_instance.SetLocalTransform(boneIndex, incoming.ToMatrix());
		}
	}

	/// <summary>
	/// Samples the outgoing clip into the blend buffers and applies any bones the incoming clip
	/// does not touch, so they do not snap back to the bind pose mid-fade.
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

		if (_fadeFromClip is null)
		{
			return;
		}

		TimeSpan outgoingTime = ClampFadeTime(
			_fadeFromTime,
			TimeSpan.FromSeconds(_fadeFromClip.Duration));

		foreach (AnimationChannel channel in _fadeFromClip.Channels)
		{
			if (channel.Keyframes.Length == 0)
			{
				continue;
			}

			int boneIndex = channel.BoneIndex;

			if ((uint)boneIndex >= (uint)boneCount)
			{
				continue;
			}

			SrtTransform pose = channel.Sample(outgoingTime);

			if (!_fadeHasPose[boneIndex])
			{
				_fadeHasPose[boneIndex] = true;
				_fadeTouched.Add(boneIndex);
			}

			// Only fade-out bones that the incoming clip leaves alone; the rest are blended
			// inside the loop above.
			if (!AnimatesBone(_currentClip, boneIndex))
			{
				_instance.SetLocalTransform(boneIndex, pose.ToMatrix());
			}

			_fadePoses[boneIndex] = pose;
		}
	}

	private float EvaluateBlend()
	{
		if (_fadeFromClip is null || _fadeDuration <= TimeSpan.Zero)
		{
			return 1f;
		}

		float amount = (float)(_fadeElapsed.Ticks / (double)_fadeDuration.Ticks);
		return Math.Clamp(amount, 0f, 1f);
	}

	/// <summary>
	/// Maps the outgoing clip's time onto its range using the flags it was playing under, so a
	/// looping clip wraps and a non-looping one holds on its end frame.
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

	private static bool AnimatesBone(IAnimationClip? clip, int boneIndex)
	{
		if (clip is null)
		{
			return false;
		}

		foreach (AnimationChannel channel in clip.Channels)
		{
			if (channel.BoneIndex == boneIndex && channel.Keyframes.Length > 0)
			{
				return true;
			}
		}

		return false;
	}
}
