# drm-viewer

A MonoGame window viewer for glTF and GLB models, part of the
[DigitalRiseModel](https://github.com/rds1983/DigitalRiseModel) library.

It renders metallic-roughness PBR materials with image-based lighting, HDR,
ACES tone mapping and FXAA, and exposes debug views for the individual PBR
channels.

## Install

```bash
dotnet tool install --global drm-viewer
```

To update an existing install to the latest published version:

```bash
dotnet tool update --global drm-viewer
```

## Run

```bash
drm-viewer path/to/model.glb
```

Command-line options:

- `--debug-view <name>` — start with a PBR debug view: `shaded`, `basecolor`, `metallic`, `roughness`, `normal`, `occlusion`, `emissive`, `diffuse`, `specular`, `ibldiffuse` or `iblspecular`.
- `--gamma <value>` — set the gamma exponent applied to the resolved output; the default is `2.2`.
- `--no-tonemap` — skip the ACES tone-mapping curve and output the raw linear HDR values.
- `--fxaa` / `--no-fxaa` — enable or disable FXAA (enabled by default).
- `--screenshot <file>` — render a few frames, save a PNG and exit.
- `--help`, `-h` — print the usage summary and exit.

## License

MIT. See [LICENSE](https://github.com/rds1983/DigitalRiseModel/blob/master/LICENSE).
