# AGENTS.md

Instructions for AI coding agents and human contributors working on **DigitalRiseModel.MonoGame**.

## What this project is

DigitalRiseModel.MonoGame is a 3D model library for **MonoGame** on .NET 8 / C# 12. It provides `Dr`-prefixed counterparts to the XNA 4.0 Graphics model classes — `DrModel`, `DrModelMesh`, `DrModelMeshPart`, `DrModelBone` and their collections — using MonoGame's own `Microsoft.Xna.Framework` types.

The project is an independent implementation. It mirrors the documented XNA API shape for familiarity, but it is not a port of MonoGame, XNA or DigitalRiseModel/DigitalRune source code.

## Repository layout

```text
DigitalRiseModel.MonoGame.sln              # solution root
DigitalRiseModel/
  DigitalRiseModel.MonoGame.csproj         # library project
  *.cs                                     # root model types at the project root
  Gltf/                                    # DigitalRiseModel.Gltf (internal loader)
  Vertices/                                # DigitalRiseModel.Vertices (VertexSkinned)
  Animation/                               # DigitalRiseModel.Animation (clips, channels, samplers)
DigitalRiseModel.Tests/                    # xUnit test project
DigitalRiseModel.Viewer/                   # MonoGame glTF viewer and drm-viewer tool
Samples/
  PrimitivesDemo/                          # MeshPrimitives showcase
  Character/                               # animated character movement sample
docfx/                                     # DocFX config and articles
Directory.Packages.props                   # central package versions
README.md
AGENTS.md
LICENSE
```

- Namespace root: `DigitalRiseModel`.
- Model types use the `DigitalRiseModel` namespace. Library source files live directly in the project root; do not add a `code/` or `Graphics/` source subfolder.
- glTF-specific types use the `DigitalRiseModel.Gltf` namespace and live under `Gltf/`.
- Animation types use the `DigitalRiseModel.Animation` namespace and live under `Animation/`.
- One public type per file, file name matches the type name.
- Test sources live directly in `DigitalRiseModel.Tests/` and use the `DigitalRiseModel.Tests` namespace.

## Golden rules

1. **Data only.** Model classes must not expose `Draw`, `Effect`, shader, render-state or renderer-callback APIs. `GltfLoader` may create vertex/index buffers using a caller-supplied `GraphicsDevice`, but it must not issue draw calls. Rendering is the developer's responsibility.
2. **MonoGame data types only.** Use MonoGame data types such as `VertexBuffer`, `IndexBuffer`, `Matrix` and `BoundingSphere`. Do not add Stride, SharpDX, Silk.NET, OpenGL, Vulkan, SDL or custom engine abstractions.
3. **Mirror XNA behavior, not source.** The public API shape follows the XNA Game Studio 4.0 model classes. Do not copy, port or transliterate source, comments or internal designs from MonoGame, XNA, DigitalRiseModel or DigitalRune. Write the implementation independently and keep it simple.
4. **Keep dependencies minimal.** Package versions are centralized in `Directory.Packages.props`; do not put versions in individual project files. The library compiles against MonoGame `3.8.1.303` — the oldest supported release — and references it with `PrivateAssets="All"` so consumers can use any MonoGame backend and version. Applications (viewer, samples, tests) use the latest MonoGame `3.8.6.1`. The library's other package dependencies are Khronos `glTF2Loader` (2.0.0) and `XNAssets.MonoGame` (0.8.9). Tests may use xUnit and the test SDK. Ask before adding another package or changing a platform dependency.
5. **Public API is a contract.** Document it, test it, and avoid breaking it. Add `[Obsolete]` with guidance before removing or changing a public member.
6. **Respect scope.** Make the smallest change that solves the task. Do not refactor unrelated code or reformat whole files.

## Build and test

```bash
dotnet restore DigitalRiseModel.MonoGame.sln
dotnet build DigitalRiseModel.MonoGame.sln -c Debug
dotnet test DigitalRiseModel.MonoGame.sln
```

Documentation:

```bash
dotnet tool restore
dotnet docfx metadata docfx/docfx.json
dotnet docfx build docfx/docfx.json
```

Delete `docfx/api` before regenerating metadata after removing public types; DocFX does not prune stale API YAML files.

Useful variants:

