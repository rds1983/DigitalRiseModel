# Samples

Runnable MonoGame projects under `Samples/` show the library in use. Each is a separate
executable that references the library project, so you can run any of them directly:

```bash
dotnet run --project Samples/PrimitivesDemo
dotnet run --project Samples/Character
```

## PrimitivesDemo

Builds a scene entirely from `MeshPrimitives` with no asset files: plane, box, sphere,
cylinder, cone, capsule and torus, each drawn twice — a solid, lit part and a matching line
wireframe. It demonstrates materials, the `cullClockwise` option (the sphere is built for
`RasterizerState.CullClockwise`) and drawing with `part.PrimitiveType`.

![PrimitivesDemo showing solid and wireframe primitives](images/samples-primitives.png)

```
dotnet run --project Samples/PrimitivesDemo
```

Drag to orbit, the mouse wheel zooms, Space pauses the spin, and Escape exits.

## Character

Loads a skinned glTF character, moves it across a field built with
`MeshPrimitives.CreatePlaneLines`, and switches between the `Idle` and `Run` clips with
crossfades. Pressing Space jumps: the character follows a simple gravity arc and plays the
model's `JumpStart` and `JumpEnd` clips. Pressing R draws or sheathes a separate static sword
model: it rides the spine on the back, and switches to the right hand through the
`DrawGreatSword` clip (played backwards to sheathe), then uses the `IdleGreatSword` and
`RunGreatSword` clips while held. A left click slashes with the drawn sword using the
`SlashGreatSword` clip. Drawing, sheathing and slashing are all layered over locomotion with an
animation tree (`AnimationBlendNode` + `AnimationBlendLayer`): the action owns the upper body and
the run or idle loops underneath it, so the character can act while running, start or stop moving
mid-action and settle back to idle without interrupting the action. The camera follows the
character's back, the mouse turns the character and pitches the camera like a third-person game,
and Escape toggles mouse lock.

![Character sample with the field grid, character and UI panels](images/samples-character.png)

```
dotnet run --project Samples/Character
```

- `W` / `A` / `S` / `D`: move relative to facing.
- `Space`: jump.
- `R`: draw or sheathe the sword.
- `Left click`: slash with the drawn sword.
- `R` and `Left click` also work while running.
- Mouse: turn the character, look up and down.
- `Escape`: toggle mouse lock. While locked the cursor is hidden; when unlocked you can use the
  window normally.

The sample starts with the mouse locked so the camera responds immediately.

### How it is put together

| File | Purpose |
| --- | --- |
| `CharacterGame.cs` | Input, clip switching, camera, Myra UI and the frame loop |
| `Scene.cs` | Field, character instance, sword and movement state, with `Draw(Renderer)` |
| `Graphics/Renderer.cs` | Scene-agnostic stock-effect renderer with `BeginFrame`/`EndFrame` |
| `Graphics/RenderStatistics.cs` | Per-frame draw call and triangle counters |
| `UI/*.xmmp` | Myra controls and stats panels |

The renderer picks `SkinnedEffect` when bone matrices are supplied and `BasicEffect` otherwise,
and throws if a skinned part is drawn without them. Skinned parts draw with an identity world
matrix because their bone transforms already include root motion.

The sword is a static model drawn with `BasicEffect` using its base color texture. Its world
matrix combines its own node transform, a mount offset and the posed carrier bone: `mixamorig:Spine`
while sheathed and `mixamorig:RightHand` while drawn. Switching the carrier and mount is what draws
or sheathes it, so attaching a prop to an animated character needs no skinning and no per-clip
animation code. The `DrawGreatSword` clip drives the hand to the shoulder and back, played
forwards to draw and with `AnimationFlags.PlayBackwards` to sheathe.

A frame is:

```csharp
_renderer.BeginFrame(view, projection);
_scene.Draw(_renderer);
_renderer.EndFrame();
```

See [Mesh primitives](mesh-primitives.md) and [Animation](animation.md) for the APIs they use.
