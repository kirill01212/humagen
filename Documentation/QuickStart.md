# Humagen 1.5.0

Create a clothed character from physical measurements, change facial features and fit an outfit. The kit creates skinned meshes at runtime.

## Install and select a render pipeline

Use Unity **6000.3.29f1** or a later 6000.x release. In **Window > Package Management > Package Manager**, choose **+ > Install package from disk...** and select the package's `package.json`. For Git, choose **Install package from git URL...** and enter `https://github.com/kirill01212/humagen.git` with an optional `#` followed by an available tag or commit. Or use **Assets > Import Package > Custom Package...** to import all of `Humagen-1.5.0.unitypackage`. Use a single method.

When upgrading from 1.4.0, save your presets with `ToJson()`, update the complete package and restart Unity. Import the new Demo Studio sample for a UPM install. Load saved values with `CharacterPreset.FromJson(json)`. The preset format, face and hair options and joint indices carry over. Regenerate characters to review changes to the upper body and clothing, and re-export prefabs for the new arm corrections.

Keep Unity's IMGUI, JSON serialization and Animation modules enabled. Without Animation the kit compiles without its Humanoid API. The demo and editor use the project's active render pipeline. No material conversion is needed. Try 4× MSAA for smoother hair edges.

- **Built-in** works without SRP packages. To switch back, set the render pipeline asset to **None** in **Edit > Project Settings > Quality** for each quality level, then clear **Default Render Pipeline** in **Project Settings > Graphics**.
- **Universal** uses the Universal Renderer. In a new Universal 3D project use its existing URP asset. To switch a Built-in project, install **Universal RP** from the Unity Registry in **Window > Package Management > Package Manager** (tested with 17.3.0). Choose **Assets > Create > Rendering > URP Asset (with Universal Renderer)**. Assign the asset in **Project Settings > Graphics > Default Render Pipeline**. In **Quality** use the same asset or clear each override to inherit it. Set MSAA on the URP asset.
- Reopen the demo and the editor window after changing pipelines. Graphics and Quality settings affect your entire project. Check unrelated materials separately. Skin, face, hair and clothing follow the scene's lights by default. See [Lighting](#lighting) for the studio preset. Tested combinations are Built-in with Gamma and URP with Linear.

## Save a character in Edit Mode

1. Choose **Window > Humagen**. The preview runs in its own scene. Your active scene stays unchanged.
2. Select an example or click **Random**. Change **Body**, **Face** and **Outfit**. In **Face**, use the **Hair** arrows to cycle through 14 hairstyles in either direction. Release a slider to apply the fit. Use Unity's **Edit > Undo** and **Redo** to step through character edits, including hairstyle changes.
3. Drag the preview to rotate, raise the arms and switch between **Full body** and **Close-up** to inspect the fit. Framing, rotation and pose only affect the preview.
4. Choose **Save JSON**. **Load JSON** reopens a saved preset without entering Play mode. Use the same JSON with the studio or the runtime API below.

**Detail** controls the generated mesh independently of camera framing. **Scene** is the default for new characters and presets without a detail field. It reduces hair geometry and fitting iterations for groups of characters. **Portrait** uses denser hair cards and a longer fit for close work. Both keep the same facial controls, neck join and permanent opaque garments. The choice travels with the preset. Changing detail triggers a rebuild. There is no automatic distance switch.

## Animate with Mecanim

Every generated character has a Unity Humanoid rig. `figure.AddAnimator(controller)` adds an Animator with an Avatar built for that body, so standard Humanoid clips play on any character. The rig has 51 joints: 0..20 fully compatible with 1.2.0 (including non-animatable anchors FingersL/TipsL/FingersR/TipsR at 17..20), and the 30 finger joints (21..50) together with the 17 base joints form all 47 Humanoid bones.

```csharp
var figure = preset.Create(transform);
var animator = figure.AddAnimator(myController);
```

The mapping covers all 47 Humanoid bones: Hips, Spine, Chest, Neck, Head and, on each side, the upper arm, forearm, hand, thigh, shin, foot and 15 finger bones (thumb, index, middle, ring and little proximal/intermediate/distal). Clavicles, toes, eyes and jaw are not mapped. Mecanim adds shoulder motion to the upper arm and finger curves from standard Humanoid clips drive the fingers directly. The meshes are bound in a T-pose. `figure.ApplyBindPose()` shows it and `figure.DescribeHuman()` returns the mapping. The figure owns its Avatar and destroys it in `Dispose`. A refit from the window or studio creates a new figure, so call `AddAnimator` again on the replacement.