```bash
dotnet test --filter "FullyQualifiedName~DrModelTests"
dotnet build -c Release
dotnet format DigitalRiseModel.MonoGame.sln --verify-no-changes
```

Rules:

- The build must produce **zero warnings**. Both projects treat warnings as errors.
- All tests must pass before a task is considered complete.
- Never commit `bin/`, `obj/`, `TestResults/`, `docfx/_site/`, `.vs/` or IDE caches.

## Project and language conventions

- Target framework: `net8.0` everywhere (library, tests, samples).
- `LangVersion` 12, `Nullable` enabled, implicit usings enabled, nullable reference types annotated correctly.
- File-scoped namespaces; tab indentation; braces on their own lines.
- Use `var` when the type is obvious from the right-hand side; otherwise name the type.
- Private fields: `_camelCase`. Constants: `PascalCase`. Interfaces: `I` prefix. Async methods: `Async` suffix and accept a `CancellationToken` when cancellable work is involved.
- Use MonoGame math types (`Vector2/3/4`, `Matrix`, `Quaternion`, `BoundingSphere`, `BoundingBox`) in the public API. Do not introduce a parallel math API or `System.Numerics` equivalents in MonoGame-facing types.
- Argument validation: `ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative`, and similar BCL helpers. Validate public entry points; trust internal callers.
- Malformed asset data: throw `InvalidDataException` (or a derived, documented exception) with file offset/context. Do not silently skip bad data unless the caller opted in.
- Disposal: `DrModelMeshPart.Dispose` disposes its assigned `VertexBuffer` and `IndexBuffer`; `DrModelMesh.Dispose` disposes its parts. `Dispose` must be idempotent and clear owned references. Do not dispose resources the model type does not own.
- No `async void`, no blocking `.Result`/`.Wait()`, no `Thread.Sleep` in library code.
- Avoid `#region`; regions hide structure. Avoid static mutable state.

## API design guidelines

