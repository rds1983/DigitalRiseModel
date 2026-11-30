# AGENTS.md

Instructions for AI agents working in this repository.

## Ground rules

1. **Data only.** Model types must not expose `Draw`, effects, shaders, render states or renderer callbacks. `GltfLoader` may create buffers from a caller-supplied `GraphicsDevice` but must never issue draw calls.
2. **MonoGame types only.** Use `VertexBuffer`, `Matrix`, `BoundingSphere` and friends. No Stride/SharpDX/Silk.NET/OpenGL/Vulkan/SDL or parallel math abstractions.
3. **Independent implementation.** Follow the documented XNA 4.0 model API shape, but do not copy, port or transliterate upstream MonoGame/XNA/DigitalRune source or internal designs.
4. **Dependencies.** Versions live only in `Directory.Packages.props`. The library targets the oldest supported MonoGame with `PrivateAssets="All"`. Ask before adding a package or changing platform dependencies.
5. **Public API is a contract.** XML docs and tests for every public member; `[Obsolete]` with guidance before removing one.
6. **Smallest change.** Do not refactor or reformat unrelated code.

## Layout and conventions

- Namespace `DigitalRiseModel`; `Gltf/`, `Vertices/` and `Animation/` hold the matching sub-namespaces. Root model types stay at the library project root — no `code/` or `Graphics/` folder.
- One public type per file, named after the type.
- Match the surrounding style; `dotnet format --verify-no-changes` must stay clean.
- Validate public entry points with BCL helpers (`ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative`); trust internal callers.
- Malformed asset data throws `InvalidDataException` with context; never silently skip unless the caller opted in.
- `Dispose` is idempotent, clears owned references, and never disposes what the type does not own.
- Hot paths must not allocate per element; do not add `async` to CPU-bound geometry or animation code.

## API design

- Keep the `Dr` prefix; never shadow MonoGame's `Model`/`ModelMesh`/`ModelMeshPart`.
- Collections are arrays — no wrapper types or change tracking. Array setters maintain back-references (`Children` → `Parent`, `MeshParts` → `Mesh`).
- Linked pairs are two-sided: `DrModelBone.Mesh` ↔ `DrModelMesh.ParentBone` (internal setter).
- Cache derived data (e.g. `DrModelMesh.BoundingSphere`) and invalidate it when inputs change; no public invalidation without a concrete need.
- `DrModelInstance` owns the per-instance pose only — no playback or sampling APIs on it.
- `GltfLoader` is internal and `partial`, with animation conversion kept in `GltfLoader.Animation.cs`. Public loading is `AssetManager.LoadDrModel` through `AssetManager.UseLoader`. Khronos `glTF2Loader` parses only; accessor decoding and buffer creation are ours.
- Animation data on `DrModel` is keyframes only. TRS tracks are resampled at the union of their key times, duration is the max keyframe time, duplicate clip names get `_1`/`_2` suffixes, `CubicSpline` is treated as linear between baked keys, and morph-target weight animation is out of scope.
- `SrtTransform` owns pose interpolation and TRS→matrix; do not duplicate either.
- Textures load through XNAssets. `DrTextureInfo` carries the `KHR_texture_transform` and sampler data that the shader applies.
- `ModelLoadFlags` stays in the `AssetManager` cache key; skipped textures leave `DrTextureInfo.Texture` null.
- `CopyBoneTransformsTo`/`CopyBoneTransformsFrom`/`CopyAbsoluteBoneTransformsTo` keep XNA semantics, including parents before children.
- Document units, handedness, and vertex/index/texture formats. Keep ordering deterministic across runs.

## Animation tree

- Evaluated live every frame: `AnimationTreeNode` → `AnimationClipNode` (leaf) or `AnimationBlendNode` (branch of `AnimationBlendLayer`s).
- A node and a layer each have exactly one owner; adding to a second throws.
- Invalidate through parent links (`AnimationTreeNode.ParentLayer`, `AnimationBlendLayer.ParentNode`); do not add change events.
- Nodes have no name; derive any label from the node type.
- One reused internal `AnimationContext` accumulates the whole tree; nested layer weights multiply downward.
- `AnimationController.CurrentTree` is the live tree (the fade blend while crossing); `PendingTree` is where playback settles. Compare against `PendingTree` when asking whether something is already playing, or a per-frame `Crossfade` restarts the blend.

## Viewer

