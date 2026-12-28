# Humagen — Procedural Characters for Unity

**What it is:** a Unity 6 package (`com.papanov.humagen`) for Unity developers that generates clothed, rigged adult humanoid characters from JSON presets, in the Editor or at runtime, with the Built-in Render Pipeline or URP 17.3. License: GPL-3.0-only with an additional permission for Unity and platform components; closed-source games need a commercial license from Papa NOV.

Humagen is a free, open-source procedural character generator for Unity 6. It creates clothed, rigged humanoid characters (measured bodies, detailed faces, hairstyles and clothing fitted to each body) in the Unity Editor or at runtime, with the Built-in Render Pipeline or URP. Use it as a character creator in the editor, as a random NPC generator in your game, or to export ready-made characters as prefabs. It is free for open-source projects under GPL-3.0; closed-source games need a commercial license.

Describe a person with physical measurements, shape the face, pick a hairstyle and an outfit, and the kit builds skinned, rigged meshes with clothing fitted to that exact body. It works in Play mode, in an Edit Mode window and in player builds.

**[Try the browser demo](https://papanov.dev/demo/)** on the [Papa NOV studio site](https://papanov.dev/) (desktop browser with WebGL 2 recommended).

**[See examples on the Humagen page](https://papanov.dev/humagen/)**: characters built from JSON presets that an AI assistant wrote from one-sentence requests, with the presets shown next to the renders.

![Four generated characters in the demo studio](Documentation~/images/lineup.jpg)

| | |
|---|---|
| ![Edit Mode window](Documentation~/images/editor.jpg) | ![Faces and hairstyles](Documentation~/images/faces.jpg) |
| ![Thermal suit on two body types](Documentation~/images/bodies.jpg) | ![Scene lighting in Built-in and URP](Documentation~/images/lighting.jpg) |

## Features

- **Measured bodies.** Height, body mass index, muscle, frame, shoulder width and a blend between the female and male bases. Mass is derived from height and BMI.
- **Faces.** A face model with 86 face controls for age, jaw, cheekbones, nose, eyes, lips and more; skin detail, eyes and eyebrows, 14 hairstyles and four beard options on baked multi-layer hair cards. A native solver builds the head and joins it to the neck.
- **Clothing that fits.** Procedural garment patterns are cut and relaxed on each body: everyday wear, field uniform with plate carrier, thermal base layer, wetsuit, life vest and more. Layers are fitted against the body and each other to avoid clipping; the fit follows the arm pose.
- **Edit Mode window.** *Window > Humagen*: edit body, face and outfit, undo/redo, random characters, save and load JSON presets.
- **Unity Humanoid.** Every character gets a Humanoid Avatar, so standard Mecanim clips play on it.
- **Arm movements.** Play a palms-up curl or a wide-grip pull-up in Studio and sample the same poses in your game. Shoulder, arm and sleeve shapes follow the skeleton.
- **Articulated hands and fingers.** Anatomical phalanges, joint creases and fingernails, all 47 Humanoid bones including the 30 finger bones, and a procedural hand gesture API (`Relaxed` / `Fist` / `Grip` / `Point`).
- **Export.** Prefab with all generated meshes and materials, or FBX through Unity's FBX Exporter. Prefabs compress meshes and make them non-readable by default to save memory; `CharacterExport.ExportPrefab(preset, path, keepMeshesReadable: true)` or **Export > Prefab (readable meshes)…** keeps them readable. `ExportFbx` writes a binary FBX file.
- **Demo studio.** A Play mode scene with four editable characters, camera framings and drag-to-rotate. The same scene is the browser demo.
- **Render pipelines.** Built-in and Universal (URP 17.3). Characters follow scene lights, shadows, light probes and reflection probes.
- **Background fitting.** Refits run in stages off the main thread on desktop. The previous character stays visible until the replacement is ready.

## Use cases

- **Random NPCs and crowds.** Create varied background characters from a seed at runtime. `CharacterPreset.Random(seed)` returns the same character for the same seed within one package version; save the preset JSON to keep a character across updates. On desktop, staged fitting (`BeginFit` / `Step` / `Take`) runs off the main thread while the previous character stays visible.
- **A character creator in your game.** The Demo Studio sample is a working editor with body, face and outfit controls, undo/redo, random characters and JSON copy/paste. Use it as a starting point for your own UI.
- **Ready-made characters for a project.** Make characters in the Edit Mode window and export them as prefabs with a Humanoid Avatar, so no runtime generation is needed. FBX export is available for other tools.
- **Prototypes and placeholders.** Clothed humanoid characters of different heights and builds for blocking out scenes, testing animation or checking scale.
- **AI-assisted workflows.** Describe characters in words and let an AI coding assistant write the presets (see [AI-friendly](#ai-friendly-ready-characters-without-learning-character-generation)).
- **A base for your own generator.** Call Humagen from your level or population generator, or extend its source (see [Use Humagen as the base of your own generation](#use-humagen-as-the-base-of-your-own-generation)).

## Requirements

- Unity **6000.3.29f1** or a later 6000.x release (developed and tested with 6000.3.29f1).
- Built-in Render Pipeline or Universal Render Pipeline 17.3.
- Desktop editor and players: Linux x86-64 (tested, glibc 2.27+), Windows x64 and macOS Intel/Apple Silicon (native binaries included, not yet tested in Unity on those systems).
- WebGL 2 is the target for the browser demo. See [Limitations](#limitations).
- Modules: IMGUI and JSON Serialization (installed automatically). Animation is optional and enables the Humanoid API. FBX export needs `com.unity.formats.fbx` 5.0+.
- Installing from a git URL needs [Git](https://git-scm.com/) on your PATH.

## Installation

### Unity Package Manager

For a local checkout, open **Window > Package Management > Package Manager**, choose **+ > Install package from disk...** and select Humagen's `package.json`. For Git, use **Install package from git URL...** with `https://github.com/kirill01212/humagen.git`. To pin a revision, append `#` and a published tag or commit listed in the repository. Check the installed version in Package Manager.

Select **Humagen > Samples > Demo Studio > Import**. For 1.5.0, open `Assets/Samples/Humagen/1.5.0/Demo Studio/Studio.unity`.

### Unity asset package

With `Humagen-1.5.0.unitypackage`, choose **Assets > Import Package > Custom Package...** and import everything. Open `Assets/PapaNov/Humagen/Demo/Studio.unity`. For published builds, see [Releases](https://github.com/kirill01212/humagen/releases).

### OpenUPM

Check the versions listed on [OpenUPM](https://openupm.com/packages/com.papanov.humagen/). To install the registry version with [openupm-cli](https://github.com/openupm/openupm-cli), run `openupm add com.papanov.humagen` in the project folder.

### Updating from 1.4.0

Use one installation method per project. Back up preset JSON and any changes to imported samples. Update the UPM dependency and import the new sample, or import the complete asset package over the previous version. Restart Unity after updating native libraries.

Saved presets still load. Face controls, hair and joint indices carry over. Check shoulders, elbows and sleeves in your own poses after regenerating a character. Existing prefab and FBX meshes stay as exported. Re-export to pick up the new shapes.

### Updating from 1.3.0 or earlier

Change the tag in the git URL, or import the new `.unitypackage` over the old one. Update the scripts and all native plug-ins together, then restart Unity.

- **Saved presets load without changes**, and missing face fields default to zero. The face base, skin, eyes, lips and hair fit were rebuilt, so the same preset gives a different-looking face than in 1.3.0. Body measurements and outfits stay as saved.
- **`CharacterPreset.Random(seed)`, `Build.Random` and `FaceSpec.Generate` give a different person for the same seed.** If your game relies on seeds, save the preset JSON with `preset.ToJson()` before updating to keep its values.
- Exported prefabs and FBX files keep their meshes until you export them again.

## Quick start

Open the demo scene (see Installation) and press Play. A landscape Game view around 1600 × 900 works well. The first fit of four characters takes a few seconds.

Create a character from code:

```csharp
using PapaNov.Humagen;
using UnityEngine;

public class ExampleAvatar : MonoBehaviour
{
    Figure figure;

    void Start()
    {
        var preset = CharacterPreset.Example(1);   // or CharacterPreset.FromJson(json)
        preset.build.Height = 1.8f;
        figure = preset.Create(transform);         // synchronous; see BeginFit for staged fitting
    }

    void Update() => figure?.AnimateFace(Time.deltaTime);
    void OnDestroy() => figure?.Dispose();
}
```

Pose the hands with the gesture presets, then advance the transitions every frame:

```csharp
figure.SetHandPose(HandSide.Left, HandPosePreset.Fist);
figure.TransitionHandPose(HandSide.Right, HandPosePreset.Point, 0.3f);
figure.AnimateHands(Time.deltaTime);
```

If your scripts use assembly definitions, reference `PapaNov.Humagen`. The full guide covers presets, wardrobe IDs, staged fitting, Humanoid animation, export and lighting: [Documentation/QuickStart.md](Documentation/QuickStart.md).

### Try both movements

Press Play in **Studio** and select a character. Choose **Outfit > Base** to see the shoulders or keep the current outfit to check the sleeves. Click **Curl** or **Pull-up** under the gestures. Both switch to **Full body**. Use **Pause** or **Play**, drag **Cycle** to freeze a pose, and use **Rotation** to see the back. **Still** restores the arm lift and gesture.

In a game, keep the same figure alive and sample one movement each frame. Here `elapsed` is the elapsed time in seconds and `pullUp` selects the exercise.

```csharp
float phase = Mathf.Repeat(elapsed / 4f, 1f);
if (pullUp) figure.PosePullUp(phase);
else figure.PoseLateralCurl(phase);
```

Call `figure.Pose()` once when leaving the cycle. The first curl fits a private mesh. Repeatedly leaving and re-entering the cycle repeats that work. See [Arm movements](Documentation/QuickStart.md#arm-movements) for external poses, clothing and export.

## API overview

Namespace `PapaNov.Humagen` (assembly `PapaNov.Humagen`); editor export in `PapaNov.Humagen.Editor`.

| Type / member | Purpose |
|---|---|
| `CharacterPreset` | A character as data: `build` (body and face), `outfit` (garment IDs), `detail` (`DetailProfile.Scene` or `Portrait`). |
| `CharacterPreset.Example(0..3)`, `Random(seed)`, `Outfit(0..6)` | The four demo characters, a repeatable random character in one of the dressed looks (the result for a seed can change between package versions), the ready outfits named in `CharacterPreset.Looks` (`Outfit(6)` is Base: underwear only). |
| `CharacterPreset.FromJson(json)`, `preset.ToJson()` | Load a validated preset (throws on invalid values), save a preset. |
| `preset.Create(parent)`, `preset.CreatePosed(armLift, parent)` | Build a `Figure` synchronously. |
| `preset.BeginFit(armLift, parent)` → `CharacterFit` | Staged fitting: call `Step()` once per frame until it returns true, then `Take()`; `Dispose()` cancels. |
| `preset.TryUpdateFace(figure, previous)` | Apply a face-only edit to an existing figure; `false` means create a replacement instead. |
| `Figure` | The generated character: `Root`, `Joints`, `Pose(armLift)`, `AnimateFace(seconds)`, `SetFace(spec)`, `CurrentFace`, `AddAnimator(controller)`, `SetHandPose`, `TransitionHandPose`, `SetFingerCurl`, `AnimateHands`, `Dispose()`. |
| `Figure.PoseLateralCurl`, `PosePullUp` | Sample one cycle from 0 to 1. The deepest bend is at 0.5. |
| `Figure.RefreshArms`, `SolveSupportedArms` | Apply corrective shapes to a custom pose or adjust the shoulders for supported arms. |
| `HandSide`, `FingerId`, `HandPosePreset`, `FingerPose` | Hand gesture types: the hand side, the finger, the `Relaxed` / `Fist` / `Grip` / `Point` gesture presets and an exact per-finger joint pose. |
| `Build` | Body: `Height`, `Mass`, `Muscle`, `Frame`, `Sex` (body blend), `Face`, `Delta[Measure.X]`; `Build.Random(seed, sexBias)`. |
| `FaceSpec` | Face controls, `hair` (`HairStyle`), `beard` (`BeardStyle`), skin, hair and iris colours; `FaceSpec.Generate(FaceSpec.Version, seed)`. |
| `Wardrobe` | `Items` (every garment with slot and layer), `Dress(figure, ids)`, `DressExact(figure, ids)`. |
| `CharacterLighting` | `CharacterLighting.Mode = CharacterLightingMode.Scene` or `Studio`; also a component (*Humagen > Character Lighting*). |
| `CharacterExport` (editor only) | `ExportPrefab(preset, path, armLift, keepMeshesReadable)`, `ExportFbx(preset, path)` (binary FBX). `ExportPrefab` compresses meshes and makes them non-readable by default; pass `keepMeshesReadable: true` to keep them readable. |

### FaceSpec shape controls

Both **Window > Humagen** and **Studio** have a **Face** tab. Use the **Hair** arrows to cycle through styles 0–13 on any character. Collapse **Quick controls** or scroll to reach the 14 groups. Face changes appear as you drag. Release to record one edit. Each group shows how many controls are nonzero. Press **0** to reset one control or **Zero all** beside a group to clear that group. The **Zero all** button beside **Quick controls** resets all 54 additional controls. This leaves the six quick settings and the base shape intact. In the window use Unity Undo. Studio keeps an undo history for each slot.

The 32 original shape controls use 60 packed morph fields. The 54 additional `float` fields below adjust facial proportions, skin, eyebrows, lip colour and hair. Fourteen manual fields stay at zero in both generators. They consume no random draws. Each accepts **−1 to +1**, with **0** leaving the feature unchanged. The table reads from the negative to the positive end. The last column gives the sampling limits in `FaceSpec.Generate` before any adjustments by `Build.Random`. Travel near adjacent extremes is reduced around the lids, nostrils and mouth to preserve clearance.

| Group | JSON / C# field | Shape from −1 to +1 | Generate |
|---|---|---|---:|
| Head shape | `faceBreadth` | Narrower to broader midface, preserving eye spacing | ±0.85 |
| Head shape | `midfaceHeight` | Shorter to longer distance from the orbits to the upper jaw | ±0.80 |
| Head shape | `lowerMidfaceHeight` | Higher to lower nasal base and mouth. The chin stays in place | 0 |
| Head shape | `faceTaper` | Broad lower face to broad temples and a narrow lower face | ±0.80 |
| Forehead | `foreheadSlope` | Receding to upright forehead above the brow | ±0.72 |
| Forehead | `foreheadWidth` | Narrower to wider forehead and temples above the outer brows | ±0.72 |
| Brows | `browAngle` | Outer brow lower to higher relative to the inner end | ±0.68 |
| Brows | `browArch` | Flatter to more arched brows with fixed ends | ±0.62 |
| Brows | `browWeight` | Fine to bold eyebrow hairs and shading | 0 |
| Brows | `browThickness` | Thinner to fuller eyebrow band width | 0 |
| Brows | `browPeak` | Central rounded arch to lateral angular brow peak | 0 |
| Eyes and lids | `eyeDepth` | Recessed to forward eye sockets and lids | ±0.75 |
| Eyes and lids | `eyeLevel` | Lower to higher eye sockets | ±0.67 |
| Eyes and lids | `eyeWidth` | Narrower to wider opening between eye corners | ±0.66 |
| Eyes and lids | `lidOpening` | Less to more exposed eye between the lids | ±0.60 |
| Eyes and lids | `lidHood` | Light to hooded upper lid fold | ±0.55 |
| Eyes and lids | `innerEyeFold` | Exposed to hooded inner corner of the eye. Both lid edges follow the corner | 0 |
| Eyes and lids | `lashWeight` | Lighter to stronger lash line, shorter to longer lashes | 0 |
| Nose | `noseLength` | Shorter to longer nose below a fixed root | ±0.75 |
| Nose | `noseProjection` | Less to more forward projection of the nose | ±0.80 |
| Nose | `bridgeWidth` | Narrower to wider nasal bridge | ±0.70 |
| Nose | `bridgeHeight` | Recessed to raised nasal root in profile | ±0.70 |
| Nose | `noseHump` | Scooped to convex ridge above the tip | ±0.65 |
| Nose | `tipAngle` | Downturned to upturned tip | ±0.68 |
| Nose | `tipWidth` | Pointed to broad tip | ±0.68 |
| Nose | `nostrilFlare` | Tucked to flared nostril wings. Strong flare also lowers the outer rim | ±0.65 |
| Nose | `columella` | Higher to lower central tissue between the nostrils, with the nasal wings held in place | 0 |
| Cheeks | `cheekProjection` | Flatter to more prominent cheekbones in profile | ±0.80 |
| Cheeks | `cheekPadWidth` | Compact to broad cheek pads | ±0.70 |
| Mouth and lips | `upperLipHeight` | Thinner to taller upper lip | ±0.63 |
| Mouth and lips | `lowerLipHeight` | Thinner to taller lower lip | ±0.63 |
| Mouth and lips | `cupidsBow` | Flatter to more defined peaks on the upper lip | ±0.60 |
| Mouth and lips | `mouthLevel` | Lower to higher mouth | ±0.72 |
| Mouth and lips | `philtrumDepth` | Shallow to deeper groove above the upper lip | ±0.55 |
| Mouth and lips | `lipTint` | Muted to redder lip pigment, following the mouth corners | 0 |
| Mouth and lips | `lipPress` | Fuller, relaxed lips to a thin, pressed mouth along the same contact line | 0 |
| Chin | `chinTaper` | Broad to tapered lower chin | ±0.68 |
| Chin | `chinPad` | Flat to rounded pad below the lower lip | ±0.68 |
| Jaw | `jawSquareness` | Tapered to square lower face. The jaw angle widens and the lower edge flattens | 0 |
| Jaw | `jawWidth` | Narrower to wider rear jaw, blending into the lower cheeks | ±0.85 |
| Jaw | `jawCornerDepth` | Jaw angle closer to the ear to farther forward towards the chin | ±0.75 |
| Jaw | `jawLineCurve` | Concave to convex lower jawline between chin and angle | ±0.68 |
| Ears | `earHeight` | Shorter to taller ears | ±0.70 |
| Ears | `earSpread` | Ears closer to the head to more prominent ears | ±0.65 |
| Ears | `earLobe` | Shorter to longer earlobes | ±0.60 |
| Under the chin | `submentalFullness` | Taut to fuller contour under the chin | ±0.62 |
| Asymmetry | `noseOffset` | Nasal tip towards local −X to local +X | ±0.52 |
| Asymmetry | `cornerSkew` | Higher mouth corner on the −X side to higher on the +X side | ±0.47 |
| Asymmetry | `lidSkew` | Left-right asymmetry of upper lid opening, hood and brow | 0 |
| Soft tissue | `jowlFullness` | Taut to fuller, lower jowls | ±0.65 |
| Soft tissue | `nasolabialDepth` | Smoother to deeper folds from nose to mouth | ±0.56 |
| Hair | `hairline` | Lower to higher hairline above the middle of the forehead | 0 |
| Hair | `templeRecession` | Fuller to more open temples | 0 |
| Hair | `hairVolume` | Flatter to fuller crown, with roots kept on the scalp | 0 |

Choose a hairstyle first. Adjust **Hairline height** and **Temple recession** separately, then check **Crown volume** in profile. Longer locks can move farther than a buzz cut. The cap uses its fitted hairstyle while worn. Removing it restores your settings.

For the lips, set the upper and lower heights, then adjust `cupidsBow`, `corners` and `cornerSkew`. The pigment and highlights follow the lip surface. Use `lipTint` to change the colour relative to the skin and `lipPress` for compression. At the older end of `age` the fold beside the nose gains relief.

`CharacterPreset.Random(seed)` calls `Build.Random`. It samples the full body blend with more weight at either end, fits face sex and BMI to the body, and mixes the three MakeHuman bases. A blend of 0.5 or higher always selects a shaved face. The outfit draw is unchanged. Hair uses the expanded catalog and pigments use the updated palettes. Body measurements that depend on sex follow the new blend.

Both profiles now start from the same MakeHuman HM08 morph blend. JSON saved by 1.0–1.3 still loads, but the same values can give a different-looking face and hair than in 1.3.0. Compare your characters after updating. The integer `shapeProfile` is retained for styling. `Build.Random` stores **1**. Examples and standalone `FaceSpec.Generate` results use **0**. Missing additions default to zero. Preserve the profile when saving a face.

The extra controls follow the morphed landmarks. To adjust a nose in front view, use `nostrilFlare` to set the spread of the wings, then `columella` to move the centre of the nasal base up or down. Check `tipAngle` in profile. The forehead and cheek controls move the sides of the head while keeping the eye sockets in place. Moving the middle of the face shares vertical travel with the nose, mouth and chin. Widening a cheek distributes its volume across the pad. Adjacent vertices share changes along the jaw and cheeks. When the nose compresses, the inner rim turns away from the nostril floor. Inner lip surfaces stay separate while overlapping in the front view. All these adjustments run for manual edits and generated faces, without changing the stored control values or the seed sequence.

`Build.Random` shifts the sampled values with `sex`. Higher blends favour a narrower jaw, a tapered chin, raised brows, a shorter nose and fuller lips. It reduces large mouth asymmetries, deep folds and pronounced signs of age. Changing the body blend afterwards moves the base shape while preserving your individual slider values.

`FaceSpec.Generate(FaceSpec.Version, seed)` creates a standalone face with its own sex, BMI and styling. It keeps the original four hair choices and the seed sequence for the original fields. Both generators use a separate deterministic sequence for the extra controls and favour smaller edits to fine details. They soften taper when the temples and jaw already differ strongly in width. Build.Random also limits ear size when ear spread reinforces it. These sampling limits leave the full manual range available. Generating a seed again can change the result across versions. Save the whole preset to retain its parameter values.

```csharp
var preset = CharacterPreset.Example(0);
preset.build.Face.faceBreadth = -0.35f;
preset.build.Face.noseProjection = 0.45f;
preset.build.Face.upperLipHeight = 0.25f;
preset.build.Face.hairline = -0.3f;
preset.build.Face.templeRecession = 0.4f;
preset.build.Face.hairVolume = 0.5f;
string characterJson = preset.ToJson();
var saved = CharacterPreset.FromJson(characterJson);
string faceJson = saved.build.Face.Serialize();
FaceSpec face = FaceSpec.Load(faceJson);
```

These are the edited members inside `build.Face` in the saved JSON.

```json
{ "faceBreadth": -0.35, "noseProjection": 0.45, "upperLipHeight": 0.25,
  "hairline": -0.3, "templeRecession": 0.4, "hairVolume": 0.5 }
```

For a standalone face, pass the complete object to `FaceSpec.Load`. It requires all 44 original fields and rejects unknown and duplicate keys. The extra fields are optional. Old version 1 faces and nested presets from 1.3.0 load with zeros for omitted additions. The earlier names `caucasian` and `asian` remain accepted for `european` and `eastAsian`. Loading saved data never regenerates a face from its seed. Update the managed package and all native plug-ins together.

## AI-friendly: ready characters without learning character generation

You do not need to know how bodies, faces or clothing are generated to put Humagen characters in a game. Characters are described by data that you or an AI coding assistant can write, and the kit builds them.

- **Characters are plain JSON presets.** A preset has three parts. `build` holds `Height` (metres), `Mass` (kg), `Muscle`, `Frame`, the body blend `Sex` and a `Face` block with named fields such as `age`, `jaw`, `cheekbones`, `nose`, `lips`, `hair`, `beard` and `skinRGB`. The face fields `european`, `african` and `eastAsian` are the shares of the three MakeHuman base face shapes and sum to 1. `outfit` lists garment IDs such as `"wood-coat"`, `"wood-pants"`, `"plate-carrier"`, `"dive-full"`, `"orange-pfd"` and `"deck-shoes"`. `detail` selects the hair detail profile: `0` for Scene, `1` for Portrait. Save a preset with **Save JSON** in the window or with `preset.ToJson()`. Give it to an assistant together with a text description, for example "a tall, heavy-set man in his fifties in a wetsuit and life vest". Load the result with **Load JSON** or `CharacterPreset.FromJson(json)`.
- **Bad values are rejected, not rendered.** `FromJson` checks the whole preset: height 1.50–1.95 m, BMI 17–36, face fields within their ranges, known garment IDs and one garment per slot. An invalid preset throws an exception that names the problem and is never built into a broken mesh.
- **A few calls at runtime.** `CharacterPreset.Example(0..3)` returns the four demo characters, and `CharacterPreset.Random(seed)` returns a repeatable random one. `preset.Create(parent)` builds the character. `figure.AddAnimator(controller)` adds a Humanoid Avatar, so standard Mecanim clips play on it.

```csharp
// A preset written or edited by an assistant, saved as a text asset
var preset = CharacterPreset.FromJson(presetJson.text);
var figure = preset.Create(transform);
figure.AddAnimator(humanoidController);
```

A complete preset, from the examples on the [Humagen page](https://papanov.dev/humagen/) (`hair` 0 = Crop, `beard` 3 = Full, colours are 0xRRGGBB written as integers, `detail` 0 = Scene):

```json
{
  "build": {
    "Sex": 0.0,
    "Height": 1.72,
    "Mass": 84.0,
    "Muscle": 0.45,
    "Frame": 0.62,
    "Face": {
      "version": 1,
      "european": 1.0, "african": 0.0, "eastAsian": 0.0,
      "age": 0.88,
      "jaw": 0.3, "square": 0.35, "cheekHollow": 0.2,
      "midfaceHeight": 0.25, "earSpread": -0.4, "browArch": 0.3,
      "nose": 0.35, "brows": 0.3, "eyeBag": 0.55, "lips": -0.2,
      "hair": 0, "beard": 3,
      "skinRGB": 14197882, "hairRGB": 11053976, "irisRGB": 5404547
    }
  },
  "outfit": ["shore-long", "cargo-shorts", "orange-pfd", "deck-shoes"],
  "detail": 0
}
```

Field names must match exactly: an unknown key is ignored and a missing one becomes 0, so start from a saved preset.

- **Straight into the game.** In the editor, **Export > Prefab…** or `CharacterExport.ExportPrefab(preset, "Assets/Characters/Hero.prefab")` saves a prefab with the meshes, materials and Humanoid Avatar. It needs no runtime fitting. Meshes are compressed and non-readable by default; use **Export > Prefab (readable meshes)…** or `CharacterExport.ExportPrefab(preset, path, keepMeshesReadable: true)` to keep them readable. **Export > FBX…** (`CharacterExport.ExportFbx`) writes a binary FBX model for other tools.

### Use Humagen as the base of your own generation

Humagen can be the character layer of your own generator. These extension points exist in the code today:

- **Presets from your own rules.** Presets are plain data. Build them in code: `Build.Random(seed, sexBias)` for a body, `FaceSpec.Generate(FaceSpec.Version, seed)` for a face, or set the fields directly. Store them as JSON and create characters with `preset.Create(parent)` or `preset.BeginFit(armLift, parent)`.
- **Body proportions.** Besides height, mass, muscle, frame and body blend, `build.Delta[Measure.X]` adjusts single measures (`Shoulders`, `Chest`, `Waist`, `Hips`, `LegFraction`, `ArmLength`, `LegGirth`, `ArmGirth`, `NeckLength`, `NeckWidth`, `Head`, `Hand`, `Foot`) within −0.2…0.2.
- **Face morphs.** The [86 face controls](#facespec-shape-controls) combine 60 stored morph fields with local deformations. A face also stores hairstyle, beard and skin, hair and iris colours. Change them per character, or apply them live with `figure.SetFace(spec)`.
- **Outfits.** Combine the built-in garments by ID. `Wardrobe.Items` lists every garment with its slot and layer. Simple underwear shorts with a level hem (`briefs`) are worn whenever no other garment covers the hips. `Wardrobe.Dress(figure, ids)` followed by `figure.Pose()` re-dresses an existing figure.
- **Regular Unity objects.** `figure.Root` is the root Transform of a normal GameObject hierarchy with skinned meshes and a skeleton (`figure.Joints`), so your code can add components, colliders or animation.
- **New garments, materials and morph targets** need changes to the package source. Garments are C# code: a `[Garments]` method on `Figure.Tailor` returns `GarmentDef` entries with their cutting code. Shaders, textures and body data live in `Resources/Humagen`. There is no registration API for other assemblies. The GPL allows such changes; for closed-source products the commercial license applies.

Exported characters are covered by the same license as the kit. They are free in open-source projects under GPL-3.0-only with the additional permission. A closed-source game that uses them needs a commercial license (see [License](#license)).

## Running the tests

The UPM package includes EditMode tests for presets, fitting, faces, hair, gestures, arm motion, clothing and Studio. To run them in your project, add the Test Framework and mark the package as testable in `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.papanov.humagen": "https://github.com/kirill01212/humagen.git",
    "com.unity.test-framework": "1.6.0"
  },
  "testables": ["com.papanov.humagen"]
}
```

Then open **Window > General > Test Runner** and run **EditMode**.

## Limitations

- Desktop testing was done on Linux x86-64. The Windows and macOS native solvers are built and checked by symbol and digest, but the kit has not been run in Unity on those systems yet, and their rebuild from `Native~` has not been repeated outside the original toolchain setup.
- The single-threaded WebGL demo fits on the main thread. Some stages and the first movement sample can pause rendering. Copy/Paste JSON in the browser uses an in-page buffer. Mobile browsers were only tested by emulation; the demo needs a large download and a lot of memory.
- URP: no additional-light shadows, light cookies, light layers, probe blending or box projection on characters. Deferred rendering was not tested.
- Clothing follows the skeleton through skinning and corrective shapes during animation. Check sleeve intersections at extreme poses. Deep knee bends and large neck turns show the usual skinning creases. Clavicles, toes, eyes and jaw are not part of the Humanoid mapping.
- Extreme combinations of the forehead, temple and face shape controls can leave a shallow hollow (about 1.5 mm) at the side of the upper forehead.
- Hair is fitted to each head but not simulated. On some heads single locks touch or pass through the ear, most visibly with `Ponytail`. Short straight styles add little width at the temples, so a head with a low `foreheadWidth` looks narrow with them.
- FBX export stores geometry, skeleton, vertex colours and material slots; the kit's own shading needs the prefab export.
- Prefab size depends on detail level, outfit and mesh compression.

## FAQ

**What is Humagen?**
A free, open-source procedural character generator for Unity 6. It builds clothed, rigged humanoid characters from body measurements, a face description and an outfit, in the editor or at runtime.

**Which Unity version do I need, and how do I install it?**
Unity 6000.3.29f1 or a later 6000.x release, with the Built-in Render Pipeline or URP 17.3. Install from the git URL `https://github.com/kirill01212/humagen.git`, from the `.unitypackage` on the Releases page, or from OpenUPM; see [Installation](#installation).

**Does it need a network connection or an AI service?**
No. The kit runs entirely locally, makes no network requests and uses no AI service or model. An AI assistant is only one optional way to write JSON presets.

**Can I generate random NPCs at runtime?**
Yes. `CharacterPreset.Random(seed)` returns a repeatable random character with body, face, hairstyle and outfit. `preset.Create(parent)`, or staged fitting with `BeginFit`, builds it in a player build.

**Does it work with URP?**
Yes. It supports the Built-in Render Pipeline and URP 17.3 with the same materials. A few URP lighting features are not applied to characters; see [Limitations](#limitations).

**Can the characters play Mecanim (Humanoid) animations?**
Yes. `figure.AddAnimator(controller)` adds a Humanoid Avatar built for that body. Exported prefabs include it too. Clavicles, toes, eyes and jaw are not mapped.

**Is this MakeHuman in Unity?**
Humagen uses body and face data converted from MakeHuman CC0 assets, but it is a separate generator written for Unity. You do not need MakeHuman installed, and it does not import MakeHuman files. The clothing, fitting and face solver are Humagen's own code.

**Can I export characters to Blender or other tools?**
Yes, as FBX through Unity's FBX Exporter (`com.unity.formats.fbx`). The FBX stores geometry, skeleton, vertex colours and material slots. Humagen's own shading needs the prefab export.

**Can I use it in a commercial or closed-source game?**
In a game whose source is released under the GPL, yes, for free, including commercially. A closed-source game, including one that only uses characters exported with Humagen, needs a commercial license from Papa NOV (hello@papanov.dev).

**Which platforms are supported?**
It is tested in the Unity Editor and players on Linux x86-64, with a separate WebGL build for the browser demo. Native binaries for Windows x64 and macOS are included but not yet tested in Unity on those systems. Android and iOS are not supported: there is no native face solver build for them.

## Support the project

Humagen is free. Donations are *coming soon*; until then a star, a bug report or a link to your project helps.

Bug reports and pull requests are welcome in [Issues](https://github.com/kirill01212/humagen/issues). Please read [CONTRIBUTING.md](CONTRIBUTING.md) first: pull requests are accepted under a short Contributor License Agreement.

## AI disclosure

This project was developed with substantial help from AI coding assistants (OpenAI Codex, Anthropic Claude) for C# and shader code, native builds, tests, packaging and documentation, under the direction and review of the maintainer. The kit itself runs entirely locally and uses no AI service or model at runtime.

## License

Humagen is dual-licensed by Papa NOV:

- **Open-source projects: free** under the [GNU GPL version 3](LICENSE) (`GPL-3.0-only`) with an [additional permission](LICENSE-EXCEPTION.md) that allows combining the kit with the Unity Editor, engine and packages and with platform SDKs and runtimes. If you distribute a game that contains the kit, you distribute it under the GPL with its source code.
- **Closed-source projects: commercial license** from Papa NOV, contact **hello@papanov.dev**. See [COMMERCIAL-LICENSE.md](COMMERCIAL-LICENSE.md).

Characters created with Humagen (exported prefabs, FBX files, meshes, textures and other generated assets) are covered by the same terms: in open-source projects under GPL-3.0-only with the additional permission, in closed-source games and products only with a commercial license.

Copyright (C) 2026 Papa NOV. This covers the project's code, shaders, scenes, documentation and native face solver. The C++ source of the solver is in [`Native~`](Native~/README.md) with build commands for every platform; libraries rebuilt from it are byte-identical to the shipped Linux and WebGL binaries.

Body and face data are converted from [MakeHuman](https://github.com/makehumancommunity/makehuman) assets under CC0 1.0; fabric maps come from [Poly Haven](https://polyhaven.com/) and [3DTextures.me](https://3dtextures.me/) under CC0 1.0. The native solver binaries contain compiler runtime portions (LLVM libc++/libunwind under Apache-2.0 WITH LLVM-exception, Zig/MinGW-w64 startup code). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and the [LICENSES](LICENSES) folder for details.