- Keep the `Dr` prefix on model types. Do not shadow or replace MonoGame's `Model`, `ModelMesh` or `ModelMeshPart`.
- Model types are plain data. Do not add rendering members, effects, graphics-device references or callbacks that issue draw calls.
- `DrModel.Bones`, `DrModel.Meshes`, `DrModelBone.Children` and `DrModelMesh.MeshParts` are arrays; do not add wrapper collection types or collection-change tracking. Array setters clear old back-references and assign the new ones: `Children` updates `Parent`, and `MeshParts` updates `Mesh`.
- `DrModelBone.Mesh` and `DrModelMesh.ParentBone` are two sides of the same link. The `Mesh` setter must update `ParentBone`; the `ParentBone` setter is internal so callers cannot break the invariant.
- Store only references and ranges needed by a consumer: vertex/index buffers, primitive counts and offsets. `DrMaterial` describes material data, but effects and draw calls belong to the caller's renderer.
- Cache `DrModelMesh.BoundingSphere` and invalidate it when `MeshParts` changes or a part's `BoundingSphere` changes. Do not expose a public invalidation method without a concrete need.
- `DrModel` is constructed from a non-null root bone. Its constructor traverses the hierarchy, collects bones and `DrModelBone.Mesh` references, and assigns sequential bone indices by default (`autoAssignIndices: true`).
- `DrModelInstance` wraps a `DrModel` and owns a per-instance local pose, accessed with `GetLocalTransform(int boneIndex)` and `SetLocalTransform(int boneIndex, Matrix matrix)`. The setter marks absolute transforms, skin transforms and the bounding sphere dirty. Each derived value recalculates lazily on its next query; skin and bounding-sphere queries first ensure absolute transforms are current. `BoundingSphere` transforms static mesh bounds by their parent bone's absolute transform and merges them; skinned meshes use the first joint transform of their skin so the bounds follow the orientation and scale applied by skinning. `GetSkinTransforms(int skinIndex)` returns the cached per-skin `Matrix[]`. The constructor copies the model's current local transforms and collects skins from the mesh parts. Do not put animation playback or sampling APIs on it.
- `DrModelMeshPart` carries `DrMaterial` and `DrSkin` references. `DrMaterial` mirrors glTF metallic-roughness data and exposes `EmissiveStrength` from `KHR_materials_emissive_strength` and `Unlit` from `KHR_materials_unlit`. `DrSkin.Index` is its index in the source skin collection; `DrSkin.Joints` is a `DrSkinJoint[]`, each pairing a `DrModelBone` with its inverse bind matrix; `DrSkin.Skeleton` is the optional skeleton root.
- `GltfLoader` is internal. Public glTF loading is `AssetManager.LoadDrModel(device, path)`, which must use `AssetManager.UseLoader` so buffers and textures resolve recursively relative to the model asset. Do not expose `GltfLoader` publicly.
- `GltfLoader` uses Khronos `glTF2Loader` for parsing only. Decode accessors and create buffers in this repository; do not add a second glTF parser.
- `GltfLoader` is `partial`. Keep animation conversion in `GltfLoader.Animation.cs`; do not put it back in the main loader file.
- `DrModel.Animations` maps clip names to `AnimationClip`. Each `AnimationChannel` references a bone by `BoneIndex` and stores full `SrtTransform` poses in `AnimationChannelKeyframe` values; keep `TimeSpan` times and per-path interpolation modes. glTF TRS tracks are resampled at the union of their key times. Animation data is keyframes only: do not add sampling, blending, playback or bone-mutation APIs to the model classes. Clip duration is the maximum keyframe time; duplicate names get `_1`, `_2`, suffixes. Morph target weight animation is out of scope.
- `AnimationChannel.Sample(TimeSpan)` owns keyframe lookup and pose interpolation; the controller only advances time and applies poses. `AnimationController` owns single-clip playback for a `DrModelInstance`: `Play(name)` looks up `DrModel.Animations`, `Update(TimeSpan)` samples channels and writes local transforms, and `Stop` restores the bind pose. `Crossfade(name, duration, flags)` blends the current pose into the new clip over the duration, keeping the outgoing clip advancing and letting both be sampled independently; the outgoing clip keeps the flags it was playing under (`_fadeFromFlags`), so its loop/reverse behaviour is unaffected by the incoming clip's flags. Passing the playing clip is a no-op, and a non-positive duration falls back to `Play`. `Play` and `Stop` cancel an in-progress blend. Playback mode lives in the `[Flags] enum AnimationFlags` (`None`, `Loop`, `PlayBackwards`), passed to `Play`/`Crossfade` and exposed as `AnimationController.Flags`; there are no separate `Loop`/`PlayBackwards` properties, and `None` (play once, forwards) is the default. Treat `CubicSpline` channels as linear between their baked keyframes. `BlendedAnimationClip` and `IAnimationClip` are gone; animation is an evaluated tree. `AnimationTreeNode` is the abstract base (`Duration`, an internal `Evaluate(TimeSpan, AnimationContext)`, `ParentLayer`, and a protected `Invalidate`), with `AnimationClipNode` (leaf wrapping one `AnimationClip`) and `AnimationBlendNode` (the branch). Nodes carry no name: a caller that wants a label derives it from the node type. Ownership is by parent links, not events: `AnimationTreeNode.ParentLayer` and `AnimationBlendLayer.ParentNode` are set on add and cleared on remove, and `AnimationBlendNode.Invalidate` marks itself stale then calls `base.Invalidate()` up the chain, so any change below the root invalidates every enclosing blend's cached `Duration`. A node and a layer each belong to one owner (adding to a second throws). `AnimationBlendNode` exposes no layer collection: use `LayersCount`, `GetLayer(int)`, `AddLayer(AnimationBlendLayer)`, `RemoveLayer(int)` and `RemoveAllLayers()`. `AnimationClipNode` also carries `TimeOffset` and `Flags`, so a single clip can be shifted, looped or reversed without wrapping it in a one-layer blend; `AnimationTimeMap.Map` is the shared helper both it and `AnimationBlendLayer.MapTime` use for offset/reverse/loop/clamp. `IAnimationPoseWriter.Write(boneIndex, SrtTransform)` is gone: the internal `AnimationContext` is the single receiver, accumulating a `Frame` per blend level (`BeginBlend`/`EndBlend`) and applying a layer's filter and weight via `BeginLayer`/`EndLayer`, then writing the finished pose with `ApplyTo(DrModelInstance)`. The controller reuses one context, calling `Reset()` before each evaluation. `AnimationBlendLayer` holds an `AnimationTreeNode` (constructor, or an `AnimationClip` that it wraps in an `AnimationClipNode`) plus `Weight` (non-negative, defaults to 1), `TimeOffset`, an optional bone filter and `Flags`; the filter is a private `HashSet<int>?` exposed only through `HasBoneFilter`, `IsInBoneFilter(int)` (throws when there is no filter), `AddToBoneFilter(int)` and `ClearBoneFilter()`. It invalidates its owning blend through the parent link. `AnimationBlendNode.Evaluate` walks layers in order, mapping the time through `AnimationBlendLayer.MapTime` (offset, `PlayBackwards`, `Loop`), skipping layers whose weight is zero or whose filter excludes the bone, and averaging same-bone poses by weight (`SrtTransform.Interpolate`, rotation slerps); `Duration` is `max(TimeOffset + Node.Duration)`. Trees are evaluated live every frame, so nothing is cached or invalidated. `AnimationController` plays an `AnimationTreeNode` (`Play`/`Crossfade` overloads take a tree, a clip, or a clip name, `CurrentTree`), owning time, looping, reverse and crossfade. `Crossfade` builds a two-layer `AnimationBlendNode` (outgoing fading out, incoming fading in) and makes it `_currentTree` while the blend runs, keeping the incoming tree in `_newTree`; `EndCrossfade` switches `_currentTree` to `_newTree`. `CurrentTree` is therefore the blend node during a fade and the settled clip afterwards, while `PendingTree` (`_newTree ?? _currentTree`) always reports what playback settles on — compare against `PendingTree` when deciding whether the desired animation is already playing, or a per-frame `Crossfade` call will restart the blend. `Duration` reads `PendingTree`. `ClearCrossfade` (used by `Play`/`Stop`) discards a pending blend without switching.
- `SrtTransform.Interpolate` owns pose interpolation: `Step` holds the start component; `Linear` and `CubicSpline` interpolate (rotation uses slerp). `SrtTransform.ToMatrix` composes `scale * rotation * translation`. Do not duplicate interpolation or TRS-to-matrix logic in animation code.
- Textures are loaded through XNAssets (`AssetManager.LoadTexture2D`). External images use the recursive model manager; embedded glTF images use an in-memory `IAssetAccessor`. Assign the result to `DrTextureInfo.Texture`. `DrTextureInfo.TextureTransform` carries `KHR_texture_transform`; the loader reads offset/rotation/scale and the extension's `texCoord` override, and the PBR shader applies the transform per texture. `DrTextureInfo.Sampler` carries glTF wrap/filter settings; the shader applies repeat/clamp/mirror wrapping and approximates nearest filtering with texel-center sampling.
- `ModelLoadFlags.None` creates `BufferUsage.WriteOnly` buffers. `ModelLoadFlags.ReadableBuffers` creates `BufferUsage.None` buffers so tests and debug tools can call `GetData`. `ModelLoadFlags.KeepSourceGeometry` fills `DrModelMeshPart.SourceIndices` and `SourceVertices`; those properties stay null otherwise. `ModelLoadFlags.EnsureUVs` adds a zero `TEXCOORD_0` channel when missing; `ModelLoadFlags.EnsureUV1` does the same for `TEXCOORD_1`. `ModelLoadFlags.IgnoreExternalTextures` (16) skips images referenced by external URI, `ModelLoadFlags.IgnoreEmbeddedTextures` (32) skips buffer-view and `data:` images, and `ModelLoadFlags.IgnoreTextures` is both combined; a skipped texture leaves `DrTextureInfo.Texture` null. Include the flags in the `AssetManager` cache key.
- `GltfLoader.Load(path)` is the internal data-only path: it fills vertex declarations, counts, bounds, materials, skins and animations but leaves `VertexBuffer`/`IndexBuffer` null. Use it only for tests and inspection.
- glTF fixtures live in `DigitalRiseModel.Tests/TestData` and are copied to the test output. Keep them tiny and offline; do not add external binary dependencies.
- Preserve XNA semantics for `CopyBoneTransformsTo`, `CopyBoneTransformsFrom` and `CopyAbsoluteBoneTransformsTo`. Parent bones must appear before their children; document and enforce this.
- Every public type and member gets XML documentation. Explain units, coordinate conventions and handedness when relevant.
- Document vertex layouts, index formats and texture formats explicitly. No implicit conventions.
- Keep constructors and methods deterministic. Sorting, hashing and deduplication must produce stable results across runs.

