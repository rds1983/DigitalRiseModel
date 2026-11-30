using System.ComponentModel;

namespace DigitalRiseModel.Animation;

/// <summary>
/// One layer of an <see cref="AnimationBlendNode"/>: a node together with the weight, time
/// offset, optional bone filter and playback flags used when the layer is evaluated.
/// </summary>
/// <remarks>
/// A layer is plain data. It does not evaluate anything itself; the owning
/// <see cref="AnimationBlendNode"/> walks its layers and combines their poses. Changing a property
/// raises <see cref="PropertyChanged"/> so a consumer that caches derived state can react, but the
/// blend node itself evaluates live and needs no invalidation.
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
	private string _name = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationBlendLayer"/> class.
	/// </summary>
	/// <param name="node">The node this layer evaluates.</param>
	/// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
	public AnimationBlendLayer(AnimationTreeNode node)
	{
		ArgumentNullException.ThrowIfNull(node);

		Node = node;
		_name = node.Name;
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="AnimationBlendLayer"/> class from a single
	/// clip. The clip is wrapped in an <see cref="AnimationClipNode"/>, so this is the same as
	/// passing that node to <see cref="AnimationBlendLayer(AnimationTreeNode)"/>.
	/// </summary>
	/// <param name="clip">The clip this layer evaluates.</param>
	/// <exception cref="ArgumentNullException"><paramref name="clip"/> is <see langword="null"/>.</exception>
	public AnimationBlendLayer(AnimationClip clip)
		: this(new AnimationClipNode(clip))
	{
	}

	/// <inheritdoc />
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// Gets the node this layer evaluates.
	/// </summary>
	public AnimationTreeNode Node { get; }

	/// <summary>
	/// Gets or sets the layer's name. Defaults to the node's name, so a layer over a clip reads
	/// as that clip; set it to distinguish layers over the same node. Empty names are reported as
	/// the node's name.
	/// </summary>
	public string Name
	{
		get => _name.Length == 0 ? Node.Name : _name;
		set
		{
			string name = value ?? string.Empty;

			if (_name == name)
			{
				return;
			}

			_name = name;
			OnPropertyChanged(nameof(Name));
		}
	}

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
	/// <see langword="false"/>, the layer affects every bone its node animates.
	/// </summary>
	public bool HasBoneFilter => _boneFilter is not null;

	/// <summary>
	/// Gets whether the layer affects the specified bone. Only meaningful when
	/// <see cref="HasBoneFilter"/> is <see langword="true"/>; otherwise the layer affects every
	/// bone the node animates, so there is no filter to test against.
	/// </summary>
	/// <param name="boneIndex">The bone index to test.</param>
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
	/// Removes the bone filter so the layer affects every bone its node animates.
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
	/// <param name="boneIndex">The bone index to allow.</param>
	public void AddToBoneFilter(int boneIndex)
	{
		_boneFilter ??= [];

		if (_boneFilter.Add(boneIndex))
		{
			OnPropertyChanged(BoneFilterPropertyName);
		}
	}

	/// <summary>
	/// Gets or sets the playback flags that define how the layer's time is mapped onto its node.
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

	/// <summary>
	/// Maps a time on the blend timeline onto this layer's node, placing the layer at its
	/// <see cref="TimeOffset"/> and applying its <see cref="Flags"/>: reverse playback flips the
	/// time and looping wraps it, otherwise it is clamped to the node.
	/// </summary>
	/// <param name="time">The time on the blend timeline.</param>
	/// <returns>The time to evaluate the layer's node at.</returns>
	public TimeSpan MapTime(TimeSpan time)
	{
		return AnimationTimeMap.Map(time, Node.Duration, TimeOffset, Flags);
	}

	private void OnPropertyChanged(string propertyName)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}
