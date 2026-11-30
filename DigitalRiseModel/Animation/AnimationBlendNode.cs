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
/// Nodes are evaluated on demand and hold no cached pose, so changing a layer's weight or filter
/// takes effect on the next evaluation without invalidating anything.
/// </para>
/// </remarks>
public sealed class AnimationBlendNode : AnimationTreeNode
{
	/// <summary>
	/// Gets the layers combined into the pose, in the order they are blended.
	/// </summary>
	public List<AnimationBlendLayer> Layers { get; } = [];

	/// <summary>
	/// Gets the names of the layers, joined with <c>" + "</c> so a blend reads as what it
	/// combines (for example <c>"Run + SlashGreatSword"</c>). Empty when there are no layers.
	/// </summary>
	public override string Name
	{
		get
		{
			if (Layers.Count == 0)
			{
				return string.Empty;
			}

			var builder = new System.Text.StringBuilder(Layers[0].Name);

			for (int i = 1; i < Layers.Count; i++)
			{
				builder.Append(" + ").Append(Layers[i].Name);
			}

			return builder.ToString();
		}
	}

	/// <summary>
	/// Gets the duration in seconds: the latest time any layer reaches, that is the largest
	/// <see cref="AnimationBlendLayer.TimeOffset"/> plus the layer node's duration.
	/// </summary>
	public override float Duration
	{
		get
		{
			float duration = 0f;

			foreach (AnimationBlendLayer layer in Layers)
			{
				duration = MathF.Max(duration, (float)layer.TimeOffset.TotalSeconds + layer.Node.Duration);
			}

			return duration;
		}
	}

	/// <inheritdoc />
	public override void Evaluate(TimeSpan time, IAnimationPoseWriter writer)
	{
		ArgumentNullException.ThrowIfNull(writer);

		if (Layers.Count == 0)
		{
			return;
		}

		var accumulator = new PoseAccumulator();

		foreach (AnimationBlendLayer layer in Layers)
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
