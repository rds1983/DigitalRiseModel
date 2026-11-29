namespace DigitalRiseModel.Animation;

/// <summary>
/// Controls how <see cref="AnimationController"/> plays a clip.
/// </summary>
[Flags]
public enum AnimationFlags
{
	/// <summary>
	/// No flags. The clip plays once, forwards, and stops on its last frame.
	/// </summary>
	None = 0,

	/// <summary>
	/// Wraps playback when it reaches either end of the clip.
	/// </summary>
	Loop = 1,

	/// <summary>
	/// Plays the clip from its end to its start.
	/// </summary>
	PlayBackwards = 2
}
