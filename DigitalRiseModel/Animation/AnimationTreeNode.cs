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
	/// Gets the layer that owns this node, or <see langword="null"/> when the node is not in a
	/// layer. A node belongs to at most one layer.
	/// </summary>
	public AnimationBlendLayer? ParentLayer { get; internal set; }

	/// <summary>
	/// Gets the duration of this node in seconds.
	/// </summary>
	public abstract float Duration { get; }

	/// <summary>
	/// Evaluates this node at the specified time, writing each animated bone's pose into
	/// <paramref name="context"/>.
	/// </summary>
	/// <param name="time">The time within the node.</param>
	/// <param name="context">The context that accumulates the pose.</param>
	/// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
	internal abstract void Evaluate(TimeSpan time, AnimationContext context);

	/// <summary>
	/// Notifies the owning layer that this node changed, which walks up to the root blend and
	/// invalidates every cached value on the way.
	/// </summary>
	protected internal virtual void Invalidate()
	{
		ParentLayer?.Invalidate();
	}
}
