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
		Assert.Null(controller.CurrentClip);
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
		Assert.Equal("Move", controller.CurrentClip!.Name);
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

		Assert.Equal("Move", controller.CurrentClip!.Name);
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
		var controller = new AnimationController(instance)
		{
			Loop = false
		};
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
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(1250));

		Assert.Equal(TimeSpan.FromMilliseconds(250), controller.Time);
		Assert.True(controller.IsPlaying);
		Assert.Equal(new Vector3(0.5f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_LoopDisabled_StopsAtClipEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			Loop = false
		};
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
		Assert.Null(controller.CurrentClip);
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
		var controller = new AnimationController(instance)
		{
			Loop = false
		};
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
		var controller = new AnimationController(instance)
		{
			Loop = false
		};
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
		var controller = new AnimationController(instance)
		{
			PlayBackwards = true
		};

		controller.Play("Move");

		Assert.Equal(TimeSpan.FromSeconds(1), controller.Time);
		Assert.Equal(new Vector3(2, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_Backwards_DecrementsTime()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			PlayBackwards = true
		};
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(250));

		Assert.Equal(TimeSpan.FromMilliseconds(750), controller.Time);
		Assert.Equal(new Vector3(1.5f, 0, 0), instance.GetLocalTransform(1).Translation);
	}

	[Fact]
	public void Update_BackwardsLoop_WrapsToEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			PlayBackwards = true
		};
		controller.Play("Move");

		controller.Update(TimeSpan.FromMilliseconds(1250));

		Assert.Equal(TimeSpan.FromMilliseconds(750), controller.Time);
		Assert.True(controller.IsPlaying);
	}

	[Fact]
	public void Update_BackwardsLoopDisabled_StopsAtZero()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			Loop = false,
			PlayBackwards = true
		};
		controller.Play("Move");

		controller.Update(TimeSpan.FromSeconds(2));

		Assert.Equal(TimeSpan.Zero, controller.Time);
		Assert.False(controller.IsPlaying);
		Assert.Equal(Matrix.Identity, instance.GetLocalTransform(1));
	}

	[Fact]
	public void Resume_BackwardsAtStart_RestartsFromEnd()
	{
		DrModelInstance instance = CreateInstance();
		var controller = new AnimationController(instance)
		{
			Loop = false,
			PlayBackwards = true
		};
		controller.Play("Move");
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
		Assert.Equal("Move", controller.CurrentClip!.Name);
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

		Assert.Equal("Move", controller.CurrentClip!.Name);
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

		Assert.Equal("Other", controller.CurrentClip!.Name);
		Assert.False(controller.IsCrossfading);
		Assert.Equal(TimeSpan.Zero, controller.Time);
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
		Assert.Equal("Other", controller.CurrentClip!.Name);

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
		Assert.Null(controller.CurrentClip);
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