## Viewer shader pipeline notes

- The DesktopGL effect compiler accepts Shader Model 3.0 profiles (`vs_3_0` / `ps_3_0`). SM 4-only intrinsics fail to compile, so keep effect code within SM 3.0.
- Color handling: base color and emissive textures are sRGB and are linearized in the shader. Normal, metallic-roughness and occlusion textures stay linear. Rendering is HDR/linear; exposure, ACES tone mapping and gamma are applied only by the post-process pass, so material shaders must not apply gamma again.
- Debug views bypass tone mapping, so their brightness is not representative of shaded output.
- Validation against the Khronos glTF Sample Assets is qualitative, not pixel-exact, because the viewer uses a fixed three-point studio rig and a procedural cubemap environment instead of a bundled HDR studio environment, and camera framing, exposure and background are not matched to the reference screenshots. Compare channel by channel using `--screenshot` plus `--debug-view`.
- Current results: `BoomBox`, `MetalRoughSpheres` and `FlightHelmet` pass. `DamagedHelmet` passes except that its tangent-space normal map is skipped because the asset has no `TANGENT` attributes. `EmissiveStrengthTest`, `TextureTransformTest`, `UnlitTest` and `TextureSettingsTest` pass; the clearcoat rows of `TextureTransformMultiTest` stay dark because clearcoat is unsupported. A close-up reflection seam was fixed by switching IBL from equirectangular to cubemaps, so do not reintroduce equirectangular sampling.

