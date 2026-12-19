# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [1.1.0] - 2026-12-19

### Changed
- Base look: underwear only. The upper body is the character's own skin, and simple dark underwear shorts with a level hem (`briefs`) replace the knit top and shorts. The Base outfit is still available in the editor window, the demo studio and as `CharacterPreset.Outfit(6)`.
- The underwear shorts (`briefs`) are a wardrobe item (`Wardrobe.Find("briefs")`, slot `Underwear`). They are drawn on the body surface, so they are part of the body mesh in every LOD, prefab and FBX export. They are worn automatically whenever no other garment covers the hips: empty outfits, JSON presets without trousers, shorts or a suit, and `Wardrobe.DressExact`.
- `CharacterPreset.Random(seed)` picks only dressed looks. Seeds that gave a dressed look in 1.0.1 give the same character; seeds that gave Base now give a dressed look.
- All other looks render exactly as in 1.0.1.

### Added
- `CharacterPreset.BaseLook`, the index of the Base look in `CharacterPreset.Looks`.
- EditMode tests for the underwear shorts, outfits without lower garments and random looks (144 tests in total).

## [1.0.1] - 2026-12-19

### Changed
- Renamed face base-shape fields `caucasian`/`asian` to `european`/`eastAsian` (`FaceSpec`, JSON presets). The three fields `european`, `african` and `eastAsian` are the shares of the three MakeHuman base face shapes and sum to 1. Values and rendered characters are unchanged. Old JSON keys are still accepted by `CharacterPreset.FromJson`, `Build.Parse` and `FaceSpec.Load`; saved JSON always uses the new names. Presets that Unity serialized in scenes, prefabs and assets keep their values (`FormerlySerializedAs`). JSON that your own code reads with `JsonUtility.FromJson`, for example a preset nested in your own class, is not converted: load the preset with `CharacterPreset.FromJson` or rename the keys.

### Added
- `CITATION.cff` with citation metadata.
- README link to the examples page https://papanov.dev/humagen/.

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
