using DigitalRiseModel.Animation;

namespace DigitalRiseModel.Tests;

public sealed class AnimationBlendLayerTests
{
	[Fact]
	public void Constructor_AssignsNode()
	{
		var node = new AnimationClipNode(CreateClip("Run"));

		var layer = new AnimationBlendLayer(node);

		Assert.Same(node, layer.Node);
	}

	[Fact]
	public void Constructor_WithClip_WrapsItInClipNode()
	{
		AnimationClip clip = CreateClip("Run");

		var layer = new AnimationBlendLayer(clip);

		AnimationClipNode node = Assert.IsType<AnimationClipNode>(layer.Node);
		Assert.Same(clip, node.Clip);
	}

	[Fact]
	public void Constructor_WithClip_BehavesLikeTheNodeOverload()
	{
		AnimationClip clip = CreateClip("Run");

		var fromClip = new AnimationBlendLayer(clip);
		var fromNode = new AnimationBlendLayer(new AnimationClipNode(clip));

		Assert.Equal(fromNode.Node.Duration, fromClip.Node.Duration);
		Assert.Equal(fromNode.MapTime(TimeSpan.FromSeconds(0.25)), fromClip.MapTime(TimeSpan.FromSeconds(0.25)));
	}

	[Fact]
	public void Constructor_NullNode_ThrowsArgumentNullException()
	{
		Assert.Throws<ArgumentNullException>(
			() => new AnimationBlendLayer((AnimationTreeNode)null!));
	}

	[Fact]
	public void Constructor_NullClip_ThrowsArgumentNullException()
	{
		Assert.Throws<ArgumentNullException>(
			() => new AnimationBlendLayer((AnimationClip)null!));
	}

