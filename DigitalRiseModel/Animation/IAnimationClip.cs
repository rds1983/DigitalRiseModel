namespace DigitalRiseModel.Animation;

/// <summary>
/// The data an <see cref="AnimationController"/> needs to play an animation: a name, a
/// duration and the channels it writes into a model instance.
/// </summary>
/// <remarks>
/// Implement this to feed the controller a clip of your own. The controller advances
/// <see cref="Duration"/> and applies the pose of every channel in <see cref="Channels"/>.
/// </remarks>
public interface IAnimationClip
{
	/// <summary>
	/// Gets the clip name.
	/// </summary>
	string Name { get; }

	/// <summary>
	/// Gets the clip duration in seconds.
	/// </summary>
	float Duration { get; }

	/// <summary>
	/// Gets the channels sampled when the clip plays.
	/// </summary>
	IReadOnlyList<AnimationChannel> Channels { get; }

	/// <summary>
	/// Gets an object that identifies this clip, for the caller's own use.
	/// </summary>
	object? Tag { get; }
}
