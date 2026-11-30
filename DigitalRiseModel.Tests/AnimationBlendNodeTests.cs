using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Tests;

public sealed class AnimationBlendNodeTests
{
	[Fact]
	public void Constructor_LayersIsEmpty()
	{
		var node = new AnimationBlendNode();

		Assert.Empty(node.Layers);
	}

	[Fact]
	public void Name_EmptyLayers_ReturnsEmptyString()
	{
		var node = new AnimationBlendNode();

		Assert.Equal(string.Empty, node.Name);
	}

	[Fact]
	public void Name_ReturnsFirstLayerNodeName_WhenSingleLayer()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("First")));

		Assert.Equal("First", node.Name);
	}

	[Fact]
	public void Duration_EmptyLayers_ReturnsZero()
	{
		var node = new AnimationBlendNode();

		Assert.Equal(0f, node.Duration);
	}

	[Fact]
	public void Duration_ReturnsLongestLayerNode()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Short", duration: 0.5f)));
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Long", duration: 2f)));

		Assert.Equal(2f, node.Duration);
	}

	[Fact]
	public void Duration_IncludesTimeOffset()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Only", duration: 1f))
		{
			TimeOffset = TimeSpan.FromSeconds(2)
		});

		Assert.Equal(3f, node.Duration);
	}

	[Fact]
	public void Evaluate_OneChannelPerAnimatedBone()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("First", channels: [CreateChannel(1, 2f)])));
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Second", channels: [CreateChannel(2, 3f)])));

		var poses = Evaluate(node, 0.5f);

		Assert.Equal(2, poses.Count);

		// The channel ramps from 0 to its end value over one second, so half-way is half.
		Assert.Equal(1f, poses[1].Translation.X, 0.0001f);
		Assert.Equal(1.5f, poses[2].Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_SameBone_WeightedAverage()
	{
		// Both layers animate bone 1 at the same time; the weights average their poses.
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Left", channels: [CreateChannel(1, 0f)])) { Weight = 0.75f });
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Right", channels: [CreateChannel(1, 10f)])) { Weight = 0.25f });

		var poses = Evaluate(node, 0.5f);

		SrtTransform pose = Assert.Single(poses).Value;
		// Each layer is at X=5 at 0.5 s; the weighted average is 0.75 * 0 + 0.25 * 5.
		Assert.Equal(1.25f, pose.Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_WeightZeroLayersAreIgnored()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Left", channels: [CreateChannel(1, 0f)])));
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Right", channels: [CreateChannel(1, 10f)])) { Weight = 0f });

		var poses = Evaluate(node, 0.5f);

		// Only the non-zero layer contributes, and it ramps to X=5 at 0.5 s.
		Assert.Equal(0f, Assert.Single(poses).Value.Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_BoneFilterExcludesOtherBones()
	{
		var layer = new AnimationBlendLayer(CreateNode(
			"Layer",
			channels: [CreateChannel(1, 1f), CreateChannel(2, 2f)]));
		layer.AddToBoneFilter(2);

		var node = new AnimationBlendNode();
		node.Layers.Add(layer);

		var poses = Evaluate(node, 0f);

		Assert.Equal(2, Assert.Single(poses).Key);
	}

	[Fact]
	public void Evaluate_TimeOffsetPlacesNodeOnTimeline()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Offset", channels: [CreateChannel(1, 4f)]))
		{
			TimeOffset = TimeSpan.FromSeconds(1)
		});

		// Before the offset the layer holds its first pose; after it the clip plays.
		Assert.Equal(0f, Evaluate(node, 0.5f)[1].Translation.X, 0.0001f);
		Assert.Equal(2f, Evaluate(node, 1.5f)[1].Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_PlayBackwardsReversesLayer()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Reverse", channels: [CreateChannel(1, 4f)]))
		{
			Flags = AnimationFlags.PlayBackwards
		});

		// Reversed, the clip starts at its end (X=4) and runs towards its start (X=0).
		Assert.Equal(4f, Evaluate(node, 0f)[1].Translation.X, 0.0001f);
		Assert.Equal(0f, Evaluate(node, 1f)[1].Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_LoopFlagRepeatsLayerPastItsClipEnd()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Loop", duration: 0.5f, channels: [CreateChannel(1, 4f, endSeconds: 0.5f)]))
		{
			Flags = AnimationFlags.Loop
		});
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Length", duration: 2f)));

		Assert.Equal(2f, node.Duration);

		// The 0.5 s layer repeats, so 0.25 s into the second cycle matches 0.25 s into the first.
		Assert.Equal(
			Evaluate(node, 0.25f)[1].Translation.X,
			Evaluate(node, 0.75f)[1].Translation.X,
			0.0001f);
	}

	[Fact]
	public void Evaluate_ReflectsWeightChangeImmediately()
	{
		var layer = new AnimationBlendLayer(CreateNode("Animated", channels: [CreateChannel(1, 4f)]));
		var node = new AnimationBlendNode();
		node.Layers.Add(layer);
		Assert.Contains(1, Evaluate(node, 0f).Keys);

		layer.Weight = 0f;

		Assert.Empty(Evaluate(node, 0f));
	}

	[Fact]
	public void Evaluate_ReflectsBoneFilterChangeImmediately()
	{
		var layer = new AnimationBlendLayer(CreateNode("Layer", channels: [CreateChannel(1, 4f)]));
		var node = new AnimationBlendNode();
		node.Layers.Add(layer);
		Assert.Contains(1, Evaluate(node, 0f).Keys);

		layer.AddToBoneFilter(99);
		Assert.Empty(Evaluate(node, 0f));

		layer.ClearBoneFilter();
		Assert.Contains(1, Evaluate(node, 0f).Keys);
	}

	[Fact]
	public void Evaluate_NestedBlendNode_CombinesChildren()
	{
		// A blend inside a blend: the inner node owns one bone and the outer adds another.
		var inner = new AnimationBlendNode();
		inner.Layers.Add(new AnimationBlendLayer(CreateNode("Inner", channels: [CreateChannel(1, 2f)])));

		var outer = new AnimationBlendNode();
		outer.Layers.Add(new AnimationBlendLayer(inner));
		outer.Layers.Add(new AnimationBlendLayer(CreateNode("Outer", channels: [CreateChannel(2, 3f)])));

		var poses = Evaluate(outer, 0.5f);

		Assert.Equal(1f, poses[1].Translation.X, 0.0001f);
		Assert.Equal(1.5f, poses[2].Translation.X, 0.0001f);
	}

	[Fact]
	public void AnimationClipNode_ReportsClipNameAndDuration()
	{
		var node = new AnimationClipNode(CreateClip("Move", 1.5f));

		Assert.Equal("Move", node.Name);
		Assert.Equal(1.5f, node.Duration);
	}

	[Fact]
	public void Name_JoinsLayerNames()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Run")));
		node.Layers.Add(new AnimationBlendLayer(CreateNode("SlashGreatSword")));

		Assert.Equal("Run + SlashGreatSword", node.Name);
	}

	[Fact]
	public void Name_UsesLayerNameOverride()
	{
		var node = new AnimationBlendNode();
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Run")) { Name = "Legs" });
		node.Layers.Add(new AnimationBlendLayer(CreateNode("Slash")));

		Assert.Equal("Legs + Slash", node.Name);
	}

	private static Dictionary<int, SrtTransform> Evaluate(AnimationTreeNode node, float seconds)
	{
		var writer = new CollectingWriter();
		node.Evaluate(TimeSpan.FromSeconds(seconds), writer);
		return writer.Poses;
	}

	private static AnimationClipNode CreateNode(
		string name,
		float duration = 1f,
		AnimationChannel[]? channels = null)
	{
		return new AnimationClipNode(CreateClip(name, duration, channels));
	}

	private static AnimationClip CreateClip(
		string name,
		float duration = 1f,
		AnimationChannel[]? channels = null)
	{
		return new AnimationClip
		{
			Name = name,
			Duration = duration,
			Channels = channels ?? []
		};
	}

	private static AnimationChannel CreateChannel(int boneIndex, float x, float endSeconds = 1f)
	{
		return new AnimationChannel(
			boneIndex,
			[
				new AnimationChannelKeyframe(
					TimeSpan.Zero,
					new SrtTransform(Vector3.Zero, Quaternion.Identity, Vector3.One)),
				new AnimationChannelKeyframe(
					TimeSpan.FromSeconds(endSeconds),
					new SrtTransform(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.One))
			]);
	}

	private sealed class CollectingWriter : IAnimationPoseWriter
	{
		public Dictionary<int, SrtTransform> Poses { get; } = [];

		public void Write(int boneIndex, SrtTransform pose)
		{
			Poses[boneIndex] = pose;
		}
	}
}