## Testing conventions

- Framework: xUnit. One test class per production type, named `<Type>Tests`.
- Test names: `MethodName_Scenario_ExpectedResult`, e.g. `CopyAbsoluteBoneTransformsTo_ParentAfterChild_ThrowsInvalidOperationException`.
- Cover edge cases: null arguments, missing names, duplicate children, hierarchy cycles and undersized transform arrays.
- Tests must not require a `GraphicsDevice`, window or GPU. Test data-side behavior only.
- Use precise assertions for geometry: compare vectors and matrices component-wise with an explicit tolerance, not exact float equality, except where values are exactly representable.
- Tests must be deterministic, offline, and independent of machine culture (use `CultureInfo.InvariantCulture` in formatting tests).
- Prefer small inline test assets or tiny generated data over large binaries. If a binary fixture is necessary, keep it under a few kilobytes and document its origin.
- Do not use a mocking framework unless a seam genuinely requires it; prefer simple fakes.

## Serialization rules

- Any native container format is versioned. A reader must accept older versions when possible and reject newer incompatible ones with an actionable error.
- Never reorder or reinterpret existing fields without a version bump.
- Validate counts and lengths before allocating. Reject negative/overflowing sizes.
- Add round-trip tests (write → read → compare) for every format change.

## Performance rules

- Hot paths (vertex processing, animation sampling) should not allocate per element. Use `Span<T>`/`stackalloc` for small scratch buffers.
- Do not add `Task`/`async` to CPU-bound geometry algorithms.
- Optimize only with a benchmark or profile in hand; correctness and clarity come first.
- Keep memory ownership explicit (who owns the buffer, who may mutate it).

## Samples and documentation

