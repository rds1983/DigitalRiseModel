namespace DigitalRiseModel.Animation;

/// <summary>
/// A leaf animation node that samples a single <see cref="AnimationClip"/>.
/// </summary>
/// <remarks>
/// The node maps the time it is evaluated at through its <see cref="TimeOffset"/> and
/// <see cref="Flags"/>, so it can be shifted, looped or played backwards on its own. That makes it
/// a drop-in for a one-layer <see cref="AnimationBlendNode"/>, so a single clip does not need to be
/// wrapped in a blend.
/// </remarks>
public sealed class AnimationClipNode : AnimationTreeNode
{
	private TimeSpan _timeOffset;
	private AnimationFlags _flags;

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationClipNode"/> class.
	/// </summary>
	/// <param name="clip">The clip sampled by this node.</param>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public AnimationClipNode(AnimationClip clip)
	{
		ArgumentNullException.ThrowIfNull(clip);

		Clip = clip;
	}

	/// <summary>
	/// Gets the clip sampled by this node.
	/// </summary>
	public AnimationClip Clip { get; }

	/// <summary>
	/// Gets or sets the time added to the sampling time. A negative offset moves the sample
	/// earlier; whether that wraps or clamps depends on <see cref="Flags"/>.
	/// </summary>
	public TimeSpan TimeOffset
	{
		get => _timeOffset;
		set => _timeOffset = value;
	}

	/// <summary>
	/// Gets or sets the playback flags that define how the time is mapped onto the clip.
	/// Defaults to <see cref="AnimationFlags.None"/>.
	/// </summary>
	public AnimationFlags Flags
	{
		get => _flags;
		set => _flags = value;
	}

	/// <inheritdoc />
	public override string Name => Clip.Name;

	/// <inheritdoc />
	public override float Duration => Clip.Duration;

	/// <inheritdoc />
	public override void Evaluate(TimeSpan time, IAnimationPoseWriter writer)
	{
		ArgumentNullException.ThrowIfNull(writer);

		TimeSpan sampleTime = AnimationTimeMap.Map(time, Clip.Duration, TimeOffset, Flags);

		foreach (AnimationChannel channel in Clip.Channels)
		{
			if (channel.Keyframes.Length == 0)
			{
				continue;
			}

			writer.Write(channel.BoneIndex, channel.Sample(sampleTime));
		}
	}
}
