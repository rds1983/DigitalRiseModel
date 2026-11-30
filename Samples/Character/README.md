# Character

A runnable MonoGame sample that drives an animated character across a flat field with WASD movement, mouse turning and a chase camera.

```bash
dotnet run --project Samples/Character
```

## Controls

- `W` / `A` / `S` / `D`: move the character relative to its facing.
- `Space`: jump.
- `R`: draw or sheathe the sword. Works while moving, too.
- `Left click`: slash with the drawn sword. Works while moving, too.
- Mouse: turn the character and pitch the camera. The cursor is re-centred while locked.
- `Escape`: toggle mouse lock. The cursor is hidden while locked.

The camera always sits behind the character's back. The sample starts with the mouse locked so
the camera responds immediately.

## What it shows

- Loading a skinned glTF model through `AssetManager.LoadDrModel`.
- Attaching a separate static model (the sword) to a bone, switching its carrier between the spine and the right hand to draw or sheathe it.
- Driving `Idle`, `Run`, `JumpStart`, `JumpEnd`, `IdleGreatSword`, `RunGreatSword`, `DrawGreatSword` and `SlashGreatSword` clips with `AnimationController`, crossfading between locomotion and playing the jump, weapon and slash clips.
- Layering drawing, sheathing and slashing over locomotion with an animation tree (`AnimationBlendNode` + `AnimationBlendLayer`): each action owns the upper body and the run or idle clip loops underneath it, so the character can draw, sheathe or slash while running, start or stop moving mid-action, and settle back to idle without interrupting it.
- Building the ground field with `MeshPrimitives.CreatePlaneLines`.
- Applying the character's position and facing to the root bone *after* the controller samples the clip, so movement and animation compose.
- Rendering with stock MonoGame effects only, through a `BeginFrame`/`Draw`/`EndFrame` renderer.
- Myra controls, stats and animation-tree panels, set up the same way as the viewer's UI. The tree panel is built in code with a `TreeView` (MyraPad cannot create one); each row stacks a label (the clip name, or "Blend" for a blend) above its progress bar, and a crossfade appears as the blend of the outgoing and incoming clips.

## Code map

| File | Purpose |
| --- | --- |
| `CharacterGame.cs` | Input, clip switching, camera, Myra UI and the frame loop |
| `Scene.cs` | Holds the field, character and sword, movement and facing state, and `Draw(Renderer)` |
| `Graphics/Renderer.cs` | Low-level stock-effect renderer, scene-agnostic |
| `Graphics/RenderStatistics.cs` | Per-frame draw call and triangle counters |
| `UI/ControlsPanel.xmmp` | Myra controls overlay; regenerate with `myra-export` |
| `UI/TreePanel.xmmp`, `UI/TreePanel.cs` | Animation-tree overlay; the `TreeView` rows are built in code |
| `Content/mixamo.gltf`, `Content/mixamo.bin` | Character model with the idle, run, jump and greatsword clips |
| `Content/sword.gltf`, `Content/sword.bin`, `Content/sword2_final_cm.jpg` | Sword, mounted on the back or held in the hand |

## Renderer design

`Renderer` mirrors the viewer's renderer: it owns no scene content, only the effects, device
state and statistics. A frame looks like this:

```csharp
_renderer.BeginFrame(view, projection);
_scene.Draw(_renderer);
_renderer.EndFrame();
```

`DrawPart(part, world, boneMatrices)` picks the effect per part:

- `boneMatrices` is not null → `SkinnedEffect`. The world matrix stays identity because the bone
  transforms already include the root motion.
- `boneMatrices` is null → `BasicEffect`, with lighting enabled only when the part has normals,
  and the material's base color texture when it has one. The field and the sword use this path.

A part that has `Skin` but receives `null` bone matrices throws `InvalidOperationException`, so a
forgotten skinning setup fails loudly instead of drawing the bind pose.

`DrawInstance(instance)` draws every part of a `DrModelInstance`, resolving the world matrix and
skin transforms itself.

## Drawing and sheathing the sword

The sword is a static model drawn with `BasicEffect`, so its world matrix combines three parts:

```csharp
Matrix world = swordNodeTransform * mount * carrierBoneAbsolute;
```

`swordNodeTransform` is the sword mesh's own node transform. `mount` is the fixed offset, scale
and turn that orient the sword relative to its carrier bone, copied from the tutorial's `StepX`
sample. `carrierBoneAbsolute` is the posed bone the sword rides, taken from the instance's
`AbsoluteBoneTransforms`.

The carrier and mount switch with `Scene.SwordInHand`:

| State | Carrier | Mount |
| --- | --- | --- |
| Sheathed | `mixamorig:Spine` | offset (-12, 0, -20), 16x scale, 180° about Z |
| Drawn | `mixamorig:RightHand` | offset (50, 0, 0), 16x scale, 270° about Z |

`CharacterGame` drives a small weapon state machine on `R`. Drawing crossfades into a blend of
`DrawGreatSword` over the current locomotion (upper body from the draw, legs from the run or
idle); at a third of the way through that clip the sword jumps to the hand, and when the clip
ends the state settles to `Drawn` and the `IdleGreatSword` / `RunGreatSword` clips take over.
Sheathing replays the same clip with `AnimationFlags.PlayBackwards`, so the sword stays in hand
until two thirds of the way through and then returns to the spine.

Because the action is layered over locomotion, the character keeps moving while drawing or
sheathing; the base switches between the run and idle clips as the player starts or stops moving,
and the game re-seeks the action's elapsed time so a base switch never restarts the draw.

Because the mount rides the carrier bone's absolute transform, the sword follows every clip —
idle, run and jump — without any per-clip attachment code.


## Model source

The character model is from [Mixamo](https://www.mixamo.com/). The sword is
[Bastard Sword](https://opengameart.org/content/bastard-sword) from OpenGameArt.