- Samples live under `Samples/` and are separate runnable MonoGame projects that reference the library project.
- `Samples/PrimitivesDemo` builds a scene from `MeshPrimitives` with no asset files.
- `Samples/Character` shows animated character movement: WASD over a field built with `MeshPrimitives.CreatePlaneLines`, Space to jump along a simple gravity arc using the model's `JumpStart` and `JumpEnd` clips, a left click to slash with the drawn sword using `SlashGreatSword`, mouse turning and a chase camera. The slash is layered over locomotion with an animation tree: because the slash clip animates the whole body, it is the upper-body layer (everything except hips and legs) and the run or greatsword idle loops underneath it as the lower-body layer, so the character can slash while running, start running mid-swing or settle to idle; the sample re-seeks the blended time so switching base does not restart the swing, and ends the slash at the slash clip's own duration rather than the longer idle-base duration. Drawing and sheathing are layered the same way (`DrawGreatSword` upper body over the run or idle legs; the sheath is the same clip with `PlayBackwards` on the action layer, so the sword stays in hand until two thirds through), so the character can draw or sheathe while running. All three actions share one `ActionBlend` (run and idle variants plus the action's own duration) and one `_action` state, which a jump cancels while settling the weapon state from `Scene.SwordInHand`. A separate static sword model (`Content/sword.gltf`) is attached to the `mixamorig:Spine2` bone: the mount is defined once in bind-pose character space and re-expressed each frame as `Matrix.Invert(spineAtBind) * spineNow`, so the prop follows the pose without skinning or per-clip code. Keep its `Scene` holding field, character and sword state with a `Draw(Renderer)` entry point, and its `Renderer` scene-agnostic like the viewer's, driven by `BeginFrame`/`EndFrame`. The renderer picks `SkinnedEffect` when bone matrices are supplied and `BasicEffect` otherwise, and throws if a skinned part is drawn without them; the `BasicEffect` path enables lighting when the part has normals and applies the base color texture when the material has one, which is what draws the field and the sword. It uses Myra `ControlsPanel` and stats panels, plus a `TreePanel` that shows the live animation tree (built in code with a `TreeView`, since MyraPad cannot create one): one row per node with its name above a progress bar (each row is a `VerticalStackPanel`), rebuilt when the tree reference changes and pointed at `AnimationController.CurrentTree` (so a crossfade shows as the blend of outgoing and incoming layers), and it starts with the mouse locked so the camera responds immediately.
- `DigitalRiseModel.Viewer` takes one glTF/GLB path argument and renders with stock effects. Its executable/assembly name is `drm-viewer`; it is also packaged as the `drm-viewer` tool (`PackAsTool`, `ToolCommandName=drm-viewer`). Keep it runnable and packable with the current public API.
- Keep low-level 3D rendering in `DigitalRiseModel.Viewer/Graphics/Renderer.cs`: effects, device state, lighting, draw calls and counters. The renderer owns reusable `BasicEffect` and `SkinnedEffect` instances and selects one per `DrModelMeshPart` based on whether `Skin` is null. `ViewerGame` owns model loading, the `DrModelInstance`/`AnimationController`, camera input, bounds and Myra UI. The animation panel appears only for animated models, auto-plays the first clip and provides clip selection, play/pause/stop, seek, loop, reverse-playback and speed controls. A bottom-right graphics panel exposes FXAA, bloom and exposure, initialized from the matching command-line arguments. Camera orbit and zoom are ignored while `Desktop.IsMouseOverGUI` is true. The renderer draws from the instance's current pose and recomputes skinned bone transforms every frame.
- glTF winding is normalized by the loader using the node global-transform determinant (`positive` = glTF CCW, `negative` = glTF CW). The viewer then uses `CullCounterClockwise`, or `CullNone` for double-sided materials.
- The viewer UI is Myra. Edit the `.xmmp` sources in `DigitalRiseModel.Viewer/UI` and regenerate with `myra-export`. Only the `*.Generated.cs` file is overwritten; keep custom behavior in the companion `.cs` file and do not hand-edit generated files. `ControlsPanel` shows camera and exit hints; `AnimationPanel` provides clip selection, playback buttons, time and speed sliders and loop/reverse toggles. `ViewerGame` hosts both on a Myra `Desktop`.
- The viewer uses Myra `1.6.8` in addition to the library dependencies.
- Custom shader content is built through `DigitalRiseModel.Viewer/Content/Content.mgcb`; `dotnet-mgcb` is pinned in `.config/dotnet-tools.json`. Put shader sources under `Content/Shaders` and register them in `Content.mgcb`. The main viewer always uses the PBR path. PBR variants are compiled from one macro-driven `Pbr.fx` using EffectProcessor `Defines` (`HAS_NORMAL`, `HAS_TANGENT`, `HAS_COLOR`, `SKINNED`). Effect asset names encode the sorted define list (`Pbr`, `Pbr_HAS_NORMAL`, `Pbr_HAS_COLOR_HAS_NORMAL_HAS_TANGENT_SKINNED`, ...); the renderer selects them from a feature bitmask, loads each variant on first use and caches it, with no variant enum. `UNLIT` variants bypass direct and image-based lighting and output base color through the same HDR/post-process path. MGCB does not prune stale `.xnb` files, so delete `Content/bin`, `Content/obj` and the output `Content` folder after renaming effect outputs. Lighting lives in `Graphics/Lighting`: `LightSet` holds a fixed three-point studio rig, and `PbrEffect.SetLights` packs up to four directional lights into shader constants. `IblResources` deterministically generates cubemap irradiance and prefiltered specular maps plus a BRDF LUT at startup from a procedural studio environment; the PBR shader combines them with the direct lights. Cubemaps avoid the equirectangular reflection seam. `ModelLoadFlags.EnsureUVs | ModelLoadFlags.EnsureUV1` guarantees UV0/UV1; the shader selects the UV set per texture. Opaque and mask parts draw first, sorted front-to-back; blended parts are sorted back-to-front. Static parts are frustum-culled; skinned parts are always drawn because animated bounds can exceed the bind pose. Render items are pooled and per-part effect selection is cached to avoid per-frame allocations and vertex-declaration scans. Declare PBR texture samplers with `sampler_state` in the effect; do not hardcode sampler slots in the renderer. Materials that use `KHR_texture_transform` or custom samplers select a `TEXTURE_SETTINGS` shader variant, compiling the transform/sampler path only where needed. This doubles the PBR variant set and lengthens content builds. Shared PBR material/lighting code lives in `PbrCommon.fxh`; keep only vertex, skinning and normal-map differences in the `.fx` files. The PBR shader writes linear HDR values into a `HalfVector4` scene target; `PostProcessor` resolves it with exposure, ACES tone mapping and gamma output. Optional HDR bloom uses half-resolution bright-pass and separable blur targets, controlled by `ShaderSettings.BloomIntensity` / `--bloom`. Optional FXAA (`ShaderSettings.EnableFxaa`, enabled by default; `--no-fxaa` disables it) resolves the LDR composite to the back buffer and is skipped for debug views. Without FXAA the composite writes directly to the back buffer, avoiding an extra full-screen copy pass. A top-right Myra stats panel shows smoothed FPS, frame time, draw calls (including post-processing) and triangles. A shared `RenderStatistics` instance is reset each frame and updated by both `Renderer` and `PostProcessor`. `ShaderSettings` carries exposure and the debug view; `--debug-view`/`F3` select base color, metallic, roughness, normal, occlusion, emissive, diffuse, specular, IBL diffuse or IBL specular output, and `--exposure` scales HDR output before tone mapping. `--screenshot <file>` captures a frame and exits for visual validation.
- Samples must compile and run with the current API; update them when the API changes.
- `Samples/Shared/CommandLineOptions.cs` and `ScreenshotWriter.cs` are link-included by the sample projects. Both samples accept `--screenshot <file>`, `--frame <n>`, `--yaw <radians>`, `--pitch <radians>`, `--distance <scale>` and `--help`; the camera options only set the initial view. These flags exist for automated capture and are deliberately undocumented in the public docs.
- To regenerate the documentation screenshots in `docfx/articles/images`, run the sample with `--screenshot`. For example:
  `dotnet run --project Samples/PrimitivesDemo -- --screenshot docfx/articles/images/samples-primitives.png --yaw 0.35 --pitch 0.85 --distance 1.0`
  and `dotnet run --project Samples/Character -- --screenshot docfx/articles/images/samples-character.png --frame 12`.
- Public API changes require matching XML docs and, when user-visible behavior changes, a README or DocFX update.
- Keep README claims honest: mark unimplemented features as planned, not shipped.

## Definition of done

Before finishing a task, confirm:

- [ ] `dotnet build DigitalRiseModel.MonoGame.sln` succeeds with zero warnings.
- [ ] `dotnet test DigitalRiseModel.MonoGame.sln` passes.
- [ ] New or changed public API has XML documentation and tests.
- [ ] The change stays MonoGame-native and does not copy upstream source.
- [ ] No unnecessary dependencies or engine backends were added.
- [ ] Samples and docs still reflect reality.
- [ ] The diff contains only changes relevant to the task.

## When in doubt

Ask before making a decision that affects public API shape, the on-disk format, project dependencies or the repository layout. Small, reversible, well-tested changes are always preferred.
