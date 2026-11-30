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

`Crossfade(string name, TimeSpan)` returns `false` when the clip is missing, matching `Play`. A
zero or negative duration is a hard cut, and passing the clip that is already playing does
nothing, so a state machine can call it every frame. `IsCrossfading` reports whether a blend is
in progress.

The incoming clip starts from its first frame while the outgoing clip keeps playing from where it
was, so neither one jumps or restarts. The blend lasts exactly the duration you pass, after which
the incoming clip continues uninterrupted from the time it already reached. `CurrentTree` is the
blend while it runs, so you can inspect the outgoing and incoming layers, and becomes the incoming
clip when it ends. `PendingTree` always reports the clip playback settles on, which is the right
thing to compare against when deciding whether the animation you want is already playing.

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

### How do I blend or layer clips?

Build a blend by adding layers. Blending uses an animation tree: a tree is evaluated on demand at a
time, and the controller only advances time and asks the tree for a pose. There are two node kinds:

- `AnimationClipNode` wraps one `AnimationClip` — the leaf.
- `AnimationBlendNode` holds the layers and combines them — the branch.

```csharp
var blended = new AnimationBlendNode();
blended.AddLayer(new AnimationBlendLayer(runClip) { Weight = 0.5f });
blended.AddLayer(new AnimationBlendLayer(walkClip) { Weight = 0.5f });

animation.Play(blended);
```

`AnimationBlendLayer` takes either an `AnimationClip` (wrapped in a node for you) or any
`AnimationTreeNode`, so a layer can also wrap another blend node. Layers are read and changed through
`LayersCount`, `GetLayer(int)`, `AddLayer(...)` and `RemoveLayer(int)` rather than an exposed
collection, so the node can watch each layer and keep its `Duration` up to date.

Each layer defaults to `Weight` 1, so two layers blend evenly. Poses for the same bone are averaged
by `Weight`: translation and scale interpolate linearly, rotation uses spherical interpolation. A
layer with `Weight` 0 contributes nothing, so weight is the simplest way to fade one animation in
and out.

#### How do I blend only part of the body?

A layer can restrict itself to a set of bones. This is how you play an upper-body animation over a
lower-body one, such as aiming or swinging a weapon while the legs keep running. Give each layer a
bone filter so they target different bones instead of averaging over the same ones:

```csharp
// A bone's subtree, and everything outside it. The lower body here is the two leg chains; the
// hips are left out because their subtree also contains the spine.
var lowerBody = new HashSet<int>();
lowerBody.UnionWith(model.CreateBoneFilter("mixamorig:LeftUpLeg")!);
lowerBody.UnionWith(model.CreateBoneFilter("mixamorig:RightUpLeg")!);
HashSet<int> upperBody = model.CreateInverseBoneFilter(lowerBody);

var lower = new AnimationBlendLayer(runClip) { Flags = AnimationFlags.Loop };
lower.AddToBoneFilter(lowerBody);

var upper = new AnimationBlendLayer(slashClip);
upper.AddToBoneFilter(upperBody);

var blended = new AnimationBlendNode();
blended.AddLayer(lower);
blended.AddLayer(upper);
animation.Play(blended);
```

`DrModel.FindBoneByName(name, caseSensitive)` finds a bone, `CreateBoneFilter` returns a bone and
all of its descendants (or `null` when the name is missing), and `CreateInverseBoneFilter` returns
every bone not in the given set.

A layer without a filter affects every bone its node animates. `HasBoneFilter` tells you whether a
filter is set, `IsInBoneFilter(boneIndex)` tests one bone, and `ClearBoneFilter()` removes the
filter again. There is no way to remove a single bone; clear the filter and add the bones you want
back.

#### How do I shift, loop or reverse a layer?

`TimeOffset` moves a layer along the blended timeline, and `Flags` control how its time maps onto
its node. This lets a short cycle keep running under a longer one, or a layer play backwards:

```csharp
var run = new AnimationBlendLayer(runClip)
{
    Flags = AnimationFlags.Loop        // repeat the short cycle for the whole blend
};

var slash = new AnimationBlendLayer(slashClip)
{
    TimeOffset = TimeSpan.FromMilliseconds(150)   // start the swing a little later
};

var sheath = new AnimationBlendLayer(drawClip)
{
    Flags = AnimationFlags.PlayBackwards           // play the draw in reverse
};
```

Evaluation walks the layers in order and is stateless, so a weight, offset, flag or filter change
takes effect on the next frame without any refresh call. Because a layer holds a node rather than a
clip, layers nest: a layer can wrap another `AnimationBlendNode` to blend groups first and blend the
results afterwards.

## Animation data

`DrModel.Animations` is a `Dictionary<string, AnimationClip>` keyed by clip name. Loaded glTF animations populate it; you can also build clips by hand.

### AnimationClip

| Member | Meaning |
| --- | --- |
| `Name` | Clip name. Duplicate glTF names are made unique with `_1`, `_2`, suffixes. |
| `Duration` | Clip length in seconds. For glTF this is the largest keyframe time. |
| `Channels` | One `AnimationChannel` per animated bone. |
| `Tag` | Free-form identifier for your own use. |