Garment fitting runs in `figure.Pose(armLift)`. During animation, clothing follows the skeleton with skinning and arm corrections. Hair follows the skeleton through skinning. Deep knee bends and large combined neck turns show the usual creases of linear skinning. Check your own clips at their extreme frames.

## Arm movements

Open [Studio](#open-the-studio), press Play and select a character. Try **Curl** and **Pull-up** below the hand buttons. Each opens **Full body** and plays a four-second cycle. Click **Pause** to inspect the pose, turn **Rotation** to see the back, or drag **Cycle** to pause at an exact phase. Choose **Play** to continue. **Still** restores the previous arm lift and gesture. Changing the character, leaving Full body or choosing a hand gesture stops playback. The preset stores the character independently of playback.

Try **Outfit > Base** to see the shoulder blades, then switch to **Field** to inspect the sleeves. The previous figure remains visible while Studio fits a replacement. Studio samples the current phase on the new figure. To control an initialized Studio from a script, call one of these commands in response to an input event.

```csharp
studio.SetMotion(CharacterStudio.Motion.Curl, .5f, false); // pause at peak flexion
studio.SetMotion(CharacterStudio.Motion.PullUp, 0f, true); // play from a hang
studio.SetMotion(CharacterStudio.Motion.Still);             // return to standing
```

### In your game

Attach this script to an empty GameObject. Toggle **Pull Up** during play to switch movements. The component creates one figure and samples it once per frame.

```csharp
using PapaNov.Humagen;
using UnityEngine;

public sealed class ArmExercise : MonoBehaviour
{
    public bool pullUp;
    Figure figure;
    float phase;

    void Start() => figure = CharacterPreset.Example(1).Create(transform);

    void Update()
    {
        phase = Mathf.Repeat(phase + Time.deltaTime / 4f, 1f);
        if (pullUp) figure.PosePullUp(phase);
        else figure.PoseLateralCurl(phase);
    }

    void OnDisable() => figure?.Pose();
    void OnDestroy() => figure?.Dispose();
}
```

| Phase | Curl | Pull-up |
|---|---|---|
| 0 | Arms extended sideways, palms up | Hang with a wide grip |
| 0.5 | Hands near the shoulders | Pelvis raised under the hands |
| 1 | Return to extension | Return to the hang |

The pull-up keeps the wrists fixed in figure space and leaves the root in place. Supply your own bar if needed. Both movements control arms and fingers. Avoid simultaneous Animator, gesture or IK writes to those joints. Call `figure.Pose(armLift)` once to stop and restore the selected hand presets. Reapply any custom finger pose you need.

The first curl fits a mesh for this figure. Reuse it by sampling successive phases without interleaving `Pose`, `AnimateHands` or outfit changes. To change clothes, stop with `Pose()`, call `Wardrobe.Dress(figure, CharacterPreset.Outfit(1))` for Field, then sample again. The new outfit needs its own fit. Expect different corrections on a covered torso. Inspect deep elbow bends and bulky layers for creases or intersections.

### Driving the arms from another system

- After setting a complete skeleton pose, call `figure.RefreshArms()` to update corrective shapes while keeping joint transforms intact.
- For arms bearing weight, set the new pose, then call `figure.SolveSupportedArms()` once. It adjusts the shoulders while preserving the world transforms from the elbows through the hands and refreshes the shapes.
- With the Animation module, `figure.AddAnimator(controller)` sets up `ArmAnimatorBridge` to refresh corrections in `LateUpdate`. Newly exported Humanoid prefabs carry this component too. The two exercises run on a live `Figure`. Prefab and FBX export do not create animation clips or bake the running Studio cycle.

## Animate hands and fingers

The procedural API drives the 30 finger joints without refitting the figure or the garments (zero garbage per pose step). The rig has 51 joints: 0..20 fully compatible with 1.2.0 (including non-animatable anchors FingersL/TipsL/FingersR/TipsR at 17..20), and the 30 finger joints (21..50) together with the 17 base joints form all 47 Humanoid bones.

```csharp
using PapaNov.Humagen;

var figure = preset.Create(transform);
figure.SetHandPose(HandSide.Left, HandPosePreset.Fist);
figure.TransitionHandPose(HandSide.Right, HandPosePreset.Point, 0.4f);
figure.SetFingerCurl(HandSide.Left, FingerId.Index, 0.8f); // override one finger
figure.AnimateHands(Time.deltaTime); // advance transitions (call every frame)
```

Four presets per hand: `Relaxed` (natural rest cascade, default at `Create`), `Fist` (thumb outside over the curled fingers), `Grip` (32 mm cylinder cradled in the palm) and `Point` (index extended, other fingers folded, thumb pressed aside). Use `SetHandPose(side, from, to, t)` to blend two presets, `SetFingerPose` or `SetFingerCurl` for exact per-finger overrides, `ClearFingerOverride(side, finger)` / `ClearFingerOverrides(side)` / `ResetHandPose(side)` / `ResetHands()` to return to rest, and `HandIdleMotion` for a gentle idle sway. `GetHandPose(side)` returns the current base preset.

Precedence: `Pose()` preserves the current hand pose, it never flattens the fingers. `SetHandPose` sets the base pose immediately; per-finger overrides win over the base pose until cleared or reset. `Animator` drives all 47 bones directly, including the 30 finger joints, without double bending; call `AnimateHands` after the Animator evaluation if you need a procedural correction on top of a clip.

## Export a prefab or FBX

In the window choose **Export > Prefab…**. The prefab has an Animator with the Humanoid Avatar. Meshes, materials, generated textures and the Avatar are stored in `<name> Data.asset` next to it. The prefab keeps the full Humagen shading and needs no runtime fitting.

By default `ExportPrefab` compresses meshes and makes them non-readable (`isReadable = false`) to save memory. To keep meshes readable, choose **Export > Prefab (readable meshes)…** instead, or call `CharacterExport.ExportPrefab(preset, path, keepMeshesReadable: true)` in editor scripts.

**Export > FBX…** needs the Unity FBX Exporter, `com.unity.formats.fbx` 5.0 or later (tested with 5.1.7). Install it from the Unity Registry. Until then the menu item is disabled. The file stores skinned meshes, the skeleton, vertex colours and material slots in the bind T-pose. The kit then imports it as a Humanoid model with the same bone mapping. FBX keeps two UV components per channel, while the kit's shading data uses more. The imported FBX therefore uses default materials. Use the prefab for Humagen shading in Unity and the FBX for other tools. On Linux, the Autodesk FBX SDK needs `libxml2.so.2`. Distributions with only `libxml2.so.16` need a compatible build on the library path. `ExportFbx` writes a binary FBX file.

In editor scripts, call `CharacterExport.ExportPrefab(preset, "Assets/Characters/Hero.prefab")` or `CharacterExport.ExportFbx(preset, "Assets/Characters/Hero.fbx")`.

## Open the studio

1. Start with the settings above. On Linux, check the native runtime requirements below.
2. Open the studio scene and press Play. With the `.unitypackage` it is `Assets/PapaNov/Humagen/Demo/Studio.unity`. With a UPM install, first select **Humagen** in the Package Manager and import the **Demo Studio** sample from its **Samples** tab. The scene is then in `Assets/Samples/Humagen/1.5.0/Demo Studio/Studio.unity`. The studio generates its four models on startup. Allow a few seconds for the initial fit. A landscape Game view at 1600 × 900 works well.
3. Select F47, M65, M70 or F72 at the bottom. The labels identify the original presets. The measurements in the editor reflect your current changes.
4. Select **Full body** to inspect the silhouette or **Portrait** for the face. Use **Rotation** to check the profile and back. Use the hand gesture buttons (**Relaxed**, **Fist**, **Grip**, **Point**) to pose the selected character's hands. See [Arm movements](#arm-movements) for **Curl** and **Pull-up**. In **Lineup**, return the arms to rest for a clear comparison.
5. In **Body**, try height and body mass index. The editor derives mass from both values. **Body blend** interpolates between the two bases. Drag a slider and release it to rebuild the selected figure. Larger outfits can take several seconds to refit. Both the window and the studio keep the previous figure visible while a replacement is prepared. Multiple edits to the same slot are coalesced.
6. In **Face**, use the six quick controls for age, jaw width, cheekbones, nose width, eye spacing and lip volume. Collapse them to reach [the 14 feature groups](#facespec-shape-controls). The **Hair** arrows show the current style and wrap around the full list on any character. In **Outfit**, select a set, then try **Arm lift**. The **Base** option shows the character in underwear only.
7. **Undo** and **Redo** affect model edits, including hairstyle changes and **Random**. **Copy JSON** copies a preset to the clipboard. Save it in a text file to keep it after Play mode. Copy the text back and choose **Paste JSON** to restore the character, including the selected hairstyle. Camera framing, rotation and pose are session controls.

## Create one character in your own scene

Create a script named `ExampleAvatar.cs`, attach it to an empty object at the origin and point a camera at the character from positive Z. If your project uses assembly definitions, add a reference to `PapaNov.Humagen`.

```csharp
using PapaNov.Humagen;
using UnityEngine;

public sealed class ExampleAvatar : MonoBehaviour
{
    Figure figure;
    CharacterFit pending;

    void Start()
    {
        var preset = CharacterPreset.Example(1);
        preset.detail = DetailProfile.Scene;
        preset.build.Height = 1.8f;
        preset.build.Mass = 75f;
        preset.outfit = CharacterPreset.Outfit(0);
        string json = preset.ToJson();
        pending = CharacterPreset.FromJson(json).BeginFit(.1f, transform);
    }

    void Update()
    {
        if (pending != null && pending.Step())
        {
            var previous = figure;
            figure = pending.Take();
            pending = null;
            previous?.Dispose();
        }
        figure?.AnimateFace(Time.deltaTime);
    }

    void OnDestroy()
    {
        pending?.Dispose();
        figure?.Dispose();
    }
}
```

Call `BeginFit`, `Step`, `Take` and `Dispose` on Unity's main thread. Advance once per frame. `Step` returns false during background computations and between main-thread stages. Avoid a busy loop. When ready, `Take` activates the new figure and transfers ownership to you. To cancel, dispose the pending request. Its current worker may finish privately. If a step throws, discard the failed request. Keep the parent alive until the fit completes. Allow memory for both figures during replacement.

On desktop, staged fitting can compute hand contact while drafting clothes. In single-threaded WebGL, the contact solver advances in parts on the main thread. Arm corrections also span several steps. A mesh operation, a solver pass or a synchronous clothing stage can still exceed a frame. Measure time to readiness separately from the longest step and the first gesture or exercise sample.

The studio creates its initial lineup synchronously. The direct methods below are synchronous too. Use Create(parent) for relaxed arms or CreatePosed(armLift, parent) to fit once at the requested angle. Reuse a figure and call figure.Pose(armLift) for later pose changes. Arm lift ranges from 0 to 1. Jackets on narrow shoulders leave extra space at the sides and above the shoulders. Call AnimateFace with elapsed seconds to update the eyes and hair, including after turning the root. Call `Wardrobe.Dress(figure, "wood-coat", "wood-pants", "deck-shoes")` and then `figure.Pose()` for a new fit. Use `Wardrobe.Items` to enumerate IDs and slots. For `plate-carrier` or `orange-pfd` without a shirt, jacket, trousers or suit, Dress supplies thermal wear underneath. DressExact omits the automatic thermal item. Both add plain briefs (`briefs`) when no other garment covers the hips. Empty and missing outfit arrays select the Base look: underwear only. `CharacterPreset.Random` picks only dressed looks. Unknown IDs, duplicate slots and invalid measurements are rejected.

Use `CharacterPreset.Random(seed)` for repeatable variety within one package version. Save the preset JSON to keep a character across updates. Height is 1.50–1.95 metres, BMI is 17–36 kg/m² and frame, muscle and body blend are in [0,1]. The face sliders use [-1,1] except age, which uses [0,1]. Edit `preset.build.Face` for extended controls that persist in JSON. The seed and the extended face axes stay with the preset. Body blend and BMI follow the body when a character is created. For live changes, use `figure.SetFace(spec)`. To keep them, assign `figure.CurrentFace` back to `preset.build.Face` before saving. The 60 stored morph fields include opposing directions of the same control.

Set `preset.build.Face.hair = HairStyle.TwinBraids` before creating a character. For a live figure, copy `figure.CurrentFace`, change its `hair` field, and pass the copy to `figure.SetFace(spec)`. The numeric ID is stored in `build.Face.hair` in preset JSON and in `hair` in standalone `FaceSpec` JSON. `FaceSpec` version 1 keeps the original IDs and accepts values 0–13. Loading JSON restores that explicit choice. All styles can be selected on any face.

| ID | `HairStyle` | Random preference |
|---:|---|---|
| 0 | `Crop` | Male |
| 1 | `Quiff` | Male |
| 2 | `Curls` | Equal |
| 3 | `Ponytail` | Female |
| 4 | `BuzzCut` | Male |
| 5 | `Receding` | Male |
| 6 | `SidePart` | Male |
| 7 | `Pixie` | Female |
| 8 | `Bob` | Female |
| 9 | `LongWaves` | Female |
| 10 | `CurlyShag` | Equal |
| 11 | `TightCoils` | Equal |
| 12 | `TopBun` | Equal |
| 13 | `TwinBraids` | Female |

`CharacterPreset.Random(seed)` weights the styles according to body blend `s` from 0 (male) to 1 (female). Each male-preferred style has weight `3 - 2s`, each female-preferred style has weight `1 + 2s`, and each equal-preference style has weight 2. Every style has a chance of being selected throughout the blend range. Hair follows the head bone. `AnimateFace` also gives `Ponytail` its existing tail motion.

For a facial edit, keep a copy of the previous preset and call `next.TryUpdateFace(figure, previous)`. A true result means the figure is up to date. On false, create a replacement from the new preset and dispose the previous figure. Body and clothing changes require refitting. Schedule these on release of a slider. Avoid rebuilding on every drag event.

### FaceSpec shape controls

Both **Window > Humagen** and **Studio** have a **Face** tab. Collapse **Quick controls** or scroll to reach the 14 groups. Face changes appear as you drag. Release to record one edit. Each group shows how many controls are nonzero. Press **0** to reset one control or **Zero all** beside a group to clear that group. The **Zero all** button beside **Quick controls** resets all 54 additional controls. This leaves the six quick settings and the base shape intact. In the window use Unity Undo. Studio keeps an undo history for each slot.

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

## Lighting

The skin, face, hair and clothing shaders have two lighting presets. Both work in Built-in and URP with the same materials.

- **Scene** is the default. Characters use the main directional light (direction, colour and intensity) with its real-time shadows, additional point and spot lights, light probes or the ambient light, and the reflection probe that covers them, or the sky. They also cast shadows.
- **Studio** is the analytic portrait light of the demo and the Edit Mode window. It is fixed relative to the camera and ignores scene lights and probes.

Select a preset for all characters from code, or add **Humagen > Character Lighting** to a scene. The component applies its preset while enabled and restores the previous one when disabled. The demo selects Studio on start and restores the previous preset on exit. The editor window uses Studio only while drawing its preview.

```csharp
CharacterLighting.Mode = CharacterLightingMode.Scene; // or CharacterLightingMode.Studio
```

- **Built-in:** the base pass adds the brightest directional light with its shadows, light probes or ambient light and the reflection probe. Each additional pixel light adds a pass with its attenuation, cookie and shadows. Raise **Quality > Pixel Light Count** or set a light's Render Mode to Important for more per-pixel lights. Lights rendered as Not Important reach characters only through the probe or ambient term.
- **URP:** characters use the main light with its shadow cascades, additional point and spot lights, light probes and the reflection probe. With the **Forward** rendering path each character receives up to eight additional lights, per pixel or per vertex as set on the URP asset. With **Forward+** characters evaluate every visible light without URP's clustering, which costs more in scenes with many lights. Deferred rendering was not tested.
- Not applied to characters: shadows from additional lights in URP, screen-space shadows (URP renderer feature), light cookies and light layers in URP, reflection probe blending and box projection, lightmaps and SSAO. Other objects receive the characters' shadows from every light that casts shadows.
- Scene lighting writes linear values without the studio's highlight compression. Use HDR with tone mapping for bright lights. Hair strands cast shadows through the same coverage test that clips them.

## Scope and troubleshooting

- Unity Editor and Player were tested on Linux x86-64. The plug-in requires glibc 2.27, GLIBCXX_3.4.21 and CXXABI_1.3.9 or later in addition to Unity's own system requirements.
- The kit also includes Windows x64 (Universal CRT) and macOS universal (Intel and Apple Silicon, deployment target 11) plug-ins. Verification on Linux covered Windows solver calls under Wine and macOS binary inspection. Unity execution on actual Windows and macOS hosts is still pending. The macOS plug-in is ad hoc signed. Plan for signing and notarization when distributing an application.
- For a missing plug-in, check the OS, architecture, native library import settings and host dependencies listed in LICENSES/NativeRuntime.txt. Restart Unity after replacing a native plug-in.
- The studio uses its own lighting. Generated characters face +Z and use metres. Mecanim drives the skeleton. Garments refit only in `Pose`. No physics simulation is provided.
- Keep the entire Resources/Humagen tree. Its shaders, binary data and texture import settings work together. Avoid a second copy in another Resources directory.
- The demo shows selected combinations. Inspect other combinations and extreme poses for intersections. The fitting pass runs on demand and should not run every frame.
