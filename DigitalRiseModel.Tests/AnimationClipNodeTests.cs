using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Tests;

public sealed class AnimationClipNodeTests
{
	[Fact]
	public void Constructor_AssignsClip()
	{
		var clip = new AnimationClip { Name = "Run", Duration = 1f };

		var node = new AnimationClipNode(clip);

		Assert.Same(clip, node.Clip);
		Assert.Equal("Run", node.Name);
		Assert.Equal(1f, node.Duration);
	}

	[Fact]
	public void Constructor_NullClip_ThrowsArgumentNullException()
	{
		Assert.Throws<ArgumentNullException>(() => new AnimationClipNode(null!));
	}

	[Fact]
	public void Evaluate_SamplesClipAtTheGivenTime()
	{
		var node = new AnimationClipNode(CreateRampClip());

		SrtTransform pose = Evaluate(node, TimeSpan.FromMilliseconds(500));

		Assert.Equal(1f, pose.Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_NullWriter_ThrowsArgumentNullException()
	{
		var node = new AnimationClipNode(CreateRampClip());

		Assert.Throws<ArgumentNullException>(() => node.Evaluate(TimeSpan.Zero, null!));
	}

	[Fact]
	public void Evaluate_PlayBackwards_ReversesTheClip()
	{
		// A clip node carries its own flags, so a single clip can be reversed without wrapping it
		// in a blend layer. This is what lets the sample sheathe from a standstill.
		var node = new AnimationClipNode(CreateRampClip()) { Flags = AnimationFlags.PlayBackwards };

		Assert.Equal(2f, Evaluate(node, TimeSpan.Zero).Translation.X, 0.0001f);
		Assert.Equal(0f, Evaluate(node, TimeSpan.FromSeconds(1)).Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_Loop_WrapsTheClip()
	{
		var node = new AnimationClipNode(CreateRampClip()) { Flags = AnimationFlags.Loop };

		Assert.Equal(
			Evaluate(node, TimeSpan.FromMilliseconds(250)).Translation.X,
			Evaluate(node, TimeSpan.FromMilliseconds(1250)).Translation.X,
			0.0001f);
	}

	[Fact]
	public void Evaluate_TimeOffset_ShiftsTheClip()
	{
		var node = new AnimationClipNode(CreateRampClip())
		{
			TimeOffset = TimeSpan.FromMilliseconds(500)
		};

		// Before the offset the clip holds its first pose; after it the clip plays.
		Assert.Equal(0f, Evaluate(node, TimeSpan.FromMilliseconds(250)).Translation.X, 0.0001f);
		Assert.Equal(1f, Evaluate(node, TimeSpan.FromMilliseconds(1000)).Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_WithoutFlags_ClampsToClip()
	{
		var node = new AnimationClipNode(CreateRampClip());

		Assert.Equal(2f, Evaluate(node, TimeSpan.FromSeconds(5)).Translation.X, 0.0001f);
		Assert.Equal(0f, Evaluate(node, TimeSpan.FromSeconds(-5)).Translation.X, 0.0001f);
	}

	[Fact]
	public void Evaluate_MatchesSingleLayerBlend()
	{
		// A clip node is a drop-in replacement for a one-layer blend, which is why an action can
		// play a bare clip instead of a blend of one layer.
		var clip = CreateRampClip();
		var node = new AnimationClipNode(clip) { Flags = AnimationFlags.PlayBackwards };

		var blend = new AnimationBlendNode();
		blend.Layers.Add(new AnimationBlendLayer(clip) { Flags = AnimationFlags.PlayBackwards });

		TimeSpan time = TimeSpan.FromMilliseconds(300);
		Assert.Equal(
			Evaluate(blend, time).Translation.X,
			Evaluate(node, time).Translation.X,
			0.0001f);
	}

	private static SrtTransform Evaluate(AnimationTreeNode node, TimeSpan time)
	{
		var writer = new FirstPoseWriter();
		node.Evaluate(time, writer);
		return writer.Pose;
	}

	private static AnimationClip CreateRampClip()
	{
		return new AnimationClip
		{
			Name = "Ramp",
			Duration = 1f,
			Channels =
			[
				new AnimationChannel(
					0,
					[
						new AnimationChannelKeyframe(TimeSpan.Zero, SrtTransform.Identity),
						new AnimationChannelKeyframe(
							TimeSpan.FromSeconds(1),
							new SrtTransform(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One))
					])
			]
		};
	}

	private sealed class FirstPoseWriter : IAnimationPoseWriter
	{
		public SrtTransform Pose { get; private set; }

		public void Write(int boneIndex, SrtTransform pose)
		{
			Pose = pose;
		}
	}
}
