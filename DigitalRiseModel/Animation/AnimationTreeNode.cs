namespace DigitalRiseModel.Animation;

/// <summary>
/// A node in an animation tree. A tree is evaluated on demand at a time, writing the pose of
/// every bone it animates.
/// </summary>
/// <remarks>
/// Leaves are <see cref="AnimationClipNode"/> instances, which sample one
/// <see cref="AnimationClip"/>; branches are <see cref="AnimationBlendNode"/> instances, which
/// combine their layers. Evaluation is stateless, so the same tree can be sampled at any time
/// without preparing or caching anything.
/// </remarks>
public abstract class AnimationTreeNode
{
	/// <summary>
	/// Gets the node name. A clip node reports its clip's name; a blend node reports its first
	/// layer's name, or an empty string when it has no layers.
	/// </summary>
	public abstract string Name { get; }

	/// <summary>
	/// Gets the duration of this node in seconds.
	/// </summary>
	public abstract float Duration { get; }

	/// <summary>
	/// Evaluates this node at the specified time and writes each animated bone's pose to
	/// <paramref name="writer"/>.
	/// </summary>
	/// <param name="time">The time within the node.</param>
	/// <param name="writer">The receiver of the bone poses.</param>
	/// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
	public abstract void Evaluate(TimeSpan time, IAnimationPoseWriter writer);
}
