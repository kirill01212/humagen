# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [1.5.0] - 2026-12-28

### Added
- Play **Curl** and **Pull-up** in Demo Studio. Pause playback, drag **Cycle** to inspect a pose and choose **Still** to return to the previous stance.
- Sample the same movements on a live figure with `PoseLateralCurl(phase)` and `PosePullUp(phase)`. Control the demo with `CharacterStudio.SetMotion`.
- Use `RefreshArms()` after posing the skeleton or `SolveSupportedArms()` for supported arms. With the Animation module, `AddAnimator` and newly exported Humanoid prefabs include an `ArmAnimatorBridge` that updates corrective shapes after animation.

### Changed
- Revised the upper torso, shoulder blades, arms, elbows and wrists. Finger transitions account for contact, and sleeves respond to the arm pose.
- Staged fitting spreads arm corrections across steps. Hand contact can run alongside garment fitting on desktop and advances in stages on single-threaded WebGL. A step can still take longer than a frame.
- Preset JSON, the Humanoid joint layout, face controls and hairstyles carry over from 1.4.0. Check the new silhouettes and sleeve fit when regenerating characters. Re-export existing prefabs to get the new shapes. Neither export format bakes the exercises into clips.

## [1.4.0] - 2026-12-24

### Added
- **54 face controls.** New optional `FaceSpec` fields in 14 groups: head shape, forehead, brows, eyes and lids, nose, cheeks, mouth and lips, chin, jaw, ears, under the chin, asymmetry, soft tissue and hair. Each accepts −1 to +1 with 0 as neutral. Together with the 32 original controls a face now has 86 controls. 40 of the new fields are sampled by `Build.Random` and `FaceSpec.Generate`; 14 are manual and stay at zero.
- **Grouped Face tab** in **Window > Humagen** and the Demo Studio: six quick controls, 14 collapsible groups, reset per control and per group, and a live preview while dragging.
- **Ten hairstyles** (`HairStyle` 4–13): `BuzzCut`, `Receding`, `SidePart`, `Pixie`, `Bob`, `LongWaves`, `CurlyShag`, `TightCoils`, `TopBun` and `TwinBraids`. All 14 styles work on any character, and the **Hair** arrows in both Face tabs cycle through them.
- **Hairline height, temple recession and crown volume** (`hairline`, `templeRecession`, `hairVolume`) for every hairstyle.
- `FaceShapeTests`, `ClassicHairTests` and `GarmentTemplateTests` (205 EditMode tests in the UPM package; 215 EditMode and 13 Authoring tests in the integration project).

### Changed
- **New face base.** All faces start from one MakeHuman HM08 morph blend, with reworked eyelids, lashes, brows, lips, nostrils, ears and jaw, and more even skin tone on the face and neck. **Saved presets load, but the same preset gives a different-looking face than in 1.3.0.**
- **`CharacterPreset.Random(seed)`, `Build.Random` and `FaceSpec.Generate` return a different person for the same seed.** `Build.Random` samples the full body blend, matches the face to the body, mixes the three MakeHuman bases, and draws from all 14 hairstyles and updated skin, hair and iris colours. The outfit for a seed is unchanged. Save the preset JSON to keep a character across versions.
- `Crop`, `Quiff`, `Curls` and `Ponytail` keep their 1.3.0 card layout and are fitted to the new head, between the skin, the ears and the cap.
- **Garments are reused for head-only edits.** Rebuilding a character after changing only the hairstyle, `hairline`, `templeRecession`, `hairVolume`, `browThickness`, `browPeak` or `lidSkew` reuses the fitted clothing instead of cutting it again.
- The native face record grew from 176 to 396 bytes. The first 176 bytes are unchanged. Update the scripts and all native plug-ins together.

### Fixed
- Negative `foreheadWidth` no longer leaves a hollow at the upper temples.
- `Native~/README.md` lists the correct SHA-256 of the shipped Linux and WebGL libraries.

### Known limitations
- Extreme combinations of the forehead, temple and face shape controls can still leave a hollow of about 1.5 mm at the side of the upper forehead.
- On some heads single locks touch or pass through the ear, most visibly with `Ponytail`. This was already the case in 1.3.0.

## [1.3.0] - 2026-12-20

