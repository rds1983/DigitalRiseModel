namespace DigitalRiseModel.Animation;

/// <summary>
/// A branch animation node that combines the poses of several layers into one pose.
/// </summary>
/// <remarks>
/// <para>
/// Evaluation walks the layers in order and blends their poses per bone. A layer contributes to
/// a bone when its <see cref="AnimationBlendLayer.Weight"/> is above zero and its bone filter, if
/// any, allows the bone; the poses are averaged by weight, so translation and scale interpolate
/// linearly and rotation uses spherical interpolation. A layer's
/// <see cref="AnimationBlendLayer.TimeOffset"/> and <see cref="AnimationBlendLayer.Flags"/> map the
/// requested time onto the layer's node, which is why a nested node can be time-shifted or played
/// backwards as a unit.
/// </para>
/// <para>
/// Layers are managed through <see cref="AddLayer"/>, <see cref="GetLayer"/>,
/// <see cref="RemoveLayer"/>, <see cref="RemoveAllLayers"/> and <see cref="LayersCount"/> rather than
/// an exposed collection, so the node can link each layer back to itself. A change anywhere below a
/// blend walks the parent links up to the root and marks every blend on the way stale, so
/// <see cref="Duration"/> is rebuilt on its next access.
/// </para>
/// </remarks>
public sealed class AnimationBlendNode : AnimationTreeNode
{
	private readonly List<AnimationBlendLayer> _layers = [];

	private float _duration;
	private bool _isDirty = true;

	/// <summary>
	/// Gets the number of layers in the blend.
	/// </summary>
	public int LayersCount => _layers.Count;

	/// <summary>
	/// Gets the layer at the specified index, in blend order.
	/// </summary>
	/// <param name="layerIndex">The zero-based layer index.</param>
	/// <returns>The layer.</returns>
	/// <exception cref="ArgumentOutOfRangeException">
	/// <paramref name="layerIndex"/> is negative or not less than <see cref="LayersCount"/>.
	/// </exception>
	public AnimationBlendLayer GetLayer(int layerIndex)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(layerIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(layerIndex, _layers.Count);

		return _layers[layerIndex];
	}

	/// <summary>
	/// Appends a layer to the blend. Layers are blended in the order they are added.
	/// </summary>
	/// <param name="layer">The layer to add.</param>
	/// <exception cref="ArgumentNullException"><paramref name="layer"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">
	/// <paramref name="layer"/> already belongs to another blend.
	/// </exception>
	public void AddLayer(AnimationBlendLayer layer)
	{
		ArgumentNullException.ThrowIfNull(layer);

		if (layer.ParentNode is not null)
		{
			throw new InvalidOperationException(
				"The layer already belongs to another blend. Remove it from that blend first.");
		}

		_layers.Add(layer);
		layer.ParentNode = this;
		Invalidate();
	}

	/// <summary>
	/// Removes the layer at the specified index.
	/// </summary>
	/// <param name="layerIndex">The zero-based layer index.</param>
	/// <exception cref="ArgumentOutOfRangeException">
	/// <paramref name="layerIndex"/> is negative or not less than <see cref="LayersCount"/>.
	/// </exception>
	public void RemoveLayer(int layerIndex)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(layerIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(layerIndex, _layers.Count);

		AnimationBlendLayer layer = _layers[layerIndex];
		layer.Detach();
		_layers.RemoveAt(layerIndex);
		Invalidate();
	}

	/// <summary>
	/// Removes every layer, leaving an empty blend of zero duration. Each layer and its node are
	/// detached, so the trees can be layered again elsewhere.
	/// </summary>
	public void RemoveAllLayers()
	{
		foreach (AnimationBlendLayer layer in _layers)
		{
			layer.Detach();
		}

		_layers.Clear();
		Invalidate();
	}

