using System.ComponentModel;

namespace DigitalRiseModel.Animation;

/// <summary>
/// One layer of a <see cref="BlendedAnimationClip"/>: a clip together with the weight, time
/// offset, optional bone filter and playback flags used when the layer is sampled.
/// </summary>
/// <remarks>
/// A layer is plain data. It does not advance or sample anything itself; a consumer combines
/// the layers of a <see cref="BlendedAnimationClip"/> into a single pose. Changing a property
/// notifies the owning <see cref="BlendedAnimationClip"/>, which re-bakes on the next access.
/// </remarks>
public sealed class AnimationBlendLayer : INotifyPropertyChanged
{
	/// <summary>
	/// The <see cref="PropertyChanged"/> name raised when the bone filter changes. The filter is
	/// mutated through methods rather than a settable property, so this name stands in for it.
	/// </summary>
	public const string BoneFilterPropertyName = "BoneFilter";

	private float _weight = 1f;
	private TimeSpan _timeOffset;
	private HashSet<int>? _boneFilter;
	private AnimationFlags _flags;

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

	/// <inheritdoc />
	public event PropertyChangedEventHandler? PropertyChanged;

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

			if (_weight == value)
			{
				return;
			}

			_weight = value;
			OnPropertyChanged(nameof(Weight));
		}
	}

	/// <summary>
	/// Gets or sets the time added to the layer's sampling time. A negative offset moves the
	/// sample earlier; whether that wraps or clamps depends on <see cref="Flags"/>.
	/// </summary>
	public TimeSpan TimeOffset
	{
		get => _timeOffset;
		set
		{
			if (_timeOffset == value)
			{
				return;
			}

			_timeOffset = value;
			OnPropertyChanged(nameof(TimeOffset));
		}
	}

	/// <summary>
	/// Gets a value indicating whether this layer restricts itself to a subset of bones. When
	/// <see langword="false"/>, the layer affects every bone its clip animates.
	/// </summary>
	public bool HasBoneFilter => _boneFilter is not null;

	/// <summary>
	/// Gets whether the layer affects the specified bone. Only meaningful when
	/// <see cref="HasBoneFilter"/> is <see langword="true"/>; otherwise the layer affects every
	/// bone the clip animates, so there is no filter to test against.
	/// </summary>
	/// <param name="boneIndex">The bone index to test, compared against <see cref="AnimationChannel.BoneIndex"/>.</param>
	/// <returns><see langword="true"/> if the bone is in the filter; otherwise, <see langword="false"/>.</returns>
	/// <exception cref="InvalidOperationException">The layer has no bone filter.</exception>
	public bool IsInBoneFilter(int boneIndex)
	{
		return _boneFilter is { } filter
			? filter.Contains(boneIndex)
			: throw new InvalidOperationException(
				"The layer has no bone filter. Check HasBoneFilter before calling IsInBoneFilter.");
	}

	/// <summary>
	/// Removes the bone filter so the layer affects every bone its clip animates.
	/// </summary>
	public void ClearBoneFilter()
	{
		if (_boneFilter is null)
		{
			return;
		}

		_boneFilter = null;
		OnPropertyChanged(BoneFilterPropertyName);
	}

	/// <summary>
	/// Restricts the layer to the specified bone. The first call creates the filter; later calls
	/// add to it. Adding a bone that is already in the filter does nothing.
	/// </summary>
	/// <param name="boneIndex">The bone index to allow, compared against <see cref="AnimationChannel.BoneIndex"/>.</param>
	public void AddToBoneFilter(int boneIndex)
	{
		_boneFilter ??= [];

		if (_boneFilter.Add(boneIndex))
		{
			OnPropertyChanged(BoneFilterPropertyName);
		}
	}

	/// <summary>
	/// Gets or sets the playback flags that define how the layer's time is mapped onto its clip.
	/// Defaults to <see cref="AnimationFlags.None"/>.
	/// </summary>
	public AnimationFlags Flags
	{
		get => _flags;
		set
		{
			if (_flags == value)
			{
				return;
			}

			_flags = value;
			OnPropertyChanged(nameof(Flags));
		}
	}

	private void OnPropertyChanged(string propertyName)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}