### Added
- **Anatomical hands and fingers:** reshaped fingers with distinct phalanges, natural taper toward the tips, joint creases and fingernails across `Scene` and `Portrait` profiles.
- **Full Humanoid finger rig (51 joints / 47 Humanoid bones):** added 30 articulated finger bones (15 per hand: thumb, index, middle, ring and little proximal/intermediate/distal) at joint indices 21–50, bringing the total to 51 joints while preserving full 1.2.0 compatibility for joints 0–20 (including legacy unmapped anchors `FingersL`, `TipsL`, `FingersR`, `TipsR` at 17–20 with zero skin weights).
- **Procedural hand gesture API (`FigureHands`):** per-hand `Relaxed`, `Fist`, `Grip` and `Point` presets (`SetHandPose`, `TransitionHandPose`, `GetHandPose`), preset blending, per-finger overrides (`SetFingerCurl`, `SetFingerPose`, `ClearFingerOverride`, `ResetHandPose`, `ResetHands`), optional `HandIdleMotion`, and zero-allocation per-frame updates (`AnimateHands`) without refitting the figure or garments.
- **Humanoid finger clip retargeting:** standard Mecanim Humanoid animation clips with finger curves now drive all 30 finger bones directly on live `Figure`, exported prefabs and reimported binary FBX models.
- **Demo Studio hand gesture switcher:** added `Relaxed` / `Fist` / `Grip` / `Point` buttons to `CharacterStudio`.
- **Tests:** `HandTests` (EditMode) and `HumanoidTests` finger retargeting / legacy joint compatibility checks (156 EditMode tests in the UPM package; 166 EditMode and 12 Authoring tests in the integration project).

### Fixed
- **Fixed hand skin tone and wrist seam:** restored hand skin tint balance and removed micro-specks/dotted artifacts at the wrist and forearm shader transition in both Built-in and URP.

## [1.2.0] - 2026-12-19

### Changed
- **Hair and beard on baked multi-layer hair cards.** Replaced the dense per-strand hair geometry with multi-layer hair cards baked from Humagen's procedural strands into a 4×4 `1024×1024` atlas (`HairLocks.png`, 4 specialized rows for base, sculpted clumps, curls/beard and flyaways) plus a subtle under-scalp shell, in both `Scene` and `Portrait` detail profiles. Head and beard hair (where fully weighted to the `Head` bone) is stored in a separate compact rigid mesh (`40 B/vertex`, `UInt16` indices, attached directly under the `Head` bone), reducing head mesh memory by 10–40× and head build time by 3–10× while preserving close-up appearance; beard vertices on the neck stay in the skinned head mesh. Added Hashed Alpha fallback (`_HashedAlpha`) automatically enabled when MSAA is off.
- **Compressed 2048×4096 clothing textures.** Enabled `BC7` (Standalone) and `DXT5` (WebGL) compression on the four 2048×4096 field uniform and plate carrier maps (`UniformNormal`, `UniformDye`, `FieldNormal`, `FieldDye`), reducing clothing texture VRAM by 4× (170.7 → 42.7 MiB) with lossless PNG recompression across the kit.
- **Smaller skin diffusion map (`DermisChart`).** Switched the runtime per-character skin chart from `512×512 RGBAFloat` to `256×256 RGBAHalf` (8× smaller: 4.0 → 0.5 MiB RAM, 8.0 → 1.0 MiB in `Data.asset`).
- **Compressed, non-readable prefab exports by default.** `CharacterExport.ExportPrefab` compresses skinned meshes (`Low`; the rigid hair mesh is already packed at 40 B/vertex and stays without extra compression) and marks all meshes non-readable (`isReadable = false`) by default to cut disk and runtime memory; saved prefab materials serialize all face, hair and body parameters (`[HideInInspector]` shader properties); shader UV flag checks use tolerant thresholds (`abs(...) < 0.05`) for quantized UVs.
- **Binary FBX export.** `CharacterExport.ExportFbx` now writes binary FBX files instead of ASCII (~7× smaller).
- **Compressed WebGL demo.** `WebStudioBuild` uses Brotli compression with decompression fallback by default (~3× smaller download).

### Added
- `keepMeshesReadable` parameter on `CharacterExport.ExportPrefab` and **Export > Prefab (readable meshes)…** in the Edit Mode window.
- EditMode and Authoring tests for hair cards (`HairCardsTests`), compressed textures and `DermisChart` (`LightenTests`), prefab mesh compression/readability and binary FBX export (150 EditMode tests in the UPM package; 160 EditMode and 9 Authoring tests in the integration project).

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
