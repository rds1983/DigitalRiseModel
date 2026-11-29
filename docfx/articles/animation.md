# Animation

## How do I animate a model?

Three steps: load a model with animations, create a `DrModelInstance`, and drive an `AnimationController` from your update loop.

```csharp
using DigitalRiseModel;
using DigitalRiseModel.Animation;

// 1. Load. Clips arrive in model.Animations, keyed by name.
DrModel model = assets.LoadDrModel(graphicsDevice, "models/robot.glb");

// 2. One instance owns the pose.
var instance = new DrModelInstance(model);

// 3. Play a clip and advance it each frame.
var animation = new AnimationController(instance);
animation.Play("Walk");

// In Update:
animation.Update(gameTime.ElapsedGameTime);
```

That is the whole loop. The controller writes sampled poses into the instance's local bone transforms, and your renderer draws the instance as usual — if the mesh is skinned, pass `instance.GetSkinTransforms(skin.Index)` to your effect.

```csharp
// In Draw, for each skinned part:
Matrix[] bones = instance.GetSkinTransforms(part.Skin.Index);
```

Nothing about the shared `DrModel` changes, so you can create as many instances as you like from one model, each with its own pose.

### Which clips does my model have?

```csharp
foreach (string name in model.Animations.Keys)
{
    Console.WriteLine(name);
}
```

`Play(name)` returns `false` when the name is missing, so guard on the result if the clip is optional:

```csharp
if (!animation.Play("Walk"))
{
    animation.Play(model.Animations.Keys.First());
}
```

### How do I blend between clips?

Use `Crossfade`. The current pose blends into the new clip over the given duration, which avoids
the snap of a hard cut:

```csharp
animation.Crossfade("Run", TimeSpan.FromMilliseconds(200));
```

`Crossfade(string name, TimeSpan)` returns `false` when the clip is missing, matching `Play`. The
outgoing clip keeps advancing during the blend, so both poses are sampled at their own times. A
zero or negative duration is a hard cut, and passing the clip that is already playing does
nothing, so a state machine can call it every frame. `IsCrossfading` reports whether a blend is
in progress.

The outgoing clip keeps the flags it was playing with, so it keeps looping or reversing while the
incoming clip starts under the flags you pass:

```csharp
animation.Play("Run", AnimationFlags.Loop);
animation.Crossfade("JumpStart", TimeSpan.FromMilliseconds(200), AnimationFlags.None);
```

Here `Run` keeps wrapping for the duration of the blend while `JumpStart` plays once. When the
blend finishes, `AnimationController.Flags` describes the incoming clip.

### How do I start at a specific frame or scrub?

Use `Pause`, `Seek` and `Resume`. `Seek` clamps to the clip and applies that pose without changing play state, which is what a timeline slider needs:

```csharp
animation.Pause();
animation.Seek(TimeSpan.FromSeconds(0.75));
animation.Resume();
```

### How do I play once, or in reverse?

Pass `AnimationFlags` to `Play` or `Crossfade`. The flags belong to the clip that starts, so each
clip carries its own playback mode:

```csharp
animation.Play("Taunt", AnimationFlags.None);          // once, forwards, stops on the last frame
animation.Play("Walk", AnimationFlags.Loop);           // wrap at the ends
animation.Play("Land", AnimationFlags.PlayBackwards);  // play from the end to the start
```

Combine them with `|` when you need both:

```csharp
animation.Crossfade("Run", TimeSpan.FromMilliseconds(200), AnimationFlags.Loop);
```

`AnimationFlags.None` is the default, so a clip plays once and forwards unless you ask otherwise.
`Speed` scales either direction, so `Speed = 0.5f` with `PlayBackwards` gives slow reverse.
`IsPlaying` becomes `false` when a non-looping clip reaches its end.

### What if I don't want the controller?

Sample the channels yourself and write the transforms wherever you like:

```csharp
foreach (AnimationChannel channel in clip.Channels)
{
    SrtTransform pose = channel.Sample(elapsed);
    instance.SetLocalTransform(channel.BoneIndex, pose.ToMatrix());
}
```

This is the same work the controller does. It is useful when you need blending, layering or a different time source.

### How do I describe a multi-layer blend?

`BlendedAnimationClip` holds an observable `Layers` collection of `AnimationBlendLayer` values.
Each layer pairs a clip with a `Weight`, a `TimeOffset`, an optional bone filter (no filter means
every bone the clip animates) and `Flags`. The layers are baked together into one clip, so you can
hand the result straight to a controller.

