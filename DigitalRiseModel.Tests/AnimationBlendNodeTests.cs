using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Tests;

public sealed class AnimationBlendNodeTests
{
	[Fact]
	public void Constructor_LayersIsEmpty()
	{
		var node = new AnimationBlendNode();

		Assert.Equal(0, node.LayersCount);
	}

	[Fact]
	public void GetLayer_OutOfRange_ThrowsArgumentOutOfRangeException()
	{
		var node = new AnimationBlendNode();

		Assert.Throws<ArgumentOutOfRangeException>(() => node.GetLayer(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => node.GetLayer(-1));
	}

	[Fact]
	public void AddLayer_NullLayer_ThrowsArgumentNullException()
	{
		var node = new AnimationBlendNode();

		Assert.Throws<ArgumentNullException>(() => node.AddLayer(null!));
	}

	[Fact]
	public void GetLayer_ReturnsLayersInAddOrder()
	{
		var node = new AnimationBlendNode();
		var first = new AnimationBlendLayer(CreateNode("First"));
		var second = new AnimationBlendLayer(CreateNode("Second"));

		node.AddLayer(first);
		node.AddLayer(second);

		Assert.Equal(2, node.LayersCount);
		Assert.Same(first, node.GetLayer(0));
		Assert.Same(second, node.GetLayer(1));
		Assert.Throws<ArgumentOutOfRangeException>(() => node.GetLayer(2));
	}

	[Fact]
	public void RemoveLayer_RemovesAtTheIndex()
	{
		var node = new AnimationBlendNode();
		var first = new AnimationBlendLayer(CreateNode("First"));
		var second = new AnimationBlendLayer(CreateNode("Second"));
		node.AddLayer(first);
		node.AddLayer(second);

		node.RemoveLayer(0);

		Assert.Equal(1, node.LayersCount);
		Assert.Same(second, node.GetLayer(0));
	}

	[Fact]
	public void RemoveLayer_OutOfRange_ThrowsArgumentOutOfRangeException()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Only")));

		Assert.Throws<ArgumentOutOfRangeException>(() => node.RemoveLayer(1));
		Assert.Throws<ArgumentOutOfRangeException>(() => node.RemoveLayer(-1));
	}

	[Fact]
	public void RemoveLayer_UnsubscribesFromLayerChanges()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Run"));
		node.AddLayer(layer);
		node.RemoveLayer(0);

		// The removed layer must no longer reach the blend, or it would keep the cache dirty.
		layer.TimeOffset = TimeSpan.FromSeconds(5);

