using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Tests;

public sealed class BlendedAnimationClipTests
{
	[Fact]
	public void Constructor_LayersIsEmpty()
	{
		var blended = new BlendedAnimationClip();

		Assert.Empty(blended.Layers);
	}

	[Fact]
	public void Layers_AddPreservesOrder()
	{
		var blended = new BlendedAnimationClip();
		var first = new AnimationBlendLayer(CreateClip("First"));
		var second = new AnimationBlendLayer(CreateClip("Second"));

		blended.Layers.Add(first);
		blended.Layers.Add(second);

		Assert.Equal(2, blended.Layers.Count);
		Assert.Same(first, blended.Layers[0]);
		Assert.Same(second, blended.Layers[1]);
	}

	[Fact]
	public void Tag_DefaultsToNullAndIsSettable()
	{
		var blended = new BlendedAnimationClip();

		Assert.Null(blended.Tag);

		blended.Tag = "Locomotion";

		Assert.Equal("Locomotion", blended.Tag);
	}

	[Fact]
	public void Name_EmptyLayers_ReturnsEmptyString()
	{
		var blended = new BlendedAnimationClip();

		Assert.Equal(string.Empty, blended.Name);
	}

	[Fact]
	public void Name_ReturnsFirstLayerClipName()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("First")));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Second")));

		Assert.Equal("First", blended.Name);
	}

	[Fact]
	public void Duration_EmptyLayers_ReturnsZero()
	{
		var blended = new BlendedAnimationClip();

		Assert.Equal(0f, blended.Duration);
	}

	[Fact]
	public void Duration_ReturnsLongestLayerClip()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Short", duration: 0.5f)));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Long", duration: 2f)));

		Assert.Equal(2f, blended.Duration);
	}

	[Fact]
	public void Duration_IncludesTimeOffset()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Only", duration: 1f))
		{
			TimeOffset = TimeSpan.FromSeconds(2)
		});

		Assert.Equal(3f, blended.Duration);
	}

	[Fact]
	public void Duration_RecomputedAfterAddingLayer()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Short", duration: 0.5f)));
		Assert.Equal(0.5f, blended.Duration);

		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Long", duration: 3f)));

		Assert.Equal(3f, blended.Duration);
	}

	[Fact]
	public void Duration_RecomputedAfterRemovingLayer()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Short", duration: 0.5f)));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Long", duration: 3f)));
		Assert.Equal(3f, blended.Duration);

		blended.Layers.RemoveAt(1);

		Assert.Equal(0.5f, blended.Duration);
	}

	[Fact]
	public void Channels_EmptyLayers_ReturnsEmpty()
	{
		var blended = new BlendedAnimationClip();

		Assert.Empty(blended.Channels);
	}

	[Fact]
	public void Channels_OneChannelPerAnimatedBone()
	{
		AnimationChannel boneOne = CreateChannel(boneIndex: 1, x: 2f);
		AnimationChannel boneTwo = CreateChannel(boneIndex: 2, x: 3f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("First", channels: [boneOne])));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Second", channels: [boneTwo])));

		Assert.Equal(2, blended.Channels.Count);
		Assert.Equal(1, blended.Channels[0].BoneIndex);
		Assert.Equal(2, blended.Channels[1].BoneIndex);
	}

	[Fact]
	public void Channels_SameBone_AreBakedTogether()
	{
		// Two layers animate the same bone at the same times; the weights average their poses.
		AnimationChannel left = CreateChannel(boneIndex: 1, x: 0f);
		AnimationChannel right = CreateChannel(boneIndex: 1, x: 10f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Left", channels: [left])) { Weight = 0.75f });
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Right", channels: [right])) { Weight = 0.25f });

		AnimationChannel baked = Assert.Single(blended.Channels);
		SrtTransform pose = baked.Sample(TimeSpan.FromSeconds(0.5));

		// Each layer is at X=5 at 0.5 s; the weighted average is 0.75 * 0 + 0.25 * 5.
		Assert.Equal(1.25f, pose.Translation.X, 0.0001f);
	}

	[Fact]
	public void Channels_WeightZeroLayersAreIgnored()
	{
		AnimationChannel left = CreateChannel(boneIndex: 1, x: 0f);
		AnimationChannel right = CreateChannel(boneIndex: 1, x: 10f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Left", channels: [left])));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Right", channels: [right])) { Weight = 0f });

		AnimationChannel baked = Assert.Single(blended.Channels);
		SrtTransform pose = baked.Sample(TimeSpan.FromSeconds(0.5));

		Assert.Equal(0f, pose.Translation.X, 0.0001f);
	}

	[Fact]
	public void Channels_BoneFilterExcludesOtherBones()
	{
		AnimationChannel boneOne = CreateChannel(boneIndex: 1, x: 1f);
		AnimationChannel boneTwo = CreateChannel(boneIndex: 2, x: 2f);

		var layer = new AnimationBlendLayer(CreateClip("Layer", channels: [boneOne, boneTwo]));
		layer.AddToBoneFilter(2);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(layer);

		AnimationChannel baked = Assert.Single(blended.Channels);

		Assert.Equal(2, baked.BoneIndex);
	}

	[Fact]
	public void Channels_TimeOffsetPlacesLayerOnTimeline()
	{
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f, endSeconds: 1f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Offset", channels: [channel]))
		{
			TimeOffset = TimeSpan.FromSeconds(1)
		});

		Assert.Equal(2f, blended.Duration);

		AnimationChannel baked = Assert.Single(blended.Channels);

		// Before the offset the layer holds its first pose; after it the clip plays.
		Assert.Equal(0f, baked.Sample(TimeSpan.FromSeconds(0.5)).Translation.X, 0.0001f);
		Assert.Equal(2f, baked.Sample(TimeSpan.FromSeconds(1.5)).Translation.X, 0.0001f);
	}

	[Fact]
	public void Channels_LoopFlagRepeatsLayerPastItsClipEnd()
	{
		// A 0.5 s looping layer under a 2 s blend must keep cycling after its own clip ends.
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f, endSeconds: 0.5f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Loop", duration: 0.5f, channels: [channel]))
		{
			Flags = AnimationFlags.Loop
		});
		blended.Layers.Add(new AnimationBlendLayer(
			CreateClip("Length", duration: 2f)));

		Assert.Equal(2f, blended.Duration);

		AnimationChannel baked = Assert.Single(blended.Channels);

		// The layer repeats every 0.5 s, so 0.25 s into the second cycle matches 0.25 s into the first.
		Assert.Equal(
			baked.Sample(TimeSpan.FromSeconds(0.25)).Translation.X,
			baked.Sample(TimeSpan.FromSeconds(0.75)).Translation.X,
			0.0001f);

		// The last keyframe is at the blend end, past the layer's own clip end.
		Assert.Equal(2f, (float)baked.Keyframes[^1].Time.TotalSeconds, 0.0001f);
	}

	[Fact]
	public void Duration_RecomputedWhenLayerTimeOffsetChanges()
	{
		var layer = new AnimationBlendLayer(CreateClip("Layer", duration: 1f));
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(layer);
		Assert.Equal(1f, blended.Duration);

		layer.TimeOffset = TimeSpan.FromSeconds(2);

		Assert.Equal(3f, blended.Duration);
	}

	[Fact]
	public void Channels_RecomputedWhenLayerWeightChanges()
	{
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f);
		var animated = new AnimationBlendLayer(CreateClip("Animated", channels: [channel]));
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(animated);
		Assert.Single(blended.Channels);

		animated.Weight = 0f;

		Assert.Empty(blended.Channels);
	}

	[Fact]
	public void Channels_RecomputedWhenLayerBoneFilterChanges()
	{
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f);
		var layer = new AnimationBlendLayer(CreateClip("Layer", channels: [channel]));
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(layer);
		Assert.Single(blended.Channels);

		layer.AddToBoneFilter(99);

		Assert.Empty(blended.Channels);
	}

	[Fact]
	public void Channels_RestoredAfterLayerBoneFilterCleared()
	{
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f);
		var layer = new AnimationBlendLayer(CreateClip("Layer", channels: [channel]));
		layer.AddToBoneFilter(99);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(layer);
		Assert.Empty(blended.Channels);

		layer.ClearBoneFilter();

		Assert.Single(blended.Channels);
	}

	[Fact]
	public void Channels_ReducedAfterClear()
	{
		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("First", channels: [CreateChannel(1, 1f)])));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Second", channels: [CreateChannel(2, 1f)])));
		Assert.Equal(2, blended.Channels.Count);

		blended.Layers.Clear();

		Assert.Empty(blended.Channels);
		Assert.Equal(0f, blended.Duration);
	}

	[Fact]
	public void Channels_PlayBackwardsFlagReversesLayer()
	{
		AnimationChannel channel = CreateChannel(boneIndex: 1, x: 4f, endSeconds: 1f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Reverse", channels: [channel]))
		{
			Flags = AnimationFlags.PlayBackwards
		});

		AnimationChannel baked = Assert.Single(blended.Channels);

		// Reversed, the clip starts at its end (X=4) and runs towards its start (X=0).
		Assert.Equal(4f, baked.Sample(TimeSpan.Zero).Translation.X, 0.0001f);
		Assert.Equal(0f, baked.Sample(TimeSpan.FromSeconds(1)).Translation.X, 0.0001f);
	}

	[Fact]
	public void Channels_RecomputedAfterAddingLayer()
	{
		AnimationChannel firstChannel = CreateChannel(boneIndex: 1, x: 1f);
		AnimationChannel secondChannel = CreateChannel(boneIndex: 2, x: 2f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("First", channels: [firstChannel])));
		Assert.Single(blended.Channels);

		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Second", channels: [secondChannel])));

		Assert.Equal(2, blended.Channels.Count);
		Assert.Equal(2, blended.Channels[1].BoneIndex);
	}

	[Fact]
	public void Channels_RecomputedAfterRemovingLayer()
	{
		AnimationChannel firstChannel = CreateChannel(boneIndex: 1, x: 1f);
		AnimationChannel secondChannel = CreateChannel(boneIndex: 2, x: 2f);

		var blended = new BlendedAnimationClip();
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("First", channels: [firstChannel])));
		blended.Layers.Add(new AnimationBlendLayer(CreateClip("Second", channels: [secondChannel])));
		Assert.Equal(2, blended.Channels.Count);

		blended.Layers.RemoveAt(0);

		Assert.Single(blended.Channels);
		Assert.Equal(2, blended.Channels[0].BoneIndex);
	}

	[Fact]
	public void IsIAnimationClip()
	{
		IAnimationClip blended = new BlendedAnimationClip();

		Assert.IsType<BlendedAnimationClip>(blended);
	}

	[Fact]
	public void AnimationClip_IsIAnimationClip()
	{
		IAnimationClip clip = CreateClip("Move");

		Assert.Same(clip, (AnimationClip)clip);
		Assert.Equal("Move", clip.Name);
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

	private static AnimationChannel CreateChannel(
		int boneIndex,
		float x,
		float endSeconds = 1f)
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
