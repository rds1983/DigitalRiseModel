# Character

A runnable MonoGame sample that drives an animated character across a flat field with WASD movement, mouse turning and a chase camera.

```bash
dotnet run --project Samples/Character
```

## Controls

- `W` / `A` / `S` / `D`: move the character relative to its facing.
- `Space`: jump.
- Mouse: turn the character and pitch the camera. The cursor is re-centred while locked.
- `Escape`: toggle mouse lock. The cursor is hidden while locked.

The camera always sits behind the character's back. The sample starts with the mouse locked so
the camera responds immediately.

## What it shows

- Loading a skinned glTF model through `AssetManager.LoadDrModel`.
- Attaching a separate static model (the sword) to a bone, so it follows the posed spine as the character animates.
- Driving `Run`, `Idle`, `JumpStart` and `JumpEnd` clips with `AnimationController`, crossfading between locomotion and playing the jump clips around a simple gravity arc.
- Building the ground field with `MeshPrimitives.CreatePlaneLines`.
- Applying the character's position and facing to the root bone *after* the controller samples the clip, so movement and animation compose.
- Rendering with stock MonoGame effects only, through a `BeginFrame`/`Draw`/`EndFrame` renderer.
- Myra controls and stats panels, set up the same way as the viewer's UI.

## Code map

| File | Purpose |
| --- | --- |
| `CharacterGame.cs` | Input, clip switching, camera, Myra UI and the frame loop |
| `Scene.cs` | Holds the field, character and sword, movement and facing state, and `Draw(Renderer)` |
| `Graphics/Renderer.cs` | Low-level stock-effect renderer, scene-agnostic |
| `Graphics/RenderStatistics.cs` | Per-frame draw call and triangle counters |
| `UI/ControlsPanel.xmmp` | Myra controls overlay; regenerate with `myra-export` |
| `Content/mixamo.gltf`, `Content/mixamo.bin` | Character model with `Idle` and `Run` clips |
| `Content/sword.gltf`, `Content/sword.bin`, `Content/sword2_final_cm.jpg` | Sword, mounted on the character's back |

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

## Attaching the sword

The mount is defined once in bind-pose character space, then re-expressed through the spine bone's
current pose each frame:

```csharp
Matrix bindToPosed = Matrix.Invert(spineAtBind) * spineNow;
Matrix world = swordMount * bindToPosed;
```

That keeps the sword glued to the back without hand-tuning values inside the bone's rotated and
centimetre-scaled local frame. `swordMount` combines, in order:

1. a translation that moves the model origin to the grip, because the mesh pivot sits mid-blade
   and the sword must rotate about the point a hand would hold,
2. a uniform scale that brings the authored mesh to a realistic carried length,
3. the sword mesh's own node transform, which stands the blade up,
4. a half turn plus a slight lean, so the pommel rises above the head and the blade crosses the
   back diagonally,
5. the anchor on the character, just above and behind the right shoulder.

Because the mount rides the spine's *absolute* transform, the sword follows every clip — idle,
run and jump — without any extra animation code.


## Model source

The character model is from [Mixamo](https://www.mixamo.com/). The sword is
[Bastard Sword](https://opengameart.org/content/bastard-sword) from OpenGameArt.
