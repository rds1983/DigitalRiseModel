# Viewer

`DigitalRiseModel.Viewer` is a small MonoGame window viewer for glTF and GLB models. Its executable is `drm-viewer`, and it is also packaged as the `drm-viewer` .NET tool.

![The viewer showing a shaded PBR model with the controls, stats and graphics panels](images/viewer-shaded.png)

## Install and run

```bash
dotnet tool install --global drm-viewer
drm-viewer "path/to/model.glb"
```

The first non-option argument is the model to open; exactly one model path is accepted.

To update an existing install to the latest published version:

```bash
dotnet tool update --global drm-viewer
```

To run it from source instead:

```bash
dotnet run --project DigitalRiseModel.Viewer -- "path/to/model.glb"
```

The viewer loads assets through `AssetManager.LoadDrModel`, so external buffers and textures resolve relative to the model file.

## Command-line options

- `--debug-view <name>` — start with a PBR debug view: `shaded`, `basecolor`, `metallic`, `roughness`, `normal`, `occlusion`, `emissive`, `diffuse`, `specular`, `ibldiffuse` or `iblspecular`.
- `--gamma <value>` — set the gamma exponent applied to the resolved output; the default is `2.2`.
- `--no-tonemap` — skip the ACES tone-mapping curve and output the raw linear HDR values.
- `--fxaa` / `--no-fxaa` — enable or disable FXAA (enabled by default).
- `--screenshot <file>` — render a few frames, save a PNG and exit.
- `--help`, `-h` — print the usage summary and exit.

For example, to inspect the normals of a model:

```bash
drm-viewer "path/to/model.glb" --debug-view normal
```

![The normal debug view](images/viewer-normal-debug.png)

`--debug-view` and `--screenshot` are useful together for checking a model channel by channel without opening a window.

## Controls

- Left-drag: orbit the camera.
- Mouse wheel: zoom.
- Escape: exit.
- `F3`: cycle PBR debug views and update the window title.

Camera orbit and zoom are ignored while the mouse is over a UI panel.

## What you are looking at

The viewer always renders through the custom PBR path. It combines a fixed three-point studio light rig with image-based lighting generated at startup from a procedural environment, renders to an HDR scene target and resolves it with ACES tone mapping and gamma. ACES can be turned off to inspect the raw linear HDR values.

Three panels overlay the scene:

- Top left: camera and exit hints.
- Top right: smoothed FPS, frame time, draw calls (including post-processing) and triangle count.
- Bottom right: FXAA, ACES tone mapping and gamma, initialized from `--fxaa`/`--no-fxaa`, `--no-tonemap` and `--gamma`, plus two overlays. **Show bounding spheres** draws each mesh part's bounding sphere as a yellow wireframe. **Show skeleton** draws the bone hierarchy as a cyan wireframe, with a line from each bone to its parent and a marker at every joint; it is drawn over the shaded scene so bones inside the mesh stay visible. Both are useful for checking exported data against the visible geometry.

## Animation panel

The animation panel appears only when the model has animations. It selects a clip, plays/pauses/stops playback, seeks through the current clip, toggles looping and reverse playback, and adjusts playback speed.

![An animated model with the animation panel](images/viewer-animation.png)

Animated models start with their first clip selected and playing automatically.

## Supported features and limitations

Supported:

- Core metallic-roughness materials with base color, metallic-roughness, normal, occlusion and emissive maps.
- Vertex colors, alpha opaque/mask/blend, double-sided materials and skinning.
- UV0/UV1 selection and sampler wrap/filter settings.
- `KHR_materials_emissive_strength`, `KHR_texture_transform` and `KHR_materials_unlit`.

Not implemented:

- `KHR_lights_punctual`, clearcoat/sheen/transmission, Basis Universal textures, Draco compression and morph targets. Clearcoat/sheen/transmission are deferred to a separate milestone.
- Normal maps require authored `TANGENT` attributes; tangent generation is not implemented.
- Shadows and HDR environment loading are not available.
- Transparent parts are sorted per part; skinned parts are not frustum-culled.

## Related

- `Samples/PrimitivesDemo` shows the primitives without any asset files.
- `Samples/Character` shows animated character movement with a chase camera.