```csharp
var blended = new BlendedAnimationClip();
blended.Layers.Add(new AnimationBlendLayer(runClip) { Flags = AnimationFlags.Loop });

var aim = new AnimationBlendLayer(aimClip)
{
    Weight = 0.5f,
    Flags = AnimationFlags.Loop
};
aim.AddToBoneFilter(upperBodyBone);
blended.Layers.Add(aim);
```

## Animation data

`DrModel.Animations` is a `Dictionary<string, AnimationClip>` keyed by clip name. Loaded glTF animations populate it; you can also build clips by hand.

### AnimationClip

| Member | Meaning |
| --- | --- |
| `Name` | Clip name. Duplicate glTF names are made unique with `_1`, `_2`, suffixes. |
| `Duration` | Clip length in seconds. For glTF this is the largest keyframe time. |
| `Channels` | One `AnimationChannel` per animated bone. |
| `Tag` | Free-form identifier for your own use. |

`AnimationClip` and `BlendedAnimationClip` both implement `IAnimationClip`, the interface
`AnimationController` plays. It exposes only `Name`, `Duration`, `Channels` and `Tag`, so you can
plug in a clip type of your own:

```csharp
public interface IAnimationClip
{
    string Name { get; }
    float Duration { get; }
    IReadOnlyList<AnimationChannel> Channels { get; }
    object? Tag { get; }
}
```

`AnimationClip.Channels` remains a settable `AnimationChannel[]`; it satisfies the interface
through an explicit implementation. `Play(IAnimationClip)` and `Crossfade(IAnimationClip, ...)`
accept any implementation, and `CurrentClip` is typed `IAnimationClip?`.

### AnimationChannel

A channel animates one bone with a sequence of complete scale-rotation-translation poses.

| Member | Meaning |
| --- | --- |
| `BoneIndex` | Index into `DrModel.Bones` of the animated bone. |
| `Keyframes` | `AnimationChannelKeyframe[]`, ordered by time. |
| `TranslationInterpolation` | `Step`, `Linear` or `CubicSpline`. Defaults to `Linear`. |
| `RotationInterpolation` | Same modes; rotation interpolates with slerp. Defaults to `Linear`. |
| `ScaleInterpolation` | Same modes. Defaults to `Linear`. |

Interpolation is stored per component, so a channel can step its translation while interpolating rotation.

### BlendedAnimationClip and AnimationBlendLayer

`BlendedAnimationClip.Layers` is an `ObservableCollection<AnimationBlendLayer>` in the order the
layers are meant to combine. Adding or removing a layer marks the derived values stale, and
`Duration` and `Channels` rebuild on the next access. Each `AnimationBlendLayer` is constructed
with its `Clip` and holds:

| Member | Meaning |
| --- | --- |
| `Clip` | The `AnimationClip` the layer samples. Set in the constructor. |
| `Weight` | Contribution to the blend. Non-negative; defaults to 1. |
| `TimeOffset` | Time added to the sampling time. Defaults to zero. |
| `Flags` | `AnimationFlags` that map the layer's time onto its clip. Defaults to `None`. |

The bone filter is built through methods rather than a settable collection, so each edit notifies
the blend:

| Member | Meaning |
| --- | --- |
| `HasBoneFilter` | `true` once a filter exists; otherwise the layer affects every bone. |
| `AddToBoneFilter(int boneIndex)` | Creates the filter if needed and allows that bone. |
| `IsInBoneFilter(int boneIndex)` | Whether the filter allows the bone. Throws when `HasBoneFilter` is false. |
| `ClearBoneFilter()` | Removes the filter, so the layer affects every bone again. |

There is no way to remove a single bone from a filter; use `ClearBoneFilter` and add the bones you
want back, or remove and re-add the layer with a fresh one.

`BlendedAnimationClip` implements `IAnimationClip` so it can be handed to the controller, which
plays the baked result. Every layer property feeds the bake:

- `Duration` is the latest time any layer's clip reaches: the largest `TimeOffset + Clip.Duration`.
- `Channels` has one entry per animated bone. A layer contributes to a bone when it has no bone
  filter (or the filter allows the bone) and its `Weight` is above zero. The channel's key times
  are the union of the contributing layers' `TimeOffset`-shifted keyframes, and each pose is the
  `Weight`-weighted blend of those layers (translation and scale average linearly, rotation uses
  slerp).