`AnimationClip` is the raw keyframe data. To play it, wrap it in an `AnimationClipNode`, or for
layering, build an `AnimationBlendNode` (see below). The controller plays an `AnimationTreeNode`,
not a clip, so `Play(AnimationTreeNode)` and `Crossfade(AnimationTreeNode, ...)` accept any tree and
`CurrentTree` is typed `AnimationTreeNode?`. The by-name overloads wrap a clip in a node for you.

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

### AnimationBlendNode and AnimationBlendLayer

`AnimationBlendNode` has no public layer collection. Its layers are managed through `LayersCount`,
`GetLayer(int layerIndex)`, `AddLayer(AnimationBlendLayer layer)`, `RemoveLayer(int layerIndex)` and
`RemoveAllLayers()`. The node and layer link back to their owners (`ParentNode`, `ParentLayer`), so a
change anywhere in the tree walks up to the root and invalidates each blend's cached `Duration`,
which is rebuilt on the next access. A node or layer belongs to one owner at a time; adding it to a
second one throws.

Each layer is constructed with an `AnimationTreeNode` or an `AnimationClip` (wrapped in an
`AnimationClipNode`) and holds:

| Member | Meaning |
| --- | --- |
| `Node` | The `AnimationTreeNode` this layer evaluates. Set in the constructor. |
| `Weight` | Contribution to the blend. Non-negative; defaults to 1. |
| `TimeOffset` | Time added to the sampling time. Defaults to zero. |
| `Flags` | `AnimationFlags` that map the layer's time onto its node. Defaults to `None`. |

The bone filter is built through methods rather than a settable collection, so each edit notifies
any listener:

| Member | Meaning |
| --- | --- |
| `HasBoneFilter` | `true` once a filter exists; otherwise the layer affects every bone. |
| `AddToBoneFilter(int boneIndex)` | Creates the filter if needed and allows that bone. |
| `AddToBoneFilter(HashSet<int> boneIndices)` | Adds a set of bones, such as `DrModel.CreateBoneFilter` returns. |
| `IsInBoneFilter(int boneIndex)` | Whether the filter allows the bone. Throws when `HasBoneFilter` is false. |
| `ClearBoneFilter()` | Removes the filter, so the layer affects every bone again. |

`AnimationBlendNode.Duration` is the latest time any layer reaches: the largest
`TimeOffset + Node.Duration`.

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

`AnimationController` owns playback of one animation tree for one `DrModelInstance`.

| Member | Meaning |
| --- | --- |
| `Instance` | The animated `DrModelInstance`. |
| `CurrentTree` | The active `AnimationTreeNode`, or `null`. During a crossfade this is the blend. |
| `PendingTree` | The tree that settles playback: the incoming tree during a crossfade, otherwise `CurrentTree`. |
| `Time` / `Duration` | Current time and tree length. |
| `IsPlaying` | `true` while the tree is advancing. |
| `Flags` | `AnimationFlags` for the current tree. Defaults to `AnimationFlags.None`. |
| `Speed` | Non-negative multiplier. Defaults to `1`. |

| Method | Behavior |
| --- | --- |
| `Play(string name, AnimationFlags flags = None)` | Looks up the clip in `DrModel.Animations`, wraps it in a node and plays it. Returns `false` if it is missing. |
| `Crossfade(string name, TimeSpan duration, AnimationFlags flags = None)` | Same, blended into the current pose. |
| `Play(AnimationClip clip, AnimationFlags flags = None)` | Wraps the clip in an `AnimationClipNode` and plays it. |
| `Crossfade(AnimationClip clip, TimeSpan duration, AnimationFlags flags = None)` | Wraps the clip in a node and blends into it. |
| `Play(AnimationTreeNode tree, AnimationFlags flags = None)` | Resets every bone to the bind pose, then applies the tree's first frame. |
| `Crossfade(AnimationTreeNode tree, TimeSpan duration, AnimationFlags flags = None)` | Blends the current pose into a tree. |
| `Update(TimeSpan deltaTime)` | Advances time, wraps or stops at the ends, and applies the pose. Negative values throw. |
| `Pause()` | Stops advancing but keeps the current tree and pose. |
| `Resume()` | Continues from the current time, restarting if the tree had finished. |
| `Seek(TimeSpan time)` | Jumps to a clamped time and applies that pose without changing play state. |
| `Stop()` | Clears the tree and restores the bind pose. |

## glTF mapping

When a model is loaded, glTF translation, rotation and scale tracks are merged into one keyframe array per bone:

- The loader takes the union of all key times for the bone and samples each track there.
- Rotation-only clips keep the bone's translation and scale, because components without a track fall back to the bone's local transform.
- Missing animation names become `Animation{n}`.
- Morph target weight animation is not supported and throws `NotSupportedException`.

See [Loading glTF](gltf-loading.md) for the loader-side details.

## Limitations

- One tree plays at a time in `AnimationController`; layer clips inside an `AnimationBlendNode`.
- Playback writes local transforms only. Skinning still happens through `DrModelInstance.GetSkinTransforms` in your renderer.
- `CubicSpline` is linear between baked keyframes at runtime.
