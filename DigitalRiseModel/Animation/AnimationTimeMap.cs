namespace DigitalRiseModel.Animation;

/// <summary>
/// Maps a time on a parent timeline onto a clip or node's own time range, applying an offset and
/// the playback flags. Shared by <see cref="AnimationClipNode"/> and
/// <see cref="AnimationBlendLayer"/> so both reverse and loop the same way.
/// </summary>
internal static class AnimationTimeMap
{
	/// <summary>
	/// Maps <paramref name="time"/> onto a range of <paramref name="duration"/> seconds.
	/// </summary>
	/// <param name="time">The time on the parent timeline.</param>
	/// <param name="duration">The length of the target range in seconds.</param>
	/// <param name="offset">Time added before mapping, moving the sample later.</param>
	/// <param name="flags">
	/// <see cref="AnimationFlags.PlayBackwards"/> reverses the mapped time and
	/// <see cref="AnimationFlags.Loop"/> wraps it; otherwise it is clamped to the range.
	/// </param>
	/// <returns>The time to sample the target range at.</returns>
	public static TimeSpan Map(TimeSpan time, float duration, TimeSpan offset, AnimationFlags flags)
	{
		double length = duration;

		if (length <= 0.0)
		{
			return TimeSpan.Zero;
		}

		double seconds = time.TotalSeconds - offset.TotalSeconds;

		if ((flags & AnimationFlags.PlayBackwards) != 0)
		{
			seconds = length - seconds;
		}

		if ((flags & AnimationFlags.Loop) != 0)
		{
			seconds %= length;

			if (seconds < 0.0)
			{
				seconds += length;
			}
		}
		else
		{
			seconds = Math.Clamp(seconds, 0.0, length);
		}

		return TimeSpan.FromSeconds(seconds);
	}
}