- Effects must stay Shader Model 3.0 (`vs_3_0`/`ps_3_0`).
- Linearize sRGB base-color and emissive textures only; normal, metallic-roughness and occlusion stay linear. Shaders output linear HDR — ACES tone mapping and gamma belong to the post pass.
- Debug views bypass tone mapping, so their brightness is not representative.
- IBL uses cubemaps; equirectangular sampling shows a reflection seam.
- PBR variants come from one macro-driven `Pbr.fx`; asset names encode the sorted define list and are cached by feature bitmask. Declare texture samplers with `sampler_state` in the effect.
- MGCB does not prune stale `.xnb`; delete `Content/bin`, `Content/obj` and the output `Content` folder after renaming effect outputs.
- Myra UI: edit `.xmmp`, regenerate with `myra-export`, never hand-edit `*.Generated.cs`.
- Winding is normalized by the loader from the node determinant.
- Validation against Khronos sample assets is qualitative, not pixel-exact.
- Keep the viewer runnable and packable as the `drm-viewer` tool.

## Samples

- Samples reference the library project and must compile and run against the current API.
- `Samples/Character` layers actions as upper-body layers over the run/idle legs so they work while moving; a jump cancels an action. The upper body is the `mixamorig:Spine` subtree (spine, arms, hands, head) and the lower body is its complement. Do not anchor the upper body on the hips: their subtree contains the spine, so it covers nearly the whole rig. `Scene` owns scene state behind a `Draw(Renderer)` entry point and `Renderer` stays scene-agnostic.
- `Samples/Shared/CommandLineOptions.cs` and `ScreenshotWriter.cs` are link-included. `--screenshot`, `--frame`, `--yaw`, `--pitch`, `--distance` and `--help` exist for automated capture and stay undocumented publicly.
- Regenerate doc screenshots with the samples, e.g.
  `dotnet run --project Samples/Character -- --screenshot docfx/articles/images/samples-character.png --frame 12`
- The viewer captures use the Character sample's models so the images stay reproducible:
  `dotnet run --project DigitalRiseModel.Viewer -- Samples/Character/Content/sword.gltf --screenshot docfx/articles/images/viewer-shaded.png`,
  the same with `--debug-view normal` for `viewer-normal-debug.png`, and
  `Samples/Character/Content/mixamo.gltf` for `viewer-animation.png`.
- `viewer-shaded.png` and `viewer-normal-debug.png` use Khronos `BoomBox.glb` instead, because
  it is the only capture that exercises normal, metallic-roughness and occlusion maps; the
  sample models carry base color only. BoomBox is CC0-1.0 and too large to vendor, so capture it
  from a checkout of `glTF-Sample-Assets`, e.g.
  `dotnet run --project DigitalRiseModel.Viewer -- <glTF-Sample-Assets>/Models/BoomBox/glTF-Binary/BoomBox.glb --screenshot docfx/articles/images/viewer-shaded.png`

## Tests

- xUnit, one `<Type>Tests` class per type, names `MethodName_Scenario_ExpectedResult`.
- No `GraphicsDevice`, window or GPU; test data-side behavior only.
- Compare geometry component-wise with an explicit tolerance.
- Deterministic, offline, culture-independent.
- Prefer tiny generated fixtures over binaries, and simple fakes over a mocking framework.

## Build and docs

- `dotnet build` must be warning-free (both projects treat warnings as errors) and `dotnet test` must pass.
- Never commit `bin/`, `obj/`, `TestResults/`, `docfx/_site/` or IDE caches.
- Delete `docfx/api` after removing public types; DocFX does not prune stale YAML.
- Public API or behavior changes need matching XML docs and a README or DocFX update. Mark unshipped features as planned, not shipped.
- Keep the README `Code Metrics` table and the counts below it current. Areas are `Library` = `DigitalRiseModel/`, `Unit tests` = `DigitalRiseModel.Tests/`, `Viewer` = `DigitalRiseModel.Viewer/`, `Samples` = `Samples/`, counting only `*.cs` outside `bin/`/`obj/`:
  - Files: the files. Lines: all lines; a trailing newline does not count.
  - Code: not blank and not comment-only (`//` and `/* */`); a line with trailing code counts.
  - Size: UTF-8 bytes with `\r\n` normalized to `\n`, in KB to one decimal.
  - Public types: distinct public class/struct/enum/interface names, collapsing `partial`.
  - Tests: the `dotnet test` pass count.

## Done

- Build warning-free, tests pass, `dotnet format --verify-no-changes` clean.
- Public API has XML docs and tests; no upstream source copied.
- No new dependencies or engine backends.
- Samples, docs and the metrics table reflect reality.
- The diff contains only task-relevant changes.

## When in doubt

Ask before changing public API shape, on-disk formats, dependencies or repository layout. Prefer small, reversible, well-tested changes.