	[Fact]
	public void Constructor_DefaultsWeightTo1()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Equal(1f, layer.Weight);
	}

	[Fact]
	public void Constructor_DefaultsTimeOffsetToZero()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Equal(TimeSpan.Zero, layer.TimeOffset);
	}

	[Fact]
	public void Constructor_HasBoneFilterIsFalse()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.False(layer.HasBoneFilter);
	}

	[Fact]
	public void Constructor_DefaultsFlagsToNone()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Equal(AnimationFlags.None, layer.Flags);
	}

	[Fact]
	public void Weight_Negative_ThrowsArgumentOutOfRangeException()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Throws<ArgumentOutOfRangeException>(() => layer.Weight = -0.1f);
	}

	[Fact]
	public void Weight_ZeroIsAllowed()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		layer.Weight = 0f;

		Assert.Equal(0f, layer.Weight);
	}

	[Fact]
	public void Properties_StoreAssignedValues()
	{
		var layer = new AnimationBlendLayer(CreateNode())
		{
			Weight = 0.25f,
			TimeOffset = TimeSpan.FromMilliseconds(500),
			Flags = AnimationFlags.Loop | AnimationFlags.PlayBackwards
		};
		layer.AddToBoneFilter(1);
		layer.AddToBoneFilter(2);
		layer.AddToBoneFilter(3);

		Assert.Equal(0.25f, layer.Weight);
		Assert.Equal(TimeSpan.FromMilliseconds(500), layer.TimeOffset);
		Assert.True(layer.HasBoneFilter);
		Assert.True(layer.IsInBoneFilter(2));
		Assert.Equal(AnimationFlags.Loop | AnimationFlags.PlayBackwards, layer.Flags);
	}

	[Fact]
	public void AddToBoneFilter_CreatesFilterAndAddsBones()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		layer.AddToBoneFilter(4);
		layer.AddToBoneFilter(7);

		Assert.True(layer.HasBoneFilter);
		Assert.True(layer.IsInBoneFilter(4));
		Assert.True(layer.IsInBoneFilter(7));
		Assert.False(layer.IsInBoneFilter(5));
	}

	[Fact]
	public void Constructor_SetsNodeParentLayer()
	{
		var node = new AnimationClipNode(CreateClip("Run"));

		var layer = new AnimationBlendLayer(node);

		Assert.Same(layer, node.ParentLayer);
	}

	[Fact]
	public void Constructor_NodeAlreadyInLayer_ThrowsInvalidOperationException()
	{
		var node = new AnimationClipNode(CreateClip("Run"));
		_ = new AnimationBlendLayer(node);

		Assert.Throws<InvalidOperationException>(() => new AnimationBlendLayer(node));
	}

	[Fact]
	public void AddToBoneFilter_Duplicate_DoesNotChangeFilter()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		layer.AddToBoneFilter(4);
		layer.AddToBoneFilter(4);

		Assert.True(layer.IsInBoneFilter(4));
		Assert.False(layer.IsInBoneFilter(5));
	}

	[Fact]
	public void ClearBoneFilter_RemovesFilter()
	{
		var layer = new AnimationBlendLayer(CreateNode());
		layer.AddToBoneFilter(4);

		layer.ClearBoneFilter();

		Assert.False(layer.HasBoneFilter);
	}

	[Fact]
	public void IsInBoneFilter_WithoutFilter_ThrowsInvalidOperationException()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Throws<InvalidOperationException>(() => layer.IsInBoneFilter(1));
	}

	[Fact]
	public void MapTime_ClampsToNodeDuration()
	{
		var layer = new AnimationBlendLayer(new AnimationClipNode(CreateClip("Clip", duration: 2f)));

		Assert.Equal(2f, layer.MapTime(TimeSpan.FromSeconds(5f)).TotalSeconds, 0.0001f);
		Assert.Equal(0f, layer.MapTime(TimeSpan.FromSeconds(-5f)).TotalSeconds, 0.0001f);
	}

	[Fact]
	public void MapTime_AppliesTimeOffset()
	{
		var layer = new AnimationBlendLayer(new AnimationClipNode(CreateClip("Clip", duration: 2f)))
		{
			TimeOffset = TimeSpan.FromSeconds(1)
		};

		Assert.Equal(0f, layer.MapTime(TimeSpan.FromSeconds(1f)).TotalSeconds, 0.0001f);
		Assert.Equal(1f, layer.MapTime(TimeSpan.FromSeconds(2f)).TotalSeconds, 0.0001f);
	}

	[Fact]
	public void MapTime_LoopWraps()
	{
		var layer = new AnimationBlendLayer(new AnimationClipNode(CreateClip("Clip", duration: 2f)))
		{
			Flags = AnimationFlags.Loop
		};

		Assert.Equal(0.5f, layer.MapTime(TimeSpan.FromSeconds(2.5f)).TotalSeconds, 0.0001f);
	}

	[Fact]
	public void MapTime_PlayBackwardsReverses()
	{
		var layer = new AnimationBlendLayer(new AnimationClipNode(CreateClip("Clip", duration: 2f)))
		{
			Flags = AnimationFlags.PlayBackwards
		};

		Assert.Equal(2f, layer.MapTime(TimeSpan.FromSeconds(0f)).TotalSeconds, 0.0001f);
		Assert.Equal(0f, layer.MapTime(TimeSpan.FromSeconds(2f)).TotalSeconds, 0.0001f);
	}

	[Fact]
	public void AddToBoneFilter_Set_AddsEveryBone()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		layer.AddToBoneFilter([1, 2, 3]);

		Assert.True(layer.HasBoneFilter);
		Assert.True(layer.IsInBoneFilter(1));
		Assert.True(layer.IsInBoneFilter(3));
		Assert.False(layer.IsInBoneFilter(4));
	}

	[Fact]
	public void AddToBoneFilter_Set_UnionsWithExistingFilter()
	{
		var layer = new AnimationBlendLayer(CreateNode());
		layer.AddToBoneFilter(1);

		layer.AddToBoneFilter([2, 3]);

		Assert.True(layer.IsInBoneFilter(1));
		Assert.True(layer.IsInBoneFilter(3));
	}

	[Fact]
	public void AddToBoneFilter_EmptySet_DoesNotCreateFilter()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		layer.AddToBoneFilter(new HashSet<int>());

		Assert.False(layer.HasBoneFilter);
	}

	[Fact]
	public void AddToBoneFilter_NullSet_ThrowsArgumentNullException()
	{
		var layer = new AnimationBlendLayer(CreateNode());

		Assert.Throws<ArgumentNullException>(() => layer.AddToBoneFilter((HashSet<int>)null!));
	}

	private static AnimationTreeNode CreateNode()
	{
		return new AnimationClipNode(CreateClip());
	}

	private static AnimationClip CreateClip(string name = "Clip", float duration = 1f)
	{
		return new AnimationClip { Name = name, Duration = duration };
	}
}

