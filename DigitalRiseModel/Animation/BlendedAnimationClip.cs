using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace DigitalRiseModel.Animation;

/// <summary>
/// A stack of weighted animation layers that are baked into a single animation clip.
/// </summary>
/// <remarks>
/// <para>
/// The layers are combined lazily. Changing <see cref="Layers"/> marks the baked
/// <see cref="Duration"/> and <see cref="Channels"/> stale, and they are rebuilt on the next
/// access. Editing a layer's properties (its clip, weight, offset, filter or flags) in place
/// does not mark them stale; remove and re-add the layer if a property changes.
/// </para>
/// <para>
/// Each bone is baked from the layers that animate it and pass their <see cref="AnimationBlendLayer.BoneFilter"/>:
/// the key times are the union of the layers' offset-shifted keyframes, and the pose at each key
/// time is the weighted blend of those layers. <see cref="AnimationBlendLayer.TimeOffset"/> places
/// the layer on the blended timeline and <see cref="AnimationBlendLayer.Flags"/> map the blended
/// time onto the layer's clip (looping wraps, reverse playback flips it).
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

				if (layer.BoneFilter is { } filter && !filter.Contains(channel.BoneIndex))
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

		TimeSpan total = TimeSpan.FromSeconds(duration);
		var channels = new AnimationChannel[contributions.Count];
		int channelIndex = 0;

		foreach (KeyValuePair<int, List<Contribution>> entry in contributions)
		{
			List<Contribution> list = entry.Value;
			var times = new SortedSet<TimeSpan>
			{
				TimeSpan.Zero,
				total
			};

			foreach (Contribution contribution in list)
			{
				foreach (AnimationChannelKeyframe keyframe in contribution.Channel.Keyframes)
				{
					TimeSpan time = ShiftKeyframe(contribution.Layer, keyframe.Time);

					if (time >= TimeSpan.Zero && time <= total)
					{
						times.Add(time);
					}
				}
			}

			var keyframes = new AnimationChannelKeyframe[times.Count];
			int keyframeIndex = 0;

			foreach (TimeSpan time in times)
			{
				keyframes[keyframeIndex++] = new AnimationChannelKeyframe(
					time,
					Blend(list, time));
			}

			channels[channelIndex++] = new AnimationChannel(entry.Key, keyframes)
			{
				TranslationInterpolation = AnimationInterpolation.Linear,
				RotationInterpolation = AnimationInterpolation.Linear,
				ScaleInterpolation = AnimationInterpolation.Linear
			};
		}

		_duration = duration;
		_channels = channels;
		_isDirty = false;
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
		double seconds = time.TotalSeconds - layer.TimeOffset.TotalSeconds;

		if ((layer.Flags & AnimationFlags.PlayBackwards) != 0)
		{
			seconds = clipDuration - seconds;
		}

		if (clipDuration <= 0.0)
		{
			return TimeSpan.Zero;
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
	/// Maps one of the layer's clip keyframe times onto the blended timeline, mirroring
	/// <see cref="MapTime"/> so the baked key times line up with the sampled poses.
	/// </summary>
	private static TimeSpan ShiftKeyframe(AnimationBlendLayer layer, TimeSpan keyframeTime)
	{
		double clipDuration = layer.Clip.Duration;
		double seconds = keyframeTime.TotalSeconds;

		if ((layer.Flags & AnimationFlags.PlayBackwards) != 0)
		{
			seconds = clipDuration - seconds;
		}

		return TimeSpan.FromSeconds(seconds + layer.TimeOffset.TotalSeconds);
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
