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
	public void Constructor_DefaultsBoneFilterToNull()
	{
		var layer = new AnimationBlendLayer(CreateClip());

		Assert.Null(layer.BoneFilter);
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
			BoneFilter = [1, 2, 3],
			Flags = AnimationFlags.Loop | AnimationFlags.PlayBackwards
		};

		Assert.Equal(0.25f, layer.Weight);
		Assert.Equal(TimeSpan.FromMilliseconds(500), layer.TimeOffset);
		Assert.NotNull(layer.BoneFilter);
		Assert.Equal(3, layer.BoneFilter!.Count);
		Assert.Contains(2, layer.BoneFilter);
		Assert.Equal(AnimationFlags.Loop | AnimationFlags.PlayBackwards, layer.Flags);
	}

	private static AnimationClip CreateClip()
	{
		return new AnimationClip { Name = "Clip", Duration = 1f };
	}
}
