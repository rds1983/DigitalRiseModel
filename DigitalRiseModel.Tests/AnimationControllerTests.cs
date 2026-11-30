using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;

namespace DigitalRiseModel.Tests;

public sealed class AnimationControllerTests
{
	[Fact]
	public void Constructor_NullInstance_ThrowsArgumentNullException()
	{
		Assert.Throws<ArgumentNullException>(() => new AnimationController(null!));
	}

	[Fact]
	public void Play_UnknownClip_ReturnsFalseAndKeepsCurrentState()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.False(controller.Play("Missing"));
		Assert.Null(controller.CurrentTree);
		Assert.False(controller.IsPlaying);
	}

	[Fact]
	public void Play_UnknownClip_DoesNotStopCurrentClip()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.False(controller.Play("Missing"));
		Assert.Equal("Move", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
	}

	[Fact]
	public void Play_NullClipName_ThrowsArgumentNullException()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Throws<ArgumentNullException>(() => controller.Play((string)null!));
	}

	[Fact]
	public void Play_KnownClip_AppliesFirstFrameAndResetsBindPose()
	{
		DrModelInstance instance = CreateInstance();
		instance.SetLocalTransform(0, Matrix.CreateTranslation(5, 0, 0));
		var controller = new AnimationController(instance);

		Assert.True(controller.Play("Move"));

		Assert.Equal("Move", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.True(controller.IsPlaying);
		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(0));
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Update_LinearInterpolation_SamplesBetweenKeyframes()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_StepInterpolation_HoldsPreviousValue()
	{
		DrModelInstance instance = CreateInstance(AnimationInterpolation.Step);
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(500));
		Assert.Equal(new Vector3(0, 0, 0), instance.GetLocalTransform(1).Translation);

		controller.Update(TimeSpan.FromMilliseconds(500));
		Assert.False(controller.IsPlaying);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_Loop_WrapsTimeAndPose()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.Loop);

		controller.Update(TimeSpan.FromMilliseconds(1250));

		Assert.Equal(TimeSpan.FromMilliseconds(250), controller.Time);
		Assert.True(controller.IsPlaying);
		Assert.Equal(new Vector3(0.5f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_NoLoopFlag_StopsAtClipEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Update(TimeSpan.FromSeconds(2));

		Assert.False(controller.IsPlaying);
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Stop_ResetsToBindPose()
	{
		DrModelInstance instance = CreateInstance();
		instance.Model.Bones[1].Transform = Matrix.CreateTranslation(3, 0, 0);
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Stop();

		Assert.False(controller.IsPlaying);
		Assert.Null(controller.CurrentTree);
		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.Equal(Matrix.CreateTranslation(3, 0, 0), instance.GetLocalTransform(1));
	}

	[Fact]
	public void Duration_NoClip_ReturnsZero()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Equal(TimeSpan.Zero, controller.Duration);
	}

	[Fact]
	public void Duration_AfterPlay_ReturnsClipDuration()
	{
		var controller = new AnimationController(CreateInstance());

		controller.Play("Move");

		Assert.Equal(TimeSpan.FromSeconds(1), controller.Duration);
	}

	[Fact]
	public void Pause_StopsTimeAdvance()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Pause();
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.False(controller.IsPlaying);
		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
	}

	[Fact]
	public void Resume_ContinuesFromCurrentTime()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(250));
		controller.Pause();

		controller.Resume();
		controller.Update(TimeSpan.FromMilliseconds(250));

		Assert.True(controller.IsPlaying);
		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Resume_AfterClipFinished_RestartsFromBeginning()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromSeconds(2));
		Assert.False(controller.IsPlaying);

		controller.Resume();

		Assert.True(controller.IsPlaying);
		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Seek_AppliesPoseAtRequestedTime()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Seek(TimeSpan.FromMilliseconds(500));

		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Seek_ClampsToClipRange()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Seek(TimeSpan.FromSeconds(5));
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);

		controller.Seek(TimeSpan.FromSeconds(-1));
		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Seek_WithoutClip_DoesNothing()
	{
		var controller = new AnimationController(CreateInstance());

		controller.Seek(TimeSpan.FromSeconds(1));

		Assert.Equal(TimeSpan.Zero, controller.Time);
	}

	[Fact]
	public void Speed_DefaultsToOne()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Equal(1f, controller.Speed);
	}

	[Fact]
	public void Speed_Negative_ThrowsArgumentOutOfRangeException()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Throws<ArgumentOutOfRangeException>(() => controller.Speed = -1f);
	}

	[Fact]
	public void Update_WithSpeedMultiplier_AdvancesFaster()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			Speed = 2f
		};
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(250));

		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Play_Backwards_StartsAtClipEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		controller.Play("Move", AnimationFlags.PlayBackwards);

		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_Backwards_DecrementsTime()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.PlayBackwards);

		controller.Update(TimeSpan.FromMilliseconds(250));

		Assert.Equal(TimeSpan.FromMilliseconds(750), controller.Time);
		Assert.Equal(new Vector3(1.5f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_BackwardsLoop_WrapsToEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.PlayBackwards | AnimationFlags.Loop);

		controller.Update(TimeSpan.FromMilliseconds(1250));

		Assert.Equal(TimeSpan.FromMilliseconds(750), controller.Time);
		Assert.True(controller.IsPlaying);
	}

	[Fact]
	public void Update_BackwardsNoLoop_StopsAtZero()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.PlayBackwards);

		controller.Update(TimeSpan.FromSeconds(2));

		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.False(controller.IsPlaying);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Resume_BackwardsAtStart_RestartsFromEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.PlayBackwards);
		controller.Update(TimeSpan.FromSeconds(2));
		Assert.False(controller.IsPlaying);

		controller.Resume();

		Assert.True(controller.IsPlaying);
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
	}

	[Fact]
	public void Update_NegativeDeltaTime_ThrowsArgumentOutOfRangeException()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Throws<ArgumentOutOfRangeException>(
			() => controller.Update(TimeSpan.FromMilliseconds(-1)));
	}

	[Fact]
	public void Crossfade_UnknownClip_ReturnsFalseAndKeepsCurrentState()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		Assert.False(controller.Crossfade("Missing", TimeSpan.FromMilliseconds(200)));
		Assert.Equal("Move", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.False(controller.IsCrossfading);
	}

	[Fact]
	public void Crossfade_NullClipName_ThrowsArgumentNullException()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Throws<ArgumentNullException>(
			() => controller.Crossfade((string)null!, TimeSpan.Zero));
	}

	[Fact]
	public void Crossfade_NoCurrentClip_PlaysImmediately()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		controller.Crossfade("Move", TimeSpan.FromMilliseconds(200));

		Assert.Equal("Move", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.False(controller.IsCrossfading);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Crossfade_ZeroDuration_PlaysImmediately()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade("Other", TimeSpan.Zero);

		Assert.Equal("Other", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.False(controller.IsCrossfading);
		Assert.Equal(TimeSpan.Zero, controller.Time);
	}

	[Fact]
	public void Play_Flags_AppliesFlagsToPlayback()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		controller.Play("Move", AnimationFlags.Loop | AnimationFlags.PlayBackwards);

		Assert.Equal(AnimationFlags.Loop | AnimationFlags.PlayBackwards, controller.Flags);
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Play_WithoutFlags_DefaultsToNone()
	{
		var controller = new AnimationController(CreateInstance());

		controller.Play("Move");

		Assert.Equal(AnimationFlags.None, controller.Flags);
	}

	[Fact]
	public void Crossfade_Flags_AppliesFlagsToIncomingClip()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");

		controller.Crossfade("Other", TimeSpan.FromMilliseconds(200), AnimationFlags.PlayBackwards);

		Assert.Equal(AnimationFlags.PlayBackwards, controller.Flags);
		Assert.Equal(controller.Duration, controller.Time);
	}

	[Fact]
	public void Crossfade_SameClipWithDifferentFlags_IsNoOp()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		controller.Crossfade("Move", TimeSpan.FromMilliseconds(200), AnimationFlags.Loop);

		Assert.Equal(AnimationFlags.None, controller.Flags);
	}

	[Fact]
	public void Crossfade_NoCurrentClip_AppliesFlags()
	{
		var controller = new AnimationController(CreateInstance());

		controller.Crossfade("Move", TimeSpan.FromMilliseconds(200), AnimationFlags.PlayBackwards);

		Assert.Equal(AnimationFlags.PlayBackwards, controller.Flags);
		Assert.Equal(controller.Duration, controller.Time);
	}

	[Fact]
	public void Crossfade_FlagsTakeEffectAfterBlend()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(1000));

		controller.Crossfade("Other", TimeSpan.FromMilliseconds(200), AnimationFlags.Loop);

		// Past the clip end: with the Loop flag the incoming clip wraps instead of stopping.
		controller.Update(TimeSpan.FromMilliseconds(1300));

		Assert.Equal(TimeSpan.FromMilliseconds(300), controller.Time);
		Assert.True(controller.IsPlaying);
		Assert.False(controller.IsCrossfading);
	}

	[Fact]
	public void Crossfade_ZeroDuration_AppliesFlags()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		controller.Crossfade("Other", TimeSpan.Zero, AnimationFlags.PlayBackwards);

		Assert.Equal(AnimationFlags.PlayBackwards, controller.Flags);
		Assert.Equal(controller.Duration, controller.Time);
	}

	[Fact]
	public void Crossfade_UnknownClipWithFlags_ReturnsFalseAndKeepsFlags()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		bool result = controller.Crossfade(
			"Missing",
			TimeSpan.FromMilliseconds(200),
			AnimationFlags.Loop);

		Assert.False(result);
		Assert.Equal(AnimationFlags.None, controller.Flags);
	}

	[Fact]
	public void Crossfade_SameClip_DoesNotRestart()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade("Move", TimeSpan.FromMilliseconds(200));

		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
		Assert.False(controller.IsCrossfading);
	}

	[Fact]
	public void Crossfade_OutgoingClipAdvancesBackwards_WhenItHasPlayBackwardsFlag()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.PlayBackwards);
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);

		// "ChildOnly" animates bone 0 only, so bone 1 follows the outgoing clip. The outgoing
		// clip keeps reversing even though the incoming clip plays forwards:
		// 1000 ms - 200 ms = 800 ms, so X is 1.6 rather than 0.4.
		controller.Crossfade("ChildOnly", TimeSpan.FromMilliseconds(1000));

		controller.Update(TimeSpan.FromMilliseconds(200));

		Assert.Equal(1.6f, instance.GetLocalTransform(1).Translation.X, 0.0001f);
	}

	[Fact]
	public void Crossfade_OutgoingClipAdvancesForwards_WhenIncomingPlaysBackwards()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.Loop);
		controller.Update(TimeSpan.FromMilliseconds(700));

		// The incoming clip's PlayBackwards flag must not reverse the outgoing clip:
		// 700 ms + 200 ms = 900 ms, so X is 1.8 rather than 1.0.
		controller.Crossfade(
			"ChildOnly",
			TimeSpan.FromMilliseconds(1000),
			AnimationFlags.PlayBackwards);

		controller.Update(TimeSpan.FromMilliseconds(200));

		Assert.Equal(1.8f, instance.GetLocalTransform(1).Translation.X, 0.0001f);
	}

	[Fact]
	public void Crossfade_OutgoingClipWithoutLoop_HoldsEndFrame()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(700));

		// The outgoing clip has no Loop flag, so it holds its end frame instead of wrapping.
		controller.Crossfade("ChildOnly", TimeSpan.FromMilliseconds(2000));

		controller.Update(TimeSpan.FromMilliseconds(600));

		Assert.Equal(2f, instance.GetLocalTransform(1).Translation.X, 0.0001f);
	}

	[Fact]
	public void Crossfade_OutgoingClipWithLoop_WrapsPastItsEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.Loop);
		controller.Update(TimeSpan.FromMilliseconds(900));

		// 900 ms + 200 ms wraps to 100 ms, so X is 0.2.
		controller.Crossfade("ChildOnly", TimeSpan.FromMilliseconds(2000));

		controller.Update(TimeSpan.FromMilliseconds(200));

		Assert.Equal(0.2f, instance.GetLocalTransform(1).Translation.X, 0.0001f);
	}

	[Fact]
	public void Crossfade_IncomingAndOutgoingFlagsAreIndependent()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move", AnimationFlags.Loop);
		controller.Update(TimeSpan.FromMilliseconds(700));

		controller.Crossfade("Other", TimeSpan.FromMilliseconds(1000), AnimationFlags.PlayBackwards);

		// The incoming clip starts from its end because of its own PlayBackwards flag.
		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(AnimationFlags.PlayBackwards, controller.Flags);

		// Half-way through, the blend sits between the incoming pose (X=4) and the outgoing
		// clip's pose at 700 ms + 500 ms, which wraps to 200 ms (X=0.4).
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.InRange(instance.GetLocalTransform(1).Translation.X, 0.5f, 3.9f);
		Assert.True(controller.IsCrossfading);
	}

	[Fact]
	public void Crossfade_BlendsBetweenClips()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);

		// "Other" starts at X=4, so half-way through a blend the pose is between 1 and 4.
		controller.Crossfade("Other", TimeSpan.FromMilliseconds(1000));
		Assert.True(controller.IsCrossfading);

		controller.Update(TimeSpan.FromMilliseconds(500));

		Vector3 blended = instance.GetLocalTransform(1).Translation;
		Assert.InRange(blended.X, 1.5f, 3.9f);
	}

	[Fact]
	public void Crossfade_CompletesAfterDuration()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade("Other", TimeSpan.FromMilliseconds(400));
		controller.Update(TimeSpan.FromMilliseconds(400));

		Assert.False(controller.IsCrossfading);
		Assert.Equal("Other", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);

		// Once complete the incoming clip owns the pose outright.
		Assert.Equal(4f, instance.GetLocalTransform(1).Translation.X);
	}

	[Fact]
	public void Crossfade_BoneOnlyOutgoingClipAnimates_KeepsOutgoingPose()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(700));

		// "ChildOnly" animates bone 0 only, so bone 1 keeps the outgoing clip's pose. The
		// outgoing clip keeps advancing during the blend: 700 ms + 200 ms = 900 ms.
		controller.Crossfade("ChildOnly", TimeSpan.FromMilliseconds(1000));
		controller.Update(TimeSpan.FromMilliseconds(200));

		Assert.Equal(new Vector3(1.8f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Play_AfterCrossfade_CancelsTheBlend()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Crossfade("Other", TimeSpan.FromMilliseconds(1000));
		Assert.True(controller.IsCrossfading);

		controller.Play("Move");

		Assert.False(controller.IsCrossfading);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Stop_AfterCrossfade_CancelsTheBlend()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");
		controller.Crossfade("Other", TimeSpan.FromMilliseconds(1000));

		controller.Stop();

		Assert.False(controller.IsCrossfading);
		Assert.Null(controller.CurrentTree);
	}

	[Fact]
	public void Play_BlendNode_AppliesEveryLayer()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		var blended = new AnimationBlendNode();
		blended.AddLayer(new AnimationBlendLayer(new AnimationClipNode(instance.Model.Animations["ChildOnly"])));
		blended.AddLayer(new AnimationBlendLayer(new AnimationClipNode(instance.Model.Animations["Move"])));

		controller.Play(blended);

		Assert.Same(blended, controller.CurrentTree);
		Assert.Equal(1f, controller.CurrentTree!.Duration);

		// Both clips animate different bones, so playing the blend applies both poses.
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(0));
		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Play_BlendNode_WritesBoneFilteredLayerWithHigherPriorityOnlyForItsBones()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		// "Move" owns bone 1, "Other" also owns bone 1; filtering "Other" to bone 0 keeps bone 1
		// from Move.
		var blended = new AnimationBlendNode();
		blended.AddLayer(new AnimationBlendLayer(new AnimationClipNode(instance.Model.Animations["Move"])));
		var other = new AnimationBlendLayer(new AnimationClipNode(instance.Model.Animations["Other"]));
		other.AddToBoneFilter(0);
		blended.AddLayer(other);

		controller.Play(blended);
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Crossfade_IsTwoLayerBlendNode_TheFirstHalfOfTheDurationMidBlend()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		// Move was at 500 ms and keeps advancing to 1000 ms (X=2); Other stays at X=4. Half-way
		// through a 1 s blend the two weighted poses average to X=3.
		controller.Crossfade("Other", TimeSpan.FromSeconds(1));
		Assert.True(controller.IsCrossfading);

		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.True(controller.IsCrossfading);
		float mid = instance.GetLocalTransform(1).Translation.X;
		Assert.InRange(mid, 2.5f, 3.5f);
	}

	[Fact]
	public void Crossfade_EndsByDroppingTheBlend_AndSwitchesToTheIncomingTree()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade("Other", TimeSpan.FromMilliseconds(400));
		Assert.True(controller.IsCrossfading);
		Assert.IsType<AnimationBlendNode>(controller.CurrentTree);

		controller.Update(TimeSpan.FromMilliseconds(400));

		Assert.False(controller.IsCrossfading);

		// Once the blend ends the current tree is the incoming clip, which owns the pose outright.
		Assert.Equal("Other", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.Equal(4f, instance.GetLocalTransform(1).Translation.X);
	}

	[Fact]
	public void Crossfade_PreservesIncomingTiming_AfterBlendEnds()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		// The incoming clip starts at zero and advances with the blend: 400 ms of blend leaves it
		// at 400 ms, not at zero.
		controller.Crossfade("Other", TimeSpan.FromMilliseconds(400));
		controller.Update(TimeSpan.FromMilliseconds(400));

		Assert.False(controller.IsCrossfading);
		Assert.Equal(TimeSpan.FromMilliseconds(400), controller.Time);
	}

	[Fact]
	public void Crossfade_OutgoingLayerKeepsAdvancingAtItsOwnPlayhead()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(700));

		// "ChildOnly" animates bone 0 only, so bone 1 follows the outgoing clip. The outgoing
		// layer keeps its own playhead: 700 ms + 200 ms = 900 ms, so X is 1.8 rather than the
		// incoming clip's pose. The incoming layer is weighted 0.2, so the result is a blend.
		controller.Crossfade("ChildOnly", TimeSpan.FromMilliseconds(1000));
		controller.Update(TimeSpan.FromMilliseconds(200));

		// Bone 1 is only animated by the outgoing layer, so it is the outgoing pose exactly.
		Assert.Equal(new Vector3(1.8f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Crossfade_HalfWeightBlendsTowardsIncomingPose()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		// Both clips animate bone 1: Move at X=1 (at 500 ms) and Other at X=4. After half the blend
		// the two weighted poses average, so X is between them.
		controller.Crossfade("Other", TimeSpan.FromSeconds(1));
		controller.Update(TimeSpan.FromMilliseconds(500));

		Vector3 pose = instance.GetLocalTransform(1).Translation;
		Assert.InRange(pose.X, 1.5f, 3.9f);
	}

	[Fact]
	public void IsCrossfading_FalseAfterPlayCancelsBlend()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");
		controller.Crossfade("Other", TimeSpan.FromSeconds(1));
		Assert.True(controller.IsCrossfading);

		controller.Play("Move");

		Assert.False(controller.IsCrossfading);
	}

	[Fact]
	public void Play_Clip_WrapsInClipNode()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		AnimationClip clip = instance.Model.Animations["Move"];

		controller.Play(clip);

		Assert.IsType<AnimationClipNode>(controller.CurrentTree);
		Assert.Same(clip, ((AnimationClipNode)controller.CurrentTree!).Clip);
		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.True(controller.IsPlaying);
	}

	[Fact]
	public void Play_NullClip_ThrowsArgumentNullException()
	{
		var controller = new AnimationController(CreateInstance());

		Assert.Throws<ArgumentNullException>(() => controller.Play((AnimationClip)null!));
	}

	[Fact]
	public void Play_Clip_AppliesFirstFrame()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);

		controller.Play(instance.Model.Animations["Move"]);
		controller.Update(TimeSpan.FromMilliseconds(500));

		Assert.Equal(new Vector3(1, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Crossfade_Clip_BlendsLikeTheTreeOverload()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		controller.Play("Move");
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade(instance.Model.Animations["Other"], TimeSpan.FromMilliseconds(400));

		Assert.True(controller.IsCrossfading);
		Assert.IsType<AnimationBlendNode>(controller.CurrentTree);

		controller.Update(TimeSpan.FromMilliseconds(400));

		Assert.False(controller.IsCrossfading);
		Assert.Equal("Other", ((AnimationClipNode)controller.CurrentTree!).Clip.Name);
		Assert.Equal(4f, instance.GetLocalTransform(1).Translation.X);
	}

	[Fact]
	public void Crossfade_NullClip_ThrowsArgumentNullException()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		Assert.Throws<ArgumentNullException>(
			() => controller.Crossfade((AnimationClip)null!, TimeSpan.FromMilliseconds(200)));
	}

	[Fact]
	public void Crossfade_SameClipObject_IsNoOp()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		AnimationClip clip = instance.Model.Animations["Move"];
		controller.Play(clip);
		controller.Update(TimeSpan.FromMilliseconds(500));

		controller.Crossfade(clip, TimeSpan.FromMilliseconds(200));

		Assert.False(controller.IsCrossfading);
		Assert.Equal(TimeSpan.FromMilliseconds(500), controller.Time);
	}

	[Fact]
	public void PendingTree_IsTheIncomingTree_DuringAndAfterCrossfade()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		var incoming = new AnimationClipNode(instance.Model.Animations["Other"]);
		controller.Play("Move");

		controller.Crossfade(incoming, TimeSpan.FromMilliseconds(200));

		// CurrentTree is the blend node during the fade, but PendingTree already reports the
		// tree playback will settle on.
		Assert.IsType<AnimationBlendNode>(controller.CurrentTree);
		Assert.Same(incoming, controller.PendingTree);

		controller.Update(TimeSpan.FromMilliseconds(300));

		Assert.False(controller.IsCrossfading);
		Assert.Same(incoming, controller.CurrentTree);
		Assert.Same(incoming, controller.PendingTree);
	}

	[Fact]
	public void PendingTree_IsCurrentTree_WhenNotCrossfading()
	{
		var controller = new AnimationController(CreateInstance());
		controller.Play("Move");

		Assert.Same(controller.CurrentTree, controller.PendingTree);
	}

	[Fact]
	public void Crossfade_SameTreeTwice_DoesNotThrow()
	{
		// Regression: the fade blend links its layers to the trees it wraps, so forgetting the
		// blend without emptying it left those trees owned and made the next crossfade throw.
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		var tree = new AnimationClipNode(instance.Model.Animations["Other"]);
		controller.Play("Move");

		controller.Crossfade(tree, TimeSpan.FromMilliseconds(100));
		controller.Update(TimeSpan.FromMilliseconds(200));

		controller.Crossfade(new AnimationClipNode(instance.Model.Animations["ChildOnly"]), TimeSpan.FromMilliseconds(100));
		controller.Update(TimeSpan.FromMilliseconds(200));

		// The reused tree can be layered again.
		controller.Crossfade(tree, TimeSpan.FromMilliseconds(100));
		controller.Seek(TimeSpan.Zero);

		Assert.True(controller.IsCrossfading);
	}

	[Fact]
	public void Crossfade_LeavesCurrentTreeUnparented()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance);
		var tree = new AnimationClipNode(instance.Model.Animations["Other"]);
		controller.Play("Move");

		controller.Crossfade(tree, TimeSpan.FromMilliseconds(100));

		// The incoming tree is wrapped by the fade blend while it runs, but the crossfade must not
		// leave it owned once the blend ends.
		controller.Update(TimeSpan.FromMilliseconds(200));

		Assert.True(controller.IsCrossfading == false);
		Assert.Null(controller.CurrentTree!.ParentLayer);
	}

	private static DrModelInstance CreateInstance(
		AnimationInterpolation interpolation = AnimationInterpolation.Linear)
	{
		var root = new DrModelBone("Root");
		var child = new DrModelBone("Child");
		root.Children = [child];
		var model = new DrModel(root);

		var channel = new AnimationChannel(
			1,
			[
				new AnimationChannelKeyframe(
					TimeSpan.Zero,
					new SrtTransform(Vector3.Zero, Quaternion.Identity, Vector3.One)),
				new AnimationChannelKeyframe(
					TimeSpan.FromSeconds(1),
					new SrtTransform(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One))
			])
		{
			TranslationInterpolation = interpolation
		};

		model.Animations["Move"] = new AnimationClip
		{
			Name = "Move",
			Duration = 1f,
			Channels = [channel]
		};

		// A second clip on the same bone, offset so a blend is easy to observe.
		model.Animations["Other"] = new AnimationClip
		{
			Name = "Other",
			Duration = 1f,
			Channels =
			[
				new AnimationChannel(
					1,
					[
						new AnimationChannelKeyframe(
							TimeSpan.Zero,
							new SrtTransform(new Vector3(4, 0, 0), Quaternion.Identity, Vector3.One))
					])
			]
		};

		// A clip that animates only the root, so bone 1 is left to the outgoing clip.
		model.Animations["ChildOnly"] = new AnimationClip
		{
			Name = "ChildOnly",
			Duration = 1f,
			Channels =
			[
				new AnimationChannel(
					0,
					[
						new AnimationChannelKeyframe(
							TimeSpan.Zero,
							new SrtTransform(Vector3.Zero, Quaternion.Identity, Vector3.One))
					])
			]
		};

		return new DrModelInstance(model);
	}
}