		Assert.Equal(0f, node.Duration);
	}

	[Fact]
	public void RemoveAllLayers_EmptiesTheBlend()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("First")));
		node.AddLayer(new AnimationBlendLayer(CreateNode("Second")));
		Assert.Equal(2, node.LayersCount);

		node.RemoveAllLayers();

		Assert.Equal(0, node.LayersCount);
		Assert.Equal(0f, node.Duration);
	}

	[Fact]
	public void RemoveAllLayers_UnsubscribesFromLayers()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Run"));
		node.AddLayer(layer);
		node.RemoveAllLayers();

		// A removed layer must no longer reach the blend.
		layer.TimeOffset = TimeSpan.FromSeconds(5);

		Assert.Equal(0f, node.Duration);
	}

	[Fact]
	public void RemoveAllLayers_WithoutLayers_DoesNothing()
	{
		var node = new AnimationBlendNode();

		node.RemoveAllLayers();

		Assert.Equal(0, node.LayersCount);
		Assert.Equal(0f, node.Duration);
	}

	[Fact]
	public void RemoveAllLayers_AllowsAddingAgain()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("First", duration: 1f)));
		node.RemoveAllLayers();

		node.AddLayer(new AnimationBlendLayer(CreateNode("Second", duration: 2f)));

		Assert.Equal(1, node.LayersCount);
		Assert.Equal(2f, node.Duration);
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
		node.AddLayer(new AnimationBlendLayer(CreateNode("Short", duration: 0.5f)));
		node.AddLayer(new AnimationBlendLayer(CreateNode("Long", duration: 2f)));

		Assert.Equal(2f, node.Duration);
	}

	[Fact]
	public void Duration_IncludesTimeOffset()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Only", duration: 1f))
		{
			TimeOffset = TimeSpan.FromSeconds(2)
		});

		Assert.Equal(3f, node.Duration);
	}

	[Fact]
	public void Evaluate_OneChannelPerAnimatedBone()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("First", channels: [CreateChannel(1, 2f)])));
		node.AddLayer(new AnimationBlendLayer(CreateNode("Second", channels: [CreateChannel(2, 3f)])));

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
		node.AddLayer(new AnimationBlendLayer(CreateNode("Left", channels: [CreateChannel(1, 0f)])) { Weight = 0.75f });
		node.AddLayer(new AnimationBlendLayer(CreateNode("Right", channels: [CreateChannel(1, 10f)])) { Weight = 0.25f });

		var poses = Evaluate(node, 0.5f);

		SrtTransform pose = Assert.Single(poses).Value;
		// Each layer is at X=5 at 0.5 s; the weighted average is 0.75 * 0 + 0.25 * 5.
		Assert.Equal(1.25f, pose.Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_WeightZeroLayersAreIgnored()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Left", channels: [CreateChannel(1, 0f)])));
		node.AddLayer(new AnimationBlendLayer(CreateNode("Right", channels: [CreateChannel(1, 10f)])) { Weight = 0f });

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
		node.AddLayer(layer);

		var poses = Evaluate(node, 0f);

		Assert.Equal(2, Assert.Single(poses).Key);
	}

	[Fact]
	public void Evaluate_TimeOffsetPlacesNodeOnTimeline()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Offset", channels: [CreateChannel(1, 4f)]))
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
		node.AddLayer(new AnimationBlendLayer(CreateNode("Reverse", channels: [CreateChannel(1, 4f)]))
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
		node.AddLayer(new AnimationBlendLayer(CreateNode("Loop", duration: 0.5f, channels: [CreateChannel(1, 4f, endSeconds: 0.5f)]))
		{
			Flags = AnimationFlags.Loop
		});
		node.AddLayer(new AnimationBlendLayer(CreateNode("Length", duration: 2f)));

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
		node.AddLayer(layer);
		Assert.Contains(1, Evaluate(node, 0f).Keys);

		layer.Weight = 0f;

		Assert.Empty(Evaluate(node, 0f));
	}

	[Fact]
	public void Evaluate_ReflectsBoneFilterChangeImmediately()
	{
		var layer = new AnimationBlendLayer(CreateNode("Layer", channels: [CreateChannel(1, 4f)]));
		var node = new AnimationBlendNode();
		node.AddLayer(layer);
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
		inner.AddLayer(new AnimationBlendLayer(CreateNode("Inner", channels: [CreateChannel(1, 2f)])));

		var outer = new AnimationBlendNode();
		outer.AddLayer(new AnimationBlendLayer(inner));
		outer.AddLayer(new AnimationBlendLayer(CreateNode("Outer", channels: [CreateChannel(2, 3f)])));

		var poses = Evaluate(outer, 0.5f);

		Assert.Equal(1f, poses[1].Translation.X, 0.0001f);
		Assert.Equal(1.5f, poses[2].Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_NestedLayerWeights_MultiplyDownwards()
	{
		// The context collects the whole tree in one buffer, so a layer's weight multiplies into
		// the layers below it rather than being normalized per blend level. At 0.5 s the inner
		// clip is at X=2; scaled by the enclosing weight 0.5 it writes weight 0.5, and the outer
		// layer writes X=0 with weight 0.5. Equal weights average to 1.
		var inner = new AnimationBlendNode();
		inner.AddLayer(new AnimationBlendLayer(CreateNode("Inner", channels: [CreateChannel(1, 4f)])));

		var outer = new AnimationBlendNode();
		outer.AddLayer(new AnimationBlendLayer(inner) { Weight = 0.5f });
		outer.AddLayer(new AnimationBlendLayer(CreateNode("Outer", channels: [CreateChannel(1, 0f)])) { Weight = 0.5f });

		Assert.Equal(1f, Evaluate(outer, 0.5f)[1].Translation.X, 0.0001f);
	}

	[Fact]
	public void AnimationClipNode_ReportsDuration()
	{
		var node = new AnimationClipNode(CreateClip("Move", 1.5f));

		Assert.Equal(1.5f, node.Duration);
	}

	[Fact]
	public void AddLayer_SetsLayerParentNode()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Run"));

		node.AddLayer(layer);

		Assert.Same(node, layer.ParentNode);
	}

	[Fact]
	public void AddLayer_LayerAlreadyInBlend_ThrowsInvalidOperationException()
	{
		var layer = new AnimationBlendLayer(CreateNode("Run"));
		new AnimationBlendNode().AddLayer(layer);

		Assert.Throws<InvalidOperationException>(() => new AnimationBlendNode().AddLayer(layer));
	}

	[Fact]
	public void RemoveLayer_ClearsLayerParentNode()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Run"));
		node.AddLayer(layer);

		node.RemoveLayer(0);

		Assert.Null(layer.ParentNode);
	}

	[Fact]
	public void RemoveAllLayers_ClearsLayerParentNodes()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Run"));
		node.AddLayer(layer);

		node.RemoveAllLayers();

		Assert.Null(layer.ParentNode);
	}

	[Fact]
	public void Duration_RecomputedAfterAddingLongerLayer()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Short", duration: 0.5f)));
		Assert.Equal(0.5f, node.Duration);

		node.AddLayer(new AnimationBlendLayer(CreateNode("Long", duration: 3f)));

		Assert.Equal(3f, node.Duration);
	}

	[Fact]
	public void Duration_RecomputedAfterRemovingLayer()
	{
		var node = new AnimationBlendNode();
		node.AddLayer(new AnimationBlendLayer(CreateNode("Short", duration: 0.5f)));
		node.AddLayer(new AnimationBlendLayer(CreateNode("Long", duration: 3f)));
		Assert.Equal(3f, node.Duration);

		node.RemoveLayer(1);

		Assert.Equal(0.5f, node.Duration);
	}

	[Fact]
	public void Duration_RecomputedWhenLayerOffsetChanges()
	{
		var node = new AnimationBlendNode();
		var layer = new AnimationBlendLayer(CreateNode("Layer", duration: 1f));
		node.AddLayer(layer);
		Assert.Equal(1f, node.Duration);

		layer.TimeOffset = TimeSpan.FromSeconds(2);

		Assert.Equal(3f, node.Duration);
	}

	[Fact]
	public void Duration_RecomputedWhenNestedBlendDurationChanges()
	{
		// A blend nested in a layer must propagate its own duration change up through the layer.
		var inner = new AnimationBlendNode();
		var innerLayer = new AnimationBlendLayer(CreateNode("Inner", duration: 1f));
		inner.AddLayer(innerLayer);

		var outer = new AnimationBlendNode();
		outer.AddLayer(new AnimationBlendLayer(inner));
		Assert.Equal(1f, outer.Duration);

		innerLayer.TimeOffset = TimeSpan.FromSeconds(2);

		Assert.Equal(3f, outer.Duration);
	}

	private static Dictionary<int, SrtTransform> Evaluate(AnimationTreeNode node, float seconds)
	{
		var context = new AnimationContext();
		node.Evaluate(TimeSpan.FromSeconds(seconds), context);
		return context.ToDictionary();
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
}
