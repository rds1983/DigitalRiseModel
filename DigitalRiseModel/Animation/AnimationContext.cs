namespace DigitalRiseModel.Animation;

/// <summary>
/// Accumulates the pose produced by evaluating an animation tree, then writes the finished pose
/// into a model instance.
/// </summary>
/// <remarks>
/// <para>
/// One context walks the whole tree and collects the result in a single buffer: every node writes
/// the bones it animates. A write inside a layer is filtered by the layer's bone filter and
/// weighted by its <see cref="AnimationBlendLayer.Weight"/>, so nested layers multiply their
/// weights, and writes for the same bone are averaged by weight. Translation and scale interpolate
/// linearly; rotation uses spherical interpolation.
/// </para>
/// <para>
/// The buffer is reused between evaluations. Call <see cref="Reset"/> before evaluating a tree and
/// <see cref="ApplyTo"/> afterwards.
/// </para>
/// </remarks>
internal sealed class AnimationContext
{
	private readonly Dictionary<int, Entry> _entries = [];

	private AnimationBlendLayer? _layer;
	private float _weight = 1f;

	/// <summary>
	/// Gets the number of bones the last evaluation wrote.
	/// </summary>
	internal int PoseCount => _entries.Count;

	/// <summary>
	/// Starts writing for a layer, so its filter and weight apply to the bones it writes. Nested
	/// layers multiply their weights.
	/// </summary>
	/// <param name="layer">The layer being evaluated.</param>
	public void BeginLayer(AnimationBlendLayer layer)
	{
		_layer = layer;
		_weight *= layer.Weight;
	}

	/// <summary>
	/// Stops applying the layer's weight, restoring the enclosing layer's.
	/// </summary>
	/// <param name="layer">The layer that <see cref="BeginLayer"/> was called with.</param>
	public void EndLayer(AnimationBlendLayer layer)
	{
		if (layer.Weight > 0f)
		{
			_weight /= layer.Weight;
		}

		_layer = null;
	}

	/// <summary>
	/// Writes one bone's pose.
	/// </summary>
	/// <param name="boneIndex">The index of the bone in <see cref="DrModel.Bones"/>.</param>
	/// <param name="pose">The bone pose.</param>
	/// <param name="weight">
	/// The pose's weight, multiplied by the enclosing layers' weights. Use 1 for an unweighted write.
	/// A weight of zero or less is ignored.
	/// </param>
	public void Write(int boneIndex, SrtTransform pose, float weight)
	{
		if (_layer is { } layer && layer.HasBoneFilter && !layer.IsInBoneFilter(boneIndex))
		{
			return;
		}

		weight *= _weight;

		if (weight <= 0f)
		{
			return;
		}

		if (_entries.TryGetValue(boneIndex, out Entry entry))
		{
			_entries[boneIndex] = entry.Add(pose, weight);
			return;
		}

		_entries[boneIndex] = new Entry(pose, weight);
	}

	/// <summary>
	/// Writes the finished pose into the model instance. Bones the tree did not animate keep their
	/// current transform.
	/// </summary>
	/// <param name="instance">The instance to write into.</param>
	public void ApplyTo(DrModelInstance instance)
	{
		ArgumentNullException.ThrowIfNull(instance);

		foreach (KeyValuePair<int, Entry> pair in _entries)
		{
			instance.SetLocalTransform(pair.Key, pair.Value.Pose.ToMatrix());
		}
	}

	/// <summary>
	/// Clears the accumulated pose so the context can evaluate a tree again.
	/// </summary>
	public void Reset()
	{
		_entries.Clear();
		_layer = null;
		_weight = 1f;
	}

	/// <summary>
	/// Gets the accumulated pose of one bone, or <see langword="false"/> when the tree does not
	/// animate it.
	/// </summary>
	/// <param name="boneIndex">The bone index.</param>
	/// <param name="pose">The accumulated pose when found.</param>
	internal bool TryGetPose(int boneIndex, out SrtTransform pose)
	{
		if (_entries.TryGetValue(boneIndex, out Entry entry))
		{
			pose = entry.Pose;
			return true;
		}

		pose = default;
		return false;
	}

	/// <summary>
	/// Copies the accumulated pose into a dictionary keyed by bone index. Intended for tests and
	/// inspection.
	/// </summary>
	internal Dictionary<int, SrtTransform> ToDictionary()
	{
		var poses = new Dictionary<int, SrtTransform>(_entries.Count);

		foreach (KeyValuePair<int, Entry> pair in _entries)
		{
			poses[pair.Key] = pair.Value.Pose;
		}

		return poses;
	}

	/// <summary>
	/// One bone's accumulated pose: the weighted average of every pose written for it.
	/// </summary>
	private readonly struct Entry
	{
		public Entry(SrtTransform pose, float weight)
		{
			Pose = pose;
			TotalWeight = weight;
		}

		public SrtTransform Pose { get; }

		public float TotalWeight { get; }

		public Entry Add(SrtTransform pose, float weight)
		{
			float total = TotalWeight + weight;

			return new Entry(
				SrtTransform.Interpolate(
					Pose,
					pose,
					weight / total,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear,
					AnimationInterpolation.Linear),
				total);
		}
	}
}
