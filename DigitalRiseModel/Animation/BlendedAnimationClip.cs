using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace DigitalRiseModel.Animation;

/// <summary>
/// A stack of weighted animation layers that are baked into a single animation clip.
/// </summary>
/// <remarks>
/// <para>
/// The layers are combined lazily. Changing <see cref="Layers"/> or a layer's properties marks
/// the baked <see cref="Duration"/> and <see cref="Channels"/> stale, and they are rebuilt on the
/// next access. Editing a layer's <see cref="AnimationBlendLayer.Clip"/> contents in place is not
/// detected; remove and re-add the layer if a clip's keyframes change.
/// </para>
/// <para>
/// Each bone is baked from the layers that animate it and pass their
/// <see cref="AnimationBlendLayer.HasBoneFilter"/> and
/// <see cref="AnimationBlendLayer.IsInBoneFilter(int)"/>: the key times are the union of the
/// layers' offset-shifted keyframes, and the pose at each key time is the weighted blend of those
/// layers. <see cref="AnimationBlendLayer.TimeOffset"/> places the layer on the blended timeline
/// and <see cref="AnimationBlendLayer.Flags"/> map the blended time onto the layer's clip:
/// <see cref="AnimationFlags.PlayBackwards"/> reverses it and <see cref="AnimationFlags.Loop"/>
/// wraps it, repeating its keyframes across the whole blended duration.
/// </para>
/// </remarks>
public sealed class BlendedAnimationClip : IAnimationClip
{
	private readonly ObservableCollection<AnimationBlendLayer> _layers = [];

	private float _duration;
	private IReadOnlyList<AnimationChannel> _channels = [];
	private bool _isDirty = true;

	/// <summary>
	/// Initializes a new instance of the <see cref="BlendedAnimationClip"/> class.
	/// </summary>
	public BlendedAnimationClip()
	{
		_layers.CollectionChanged += OnLayersChanged;
	}

	/// <summary>
	/// Gets the layers combined into the blended pose, in the order they were added. Changing
	/// the collection invalidates the baked duration and channels.
	/// </summary>
	public ObservableCollection<AnimationBlendLayer> Layers => _layers;

	/// <summary>
	/// Gets the clip name, taken from the first layer's clip, or an empty string when there is
	/// no layer.
	/// </summary>
	public string Name => _layers.Count == 0 ? string.Empty : _layers[0].Clip.Name;

	/// <summary>
	/// Gets the clip duration in seconds: the latest time any layer's clip reaches, that is the
	/// largest <see cref="AnimationBlendLayer.TimeOffset"/> plus the layer clip's duration.
	/// </summary>
	public float Duration
	{
		get
		{
			RebuildIfDirty();
			return _duration;
		}
	}

	/// <summary>
	/// Gets the baked channels, one per animated bone. Each channel's keyframes are the union of
	/// the contributing layers' key times and its poses are their weighted blend. Channels that
	/// no layer animates are absent.
	/// </summary>
	public IReadOnlyList<AnimationChannel> Channels
	{
		get
		{
			RebuildIfDirty();
			return _channels;
		}
	}

	/// <summary>
	/// Gets or sets an object that identifies this clip, for the caller's own use.
	/// </summary>
	public object? Tag { get; set; }

