using DigitalRiseModel.Animation;

namespace DigitalRiseModel.Tests;

public sealed class AnimationBlendLayerTests
{
	[Fact]
	public void Constructor_AssignsClip()
	{
		var clip = new AnimationClip { Name = "Run", Duration = 1f };

		var layer = new AnimationBlendLayer(clip);

		Assert.Same(clip, layer.Clip);
	}

	[Fact]
	public void Constructor_NullClip_ThrowsArgumentNullException()
	{
		Assert.Throws<ArgumentNullException>(() => new AnimationBlendLayer(null!));
	}

	[Fact]
	public void Constructor_DefaultsWeightTo1()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Equal(1f, layer.Weight);
	}

	[Fact]
	public void Constructor_DefaultsTimeOffsetToZero()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Equal(TimeSpan.Zero, layer.TimeOffset);
	}

	[Fact]
	public void Constructor_HasBoneFilterIsFalse()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.False(layer.HasBoneFilter);
	}

	[Fact]
	public void Constructor_DefaultsFlagsToNone()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Equal(AnimationFlags.None, layer.Flags);
	}

	[Fact]
	public void Weight_Negative_ThrowsArgumentOutOfRangeException()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Throws<ArgumentOutOfRangeException>(() => layer.Weight = -0.1f);
	}

	[Fact]
	public void Weight_ZeroIsAllowed()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		layer.Weight = 0f;

		Assert.Equal(0f, layer.Weight);
	}

	[Fact]
	public void Properties_StoreAssignedValues()
	{
		var layer = new AnimationBlendLayer(CreateClip())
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
		var layer = new AnimationBlendLayer(CreateClip());

		layer.AddToBoneFilter(4);
		layer.AddToBoneFilter(7);

		Assert.True(layer.HasBoneFilter);
		Assert.True(layer.IsInBoneFilter(4));
		Assert.True(layer.IsInBoneFilter(7));
		Assert.False(layer.IsInBoneFilter(5));
	}

	[Fact]
	public void AddToBoneFilter_Duplicate_DoesNothing()
	{
		var layer = new AnimationBlendLayer(CreateClip());
		int raised = 0;
		layer.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == AnimationBlendLayer.BoneFilterPropertyName)
			{
				raised++;
			}
		};

		layer.AddToBoneFilter(4);
		layer.AddToBoneFilter(4);

		Assert.Equal(1, raised);
	}

	[Fact]
	public void AddToBoneFilter_RaisesPropertyChanged()
	{
		var layer = new AnimationBlendLayer(CreateClip());
		string? name = null;
		layer.PropertyChanged += (_, e) => name = e.PropertyName;

		layer.AddToBoneFilter(4);

		Assert.Equal(AnimationBlendLayer.BoneFilterPropertyName, name);
	}

	[Fact]
	public void ClearBoneFilter_RemovesFilter()
	{
		var layer = new AnimationBlendLayer(CreateClip());
		layer.AddToBoneFilter(4);

		layer.ClearBoneFilter();

		Assert.False(layer.HasBoneFilter);
	}

	[Fact]
	public void ClearBoneFilter_RaisesPropertyChanged_WhenFilterExists()
	{
		var layer = new AnimationBlendLayer(CreateClip());
		layer.AddToBoneFilter(4);
		string? name = null;
		layer.PropertyChanged += (_, e) => name = e.PropertyName;

		layer.ClearBoneFilter();

		Assert.Equal(AnimationBlendLayer.BoneFilterPropertyName, name);
	}

	[Fact]
	public void ClearBoneFilter_WithoutFilter_DoesNotRaisePropertyChanged()
	{
		var layer = new AnimationBlendLayer(CreateClip());
		bool raised = false;
		layer.PropertyChanged += (_, _) => raised = true;

		layer.ClearBoneFilter();

		Assert.False(raised);
	}

	[Fact]
	public void IsInBoneFilter_WithoutFilter_ThrowsInvalidOperationException()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Throws<InvalidOperationException>(() => layer.IsInBoneFilter(1));
	}

	private static AnimationClip CreateClip()
	{
		return new AnimationClip { Name = "Clip", Duration = 1f };
	}
}
