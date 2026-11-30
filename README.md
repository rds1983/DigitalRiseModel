[![NuGet](https://img.shields.io/nuget/v/DigitalRiseModel.MonoGame.svg)](https://www.nuget.org/packages/DigitalRiseModel.MonoGame/)
[![Build & Publish Beta](https://github.com/rds1983/DigitalRiseModel/actions/workflows/build-and-publish-beta.yml/badge.svg)](https://github.com/rds1983/DigitalRiseModel/actions/workflows/ci.yml)
[![Chat](https://img.shields.io/discord/628186029488340992.svg)](https://discord.gg/ZeHxhCY)


# DigitalRiseModel.MonoGame

Data-only 3D model library for **MonoGame** on **.NET 8**. Provides XNA-shaped `DrModel`, `DrModelBone`, `DrModelMesh`, `DrModelMeshPart`, materials, skins, animation clips and model instances. It does not render; draw calls belong to your renderer.

## Overview

Features:

- **XNA-shaped model types** — `DrModel`, `DrModelBone`, `DrModelMesh`, `DrModelMeshPart` backed by MonoGame's own math and buffer types.
- **glTF 2.0 loading** — scenes, meshes, materials, skins and animations through `AssetManager.LoadDrModel`.
- **Metallic-roughness materials** — base color, metallic-roughness, normal, occlusion and emissive maps, plus `KHR_materials_emissive_strength`, `KHR_texture_transform` and `KHR_materials_unlit`.
- **Skinning** — joints, inverse bind matrices and per-instance skinning transforms.
- **Animation** — clips, channels and keyframes with step, linear and cubic-spline interpolation.
- **Instancing** — independent poses per `DrModelInstance` over shared model data.
- **Mesh primitives** — plane, box, sphere, cylinder, cone, capsule and torus, with solid and wireframe variants.
- **Cached bounds** — per-part, per-mesh and per-instance bounding spheres.
- **Viewer** — a PBR glTF viewer with IBL, HDR, ACES tone mapping and FXAA.

## Installation

https://www.nuget.org/packages/DigitalRiseModel.MonoGame/

## Documentation

Full documentation, including API reference, is published at **https://rds1983.github.io/DigitalRiseModel/**.

## Code Metrics

| Area | Files | Lines | Code | Size |
| --- | ---: | ---: | ---: | ---: |
| Library | 42 | 6,830 | 4,318 | 194.1 KB |
| Unit tests | 21 | 5,095 | 4,040 | 141.5 KB |
| Viewer | 20 | 3,173 | 2,523 | 84.7 KB |
| Samples | 17 | 2,823 | 1,892 | 77.5 KB |
| **Total** | **100** | **17,921** | **12,773** | **497.8 KB** |

27 public types, 375 tests.

## License

MIT. See [LICENSE](LICENSE).
