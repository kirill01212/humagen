# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-19

First public release as Humagen (`com.papanov.humagen`), dual-licensed: GPL-3.0-only with an additional permission for Unity and platform components, and a commercial license for closed-source projects.

### Added
- Runtime generator: measured bodies (height, BMI, muscle, frame, shoulder width, body blend), 60-parameter face with native solver, four hairstyles, skin, eye and eyebrow detail.
- Procedural clothing cut and relaxed on each body: everyday wear, field uniform, plate carrier, thermal base layer, wetsuit, life vest, cap and shoes, with a permanent knit base layer.
- Staged background fitting (`BeginFit` / `Step` / `Take`) that keeps the previous character visible.
- Edit Mode window (*Window > Humagen*) with undo/redo, random characters and JSON presets.
- Unity Humanoid avatars, prefab export and optional FBX export (`com.unity.formats.fbx`).
- Built-in and Universal Render Pipeline shading with scene lights, shadows and probes.
- Demo studio scene with four editable characters, camera framings and drag-to-rotate; stacked layout for portrait windows.
- WebGL support: the face solver is compiled to WebAssembly (`Plugins/WebGL`), fitting runs inline without threads, shaders target 3.5.
- C++ source of the native face solver in `Native~` with build instructions.
- EditMode tests.