	/// <summary>
	/// Gets the duration in seconds: the latest time any layer reaches, that is the largest
	/// <see cref="AnimationBlendLayer.TimeOffset"/> plus the layer node's duration.
	/// </summary>
	public override float Duration
	{
		get
		{
			RebuildIfDirty();
			return _duration;
		}
	}

	/// <summary>
	/// Marks this blend stale and continues up the tree, so an enclosing blend also refreshes.
	/// </summary>
	protected internal override void Invalidate()
	{
		_isDirty = true;
		base.Invalidate();
	}

	private void RebuildIfDirty()
	{
		if (!_isDirty)
		{
			return;
		}

		float duration = 0f;

		foreach (AnimationBlendLayer layer in _layers)
		{
			duration = MathF.Max(duration, (float)layer.TimeOffset.TotalSeconds + layer.Node.Duration);
		}

		_duration = duration;
		_isDirty = false;
	}

	/// <inheritdoc />
	public override void Evaluate(TimeSpan time, IAnimationPoseWriter writer)
	{
		ArgumentNullException.ThrowIfNull(writer);

		if (_layers.Count == 0)
		{
			return;
		}

		var accumulator = new PoseAccumulator();

		foreach (AnimationBlendLayer layer in _layers)
		{
			if (layer.Weight <= 0f)
			{
				continue;
			}

			var layerWriter = new LayerWriter(accumulator, layer);
			layer.Node.Evaluate(layer.MapTime(time), layerWriter);
		}

		accumulator.Flush(writer);
	}

	/// <summary>
	/// Collects weighted poses per bone and combines them before forwarding them to the real
	/// writer. A bone written by several layers is averaged by weight. Bones are emitted in the
	/// order they were first written, so the output is deterministic.
	/// </summary>
	private sealed class PoseAccumulator
	{
		private readonly Dictionary<int, int> _indices = [];
		private readonly List<Entry> _entries = [];

		public void Add(int boneIndex, SrtTransform pose, float weight)
		{
			if (_indices.TryGetValue(boneIndex, out int index))
			{
				_entries[index] = _entries[index].Add(pose, weight);
				return;
			}

			_indices[boneIndex] = _entries.Count;
			_entries.Add(new Entry(boneIndex, pose, weight));
		}

		public void Flush(IAnimationPoseWriter writer)
		{
			foreach (Entry entry in _entries)
			{
				writer.Write(entry.BoneIndex, entry.Pose);
			}
		}

		private struct Entry
		{
			public Entry(int boneIndex, SrtTransform pose, float weight)
			{
				BoneIndex = boneIndex;
				Pose = pose;
				TotalWeight = weight;
			}

			public int BoneIndex { get; }

			public SrtTransform Pose { get; private set; }

			public float TotalWeight { get; private set; }

			public readonly Entry Add(SrtTransform pose, float weight)
			{
				float total = TotalWeight + weight;

				var result = this;
				result.Pose = total <= 0f
					? pose
					: SrtTransform.Interpolate(
						Pose,
						pose,
						weight / total,
						AnimationInterpolation.Linear,
						AnimationInterpolation.Linear,
						AnimationInterpolation.Linear);
				result.TotalWeight = total;
				return result;
			}
		}
	}

	/// <summary>
	/// Forwards a layer's poses into the accumulator, dropping bones the layer's filter excludes
	/// and tagging each pose with the layer weight.
	/// </summary>
	private sealed class LayerWriter : IAnimationPoseWriter
	{
		private readonly PoseAccumulator _accumulator;
		private readonly AnimationBlendLayer _layer;

		public LayerWriter(PoseAccumulator accumulator, AnimationBlendLayer layer)
		{
			_accumulator = accumulator;
			_layer = layer;
		}

		public void Write(int boneIndex, SrtTransform pose)
		{
			if (_layer.HasBoneFilter && !_layer.IsInBoneFilter(boneIndex))
			{
				return;
			}

			_accumulator.Add(boneIndex, pose, _layer.Weight);
		}
	}
}