	private void OnLayersChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Reset)
		{
			// Clear() reports no old items, so drop every handler we know about.
			foreach (AnimationBlendLayer layer in _layers)
			{
				layer.PropertyChanged -= OnLayerPropertyChanged;
			}
		}
		else
		{
			if (e.OldItems is not null)
			{
				foreach (AnimationBlendLayer layer in e.OldItems)
				{
					layer.PropertyChanged -= OnLayerPropertyChanged;
				}
			}

			if (e.NewItems is not null)
			{
				foreach (AnimationBlendLayer layer in e.NewItems)
				{
					layer.PropertyChanged += OnLayerPropertyChanged;
				}
			}
		}

		_isDirty = true;
	}

	private void OnLayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		_isDirty = true;
	}

	private void RebuildIfDirty()
	{
		if (!_isDirty)
		{
			return;
		}

		// Duration is the furthest any layer's clip reaches on the blended timeline.
		float duration = 0f;

		foreach (AnimationBlendLayer layer in _layers)
		{
			float layerEnd = (float)layer.TimeOffset.TotalSeconds + layer.Clip.Duration;
			duration = MathF.Max(duration, layerEnd);
		}

		duration = MathF.Max(0f, duration);
		double totalSeconds = duration;

		// Collect, per bone, the layers that contribute to it. Layers with a zero weight or
		// excluded by the bone filter contribute nothing.
		var contributions = new SortedDictionary<int, List<Contribution>>();

		foreach (AnimationBlendLayer layer in _layers)
		{
			float weight = layer.Weight;

			if (weight <= 0f)
			{
				continue;
			}

			foreach (AnimationChannel channel in layer.Clip.Channels)
			{
				if (channel.Keyframes.Length == 0)
				{
					continue;
				}

				if (layer.HasBoneFilter && !layer.IsInBoneFilter(channel.BoneIndex))
				{
					continue;
				}

				if (!contributions.TryGetValue(channel.BoneIndex, out List<Contribution>? list))
				{
					list = [];
					contributions[channel.BoneIndex] = list;
				}

				list.Add(new Contribution(layer, channel, weight));
			}
		}

		var channels = new AnimationChannel[contributions.Count];
		int channelIndex = 0;

		foreach (KeyValuePair<int, List<Contribution>> entry in contributions)
		{
			List<Contribution> list = entry.Value;
			var times = new SortedSet<TimeSpan>
			{
				TimeSpan.Zero,
				TimeSpan.FromSeconds(totalSeconds)
			};

			foreach (Contribution contribution in list)
			{
				AddKeyTimes(contribution, totalSeconds, times);
			}

			var keyframes = new AnimationChannelKeyframe[times.Count];
			int keyframeIndex = 0;

			foreach (TimeSpan time in times)
			{
				keyframes[keyframeIndex++] = new AnimationChannelKeyframe(
					time,
					Blend(list, time));
			}

			channels[channelIndex++] = new AnimationChannel(entry.Key, keyframes);
		}

		_duration = duration;
		_channels = channels;
		_isDirty = false;
	}

	/// <summary>
	/// Adds the contributing channel's key times to the blended timeline. A looping layer
	/// repeats its keyframes every clip duration, with a key on each wrap boundary, so it keeps
	/// animating past the end of its clip; a non-looping layer contributes its keyframes once and
	/// holds its first and last pose outside them.
	/// </summary>
	private static void AddKeyTimes(
		Contribution contribution,
		double totalSeconds,
		SortedSet<TimeSpan> times)
	{
		AnimationBlendLayer layer = contribution.Layer;
		double clipDuration = layer.Clip.Duration;
		double offset = layer.TimeOffset.TotalSeconds;
		bool loop = (layer.Flags & AnimationFlags.Loop) != 0;
		bool reverse = (layer.Flags & AnimationFlags.PlayBackwards) != 0;

		if (clipDuration <= 0.0)
		{
			AddClamped(times, offset, totalSeconds);
			return;
		}

		if (loop)
		{
			// Wrap boundaries, so the cyclic seam is a key even when no keyframe lands on it.
			int firstBoundary = (int)Math.Ceiling(-offset / clipDuration);
			int lastBoundary = (int)Math.Floor((totalSeconds - offset) / clipDuration);

			for (int k = firstBoundary; k <= lastBoundary; k++)
			{
				AddClamped(times, offset + k * clipDuration, totalSeconds);
			}

			foreach (AnimationChannelKeyframe keyframe in contribution.Channel.Keyframes)
			{
				double baseTime = offset + MapKeyframe(keyframe.Time, clipDuration, reverse);
				int firstRepeat = (int)Math.Ceiling(-baseTime / clipDuration);
				int lastRepeat = (int)Math.Floor((totalSeconds - baseTime) / clipDuration);

				for (int k = firstRepeat; k <= lastRepeat; k++)
				{
					AddClamped(times, baseTime + k * clipDuration, totalSeconds);
				}
			}

			return;
		}

		AddClamped(times, offset, totalSeconds);
		AddClamped(times, offset + clipDuration, totalSeconds);

		foreach (AnimationChannelKeyframe keyframe in contribution.Channel.Keyframes)
		{
			AddClamped(
				times,
				offset + MapKeyframe(keyframe.Time, clipDuration, reverse),
				totalSeconds);
		}
	}

	private static double MapKeyframe(TimeSpan time, double clipDuration, bool reverse)
	{
		return reverse ? clipDuration - time.TotalSeconds : time.TotalSeconds;
	}

	private static void AddClamped(SortedSet<TimeSpan> times, double seconds, double totalSeconds)
	{
		if (seconds >= 0.0 && seconds <= totalSeconds)
		{
			times.Add(TimeSpan.FromSeconds(seconds));
		}
	}

	/// <summary>
	/// Blends the contributing channels at the blended time. Poses are weighted by
	/// <see cref="AnimationBlendLayer.Weight"/>; translation and scale average linearly and
	/// rotation uses spherical interpolation.
	/// </summary>
	private static SrtTransform Blend(List<Contribution> list, TimeSpan time)
	{
		SrtTransform result = default;
		float totalWeight = 0f;
		bool hasResult = false;

		foreach (Contribution contribution in list)
		{
			SrtTransform pose = contribution.Channel.Sample(MapTime(contribution.Layer, time));
			float weight = contribution.Weight;

			if (!hasResult)
			{
				result = pose;
				totalWeight = weight;
				hasResult = true;
				continue;
			}

			totalWeight += weight;
			float amount = weight / totalWeight;

			result = SrtTransform.Interpolate(
				result,
				pose,
				amount,
				AnimationInterpolation.Linear,
				AnimationInterpolation.Linear,
				AnimationInterpolation.Linear);
		}

		return hasResult ? result : SrtTransform.Identity;
	}

	/// <summary>
	/// Maps a blended time onto the layer's clip, placing the layer at its
	/// <see cref="AnimationBlendLayer.TimeOffset"/> and applying its
	/// <see cref="AnimationBlendLayer.Flags"/>: reverse playback flips the time and looping
	/// wraps it, otherwise it is clamped to the clip.
	/// </summary>
	private static TimeSpan MapTime(AnimationBlendLayer layer, TimeSpan time)
	{
		double clipDuration = layer.Clip.Duration;

		if (clipDuration <= 0.0)
		{
			return TimeSpan.Zero;
		}

		double seconds = time.TotalSeconds - layer.TimeOffset.TotalSeconds;

		if ((layer.Flags & AnimationFlags.PlayBackwards) != 0)
		{
			seconds = clipDuration - seconds;
		}

		if ((layer.Flags & AnimationFlags.Loop) != 0)
		{
			seconds %= clipDuration;

			if (seconds < 0.0)
			{
				seconds += clipDuration;
			}
		}
		else
		{
			seconds = Math.Clamp(seconds, 0.0, clipDuration);
		}

		return TimeSpan.FromSeconds(seconds);
	}

	/// <summary>
	/// A layer channel that contributes to one bone, with the layer weight copied so the blend
	/// does not read it repeatedly.
	/// </summary>
	private readonly struct Contribution
	{
		public Contribution(AnimationBlendLayer layer, AnimationChannel channel, float weight)
		{
			Layer = layer;
			Channel = channel;
			Weight = weight;
		}

		public AnimationBlendLayer Layer { get; }

		public AnimationChannel Channel { get; }

		public float Weight { get; }
	}
}
