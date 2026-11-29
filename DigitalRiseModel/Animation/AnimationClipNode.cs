namespace DigitalRiseModel.Animation;

/// <summary>
/// A leaf animation node that samples a single <see cref="AnimationClip"/>.
/// </summary>
public sealed class AnimationClipNode : AnimationTreeNode
{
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

	/// <inheritdoc />
	public override string Name => Clip.Name;

	/// <inheritdoc />
	public override float Duration => Clip.Duration;

	/// <inheritdoc />
	public override void Evaluate(TimeSpan time, IAnimationPoseWriter writer)
	{
		ArgumentNullException.ThrowIfNull(writer);

		foreach (AnimationChannel channel in Clip.Channels)
		{
			if (channel.Keyframes.Length == 0)
			{
				continue;
			}

			writer.Write(channel.BoneIndex, channel.Sample(time));
		}
	}
}