- `TimeOffset` places a layer on the blended timeline; before its offset the layer holds its
  first pose, which also means an offset layer has zero influence until its start.
- `Flags` map the blended time onto the layer's clip: `PlayBackwards` reverses the layer, and
  `Loop` wraps it instead of clamping at the clip ends. A looping layer keeps repeating its
  keyframes across the whole blended duration, so a short cycle can sit under a longer layer
  (for example a run cycle under a longer slash).

Playing a blend through the controller therefore applies the combined pose, not each layer
independently. The bake runs on demand after `Layers` changes or after a layer property changes
(`AnimationBlendLayer` raises `PropertyChanged`, so a weight fade re-bakes every frame). Editing a
layer's `Clip` keyframes in place is not detected; remove and re-add the layer if a clip's data
changes.

### AnimationChannelKeyframe

Each keyframe is a `TimeSpan` time relative to the clip start and a full `SrtTransform` pose.

```csharp
var channel = new AnimationChannel(
    boneIndex: 1,
    keyframes:
    [
        new AnimationChannelKeyframe(TimeSpan.Zero, SrtTransform.Identity),
        new AnimationChannelKeyframe(
            TimeSpan.FromSeconds(1),
            new SrtTransform(
                new Vector3(0f, 1f, 0f),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2),
                Vector3.One))
    ])
{
    RotationInterpolation = AnimationInterpolation.Linear
};
```

## Building a clip by hand

```csharp
var clip = new AnimationClip
{
    Name = "Bob",
    Duration = 2f,
    Channels = [channel]
};

model.Animations["Bob"] = clip;
```

## Sampling rules

`AnimationChannel.Sample(TimeSpan)` evaluates a channel:

- Times at or before the first keyframe return the first pose; times at or after the last return the last pose, so there is no clamping configuration to think about.
- Between keyframes, each component uses its own mode. `Step` holds the earlier value, `Linear` blends, and rotation uses shortest-path spherical interpolation.
- `CubicSpline` channels are linear at runtime: baked keyframes do not keep the cubic tangents. glTF cubic tracks are still converted correctly at load time.
- Sampling a channel with no keyframes throws `InvalidOperationException`.

## Controller reference

`AnimationController` owns single-clip playback for one `DrModelInstance`.

| Member | Meaning |
| --- | --- |
| `Instance` | The animated `DrModelInstance`. |
| `CurrentClip` | The active `IAnimationClip`, or `null`. |
| `Time` / `Duration` | Current time and clip length. |
| `IsPlaying` | `true` while the clip is advancing. |
| `Flags` | `AnimationFlags` for the current clip. Defaults to `AnimationFlags.None`. |
| `Speed` | Non-negative multiplier. Defaults to `1`. |

| Method | Behavior |
| --- | --- |
| `Play(string name, AnimationFlags flags = None)` | Looks up the clip in `DrModel.Animations`. Returns `false` if it is missing. |
| `Crossfade(string name, TimeSpan duration, AnimationFlags flags = None)` | Blends the current pose into a clip. Returns `false` if it is missing. |
| `Play(IAnimationClip clip, AnimationFlags flags = None)` | Resets every bone to the bind pose, then applies the clip's first frame. |
| `Crossfade(IAnimationClip clip, TimeSpan duration, AnimationFlags flags = None)` | Blends the current pose into a clip. |
| `Update(TimeSpan deltaTime)` | Advances time, wraps or stops at the ends, and applies the pose. Negative values throw. |
| `Pause()` | Stops advancing but keeps the current clip and pose. |
| `Resume()` | Continues from the current time, restarting if the clip had finished. |
| `Seek(TimeSpan time)` | Jumps to a clamped time and applies that pose without changing play state. |
| `Stop()` | Clears the clip and restores the bind pose. |

## glTF mapping

When a model is loaded, glTF translation, rotation and scale tracks are merged into one keyframe array per bone:

- The loader takes the union of all key times for the bone and samples each track there.
- Rotation-only clips keep the bone's translation and scale, because components without a track fall back to the bone's local transform.
- Missing animation names become `Animation{n}`.
- Morph target weight animation is not supported and throws `NotSupportedException`.

See [Loading glTF](gltf-loading.md) for the loader-side details.

## Limitations

- One clip plays at a time in `AnimationController`, whatever `IAnimationClip` it was given.
- Playback writes local transforms only. Skinning still happens through `DrModelInstance.GetSkinTransforms` in your renderer.
- `CubicSpline` is linear between baked keyframes at runtime.
