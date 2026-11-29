namespace DigitalRiseModel.Animation;

/// <summary>
/// Receives the bone poses produced when an <see cref="AnimationTreeNode"/> is evaluated.
/// </summary>
public interface IAnimationPoseWriter
{
	/// <summary>
	/// Writes the pose of one bone. A node may write the same bone more than once, so the writer
	/// decides how repeated poses combine.
	/// </summary>
	/// <param name="boneIndex">The index of the bone in <see cref="DrModel.Bones"/>.</param>
	/// <param name="pose">The bone pose.</param>
	void Write(int boneIndex, SrtTransform pose);
}
