namespace DigitalRiseModel.Animation;

/// <summary>
/// One layer of a <see cref="BlendedAnimationClip"/>: a clip together with the weight, time
/// offset, optional bone filter and playback flags used when the layer is sampled.
/// </summary>
/// <remarks>
/// A layer is plain data. It does not advance or sample anything itself; a consumer combines
/// the layers of a <see cref="BlendedAnimationClip"/> into a single pose.
/// </remarks>
public sealed class AnimationBlendLayer
{
	private float _weight = 1f;

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationBlendLayer"/> class.
	/// </summary>
	/// <param name="clip">The clip this layer samples.</param>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public AnimationBlendLayer(AnimationClip clip)
	{
		ArgumentNullException.ThrowIfNull(clip);

		Clip = clip;
	}

	/// <summary>
	/// Gets the clip this layer samples.
	/// </summary>
	public AnimationClip Clip { get; }

	/// <summary>
	/// Gets or sets how much this layer contributes to the blended pose. Must be non-negative;
	/// a weight of zero leaves the pose unchanged. Defaults to 1.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The assigned value is negative.</exception>
	public float Weight
	{
		get => _weight;
		set
		{
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			_weight = value;
		}
	}

	/// <summary>
	/// Gets or sets the time added to the layer's sampling time. A negative offset moves the
	/// sample earlier; whether that wraps or clamps depends on <see cref="Flags"/>.
	/// </summary>
	public TimeSpan TimeOffset { get; set; }

	/// <summary>
	/// Gets or sets the set of bone indices this layer affects, or <see langword="null"/> to
	/// affect every bone the clip animates. Indices are compared against
	/// <see cref="AnimationChannel.BoneIndex"/>.
	/// </summary>
	public HashSet<int>? BoneFilter { get; set; }

	/// <summary>
	/// Gets or sets the playback flags that define how the layer's time is mapped onto its clip.
	/// Defaults to <see cref="AnimationFlags.None"/>.
	/// </summary>
	public AnimationFlags Flags { get; set; }
}
