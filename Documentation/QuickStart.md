# Humagen documentation

Create a clothed character from physical measurements, change facial features and fit an outfit. The kit creates skinned meshes at runtime.

## Install and select a render pipeline

Install the kit into Unity **6000.3.29f1** or a later 6000.x release in one of two ways: add it in **Window > Package Management > Package Manager** with **+ > Install package from git URL...**, or import the entire `Assets/PapaNov` folder from the `.unitypackage`. Keep Unity's IMGUI, JSON serialization and Animation modules enabled. Without Animation the kit compiles without its Humanoid API. The demo and editor use the project's active render pipeline. No material conversion is needed. Try 4× MSAA for smoother hair edges.

- **Built-in** works without SRP packages. To switch back, set the render pipeline asset to **None** in **Edit > Project Settings > Quality** for each quality level, then clear **Default Render Pipeline** in **Project Settings > Graphics**.
- **Universal** uses the Universal Renderer. In a new Universal 3D project use its existing URP asset. To switch a Built-in project, install **Universal RP** from the Unity Registry in **Window > Package Management > Package Manager** (tested with 17.3.0). Choose **Assets > Create > Rendering > URP Asset (with Universal Renderer)**. Assign the asset in **Project Settings > Graphics > Default Render Pipeline**. In **Quality** use the same asset or clear each override to inherit it. Set MSAA on the URP asset.
- Reopen the demo and the editor window after changing pipelines. Graphics and Quality settings affect your entire project. Check unrelated materials separately. Skin, face, hair and clothing follow the scene's lights by default. See [Lighting](#lighting) for the studio preset. Tested combinations are Built-in with Gamma and URP with Linear.

## Save a character in Edit Mode

1. Choose **Window > Humagen**. The preview runs in its own scene. Your active scene stays unchanged.
2. Select an example or click **Random**. Change **Body**, **Face** and **Outfit**. Release a slider to apply the fit. Use Unity's **Edit > Undo** and **Redo** to step through character edits.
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

Garment fitting runs in `figure.Pose(armLift)`. During animation, clothing and hair follow the skeleton through skinning only. Deep knee bends and large combined neck turns show the usual creases of linear skinning. Check your own clips at their extreme frames.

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

In the window choose **Export > Prefab…**. The prefab has an Animator with the Humanoid Avatar. Meshes, materials, generated textures and the Avatar are stored in `<name> Data.asset` next to it. The prefab keeps the full Humagen shading and needs no runtime fitting. A Scene detail character takes about 10–21 MB, Portrait about 12–26 MB.

By default `ExportPrefab` compresses meshes and makes them non-readable (`isReadable = false`) to save memory. To keep meshes readable, choose **Export > Prefab (readable meshes)…** instead, or call `CharacterExport.ExportPrefab(preset, path, keepMeshesReadable: true)` in editor scripts.

**Export > FBX…** needs the Unity FBX Exporter, `com.unity.formats.fbx` 5.0 or later (tested with 5.1.7). Install it from the Unity Registry. Until then the menu item is disabled. The file stores skinned meshes, the skeleton, vertex colours and material slots in the bind T-pose. The kit then imports it as a Humanoid model with the same bone mapping. FBX keeps two UV components per channel, while the kit's shading data uses more. The imported FBX therefore uses default materials. Use the prefab for Humagen shading in Unity and the FBX for other tools. On Linux, the Autodesk FBX SDK needs `libxml2.so.2`. Distributions with only `libxml2.so.16` need a compatible build on the library path. `ExportFbx` writes a binary FBX file.

In editor scripts, call `CharacterExport.ExportPrefab(preset, "Assets/Characters/Hero.prefab")` or `CharacterExport.ExportFbx(preset, "Assets/Characters/Hero.fbx")`.

## Open the studio

1. Start with the settings above. On Linux, check the native runtime requirements below.
2. Open the studio scene and press Play. With the `.unitypackage` it is `Assets/PapaNov/Humagen/Demo/Studio.unity`. With a git URL install, first select **Humagen** in the Package Manager and import the **Demo Studio** sample from its **Samples** tab. The scene is then in `Assets/Samples/Humagen/<version>/Demo Studio/Studio.unity`. The studio generates its four models on startup. Allow a few seconds for the initial fit. A landscape Game view at 1600 × 900 works well.
3. Select F47, M65, M70 or F72 at the bottom. The labels identify the original presets. The measurements in the editor reflect your current changes.
4. Select **Full body** to inspect the silhouette or **Portrait** for the face. Use **Rotation** to check the profile and back. Use the hand gesture buttons (**Relaxed**, **Fist**, **Grip**, **Point**) to pose the selected character's hands. In **Lineup**, return the arms to rest for a clear comparison.
5. In **Body**, try height and body mass index. The editor derives mass from both values. **Body blend** interpolates between the two bases. Drag a slider and release it to rebuild the selected figure. Larger outfits can take several seconds to refit. Both the window and the studio keep the previous figure visible while a replacement is prepared. Multiple edits to the same slot are coalesced.
6. In **Face**, change age, jaw width, cheekbones, nose width, eye spacing or lip volume. In **Outfit**, select a set, then try **Arm lift**. The **Base** option shows the character in underwear only.
7. **Undo** and **Redo** affect model edits, including **Random**. **Copy JSON** copies a preset to the clipboard. Save it in a text file to keep it after Play mode. Copy the text back and choose **Paste JSON** to restore the character. Camera framing, rotation and pose are session controls.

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

The studio creates its initial lineup synchronously. The direct methods below are synchronous too. Use Create(parent) for relaxed arms or CreatePosed(armLift, parent) to fit once at the requested angle. Reuse a figure and call figure.Pose(armLift) for later pose changes. Arm lift ranges from 0 to 1. Jackets on narrow shoulders leave extra space at the sides and above the shoulders. Call AnimateFace with elapsed seconds to update the eyes and hair, including after turning the root. Call `Wardrobe.Dress(figure, "wood-coat", "wood-pants", "deck-shoes")` and then `figure.Pose()` for a new fit. Use `Wardrobe.Items` to enumerate IDs and slots. For `plate-carrier` or `orange-pfd` without a shirt, jacket, trousers or suit, Dress supplies thermal wear underneath. DressExact omits the automatic thermal item. Both add plain briefs (`briefs`) when no other garment covers the hips. Empty and missing outfit arrays select the Base look: underwear only. `CharacterPreset.Random` picks only dressed looks. Unknown IDs, duplicate slots and invalid measurements are rejected.

Use `CharacterPreset.Random(seed)` for repeatable variety. Height is 1.50–1.95 metres, BMI is 17–36 kg/m² and frame, muscle and body blend are in [0,1]. The face sliders use [-1,1] except age, which uses [0,1]. Edit `preset.build.Face` for extended controls that persist in JSON. The seed and the extended face axes stay with the preset. Body blend and BMI follow the body when a character is created. For live changes, use `figure.SetFace(spec)`. To keep them, assign `figure.CurrentFace` back to `preset.build.Face` before saving. The 60 stored morph fields include opposing directions of the same control.

For a facial edit, keep a copy of the previous preset and call `next.TryUpdateFace(figure, previous)`. A true result means the figure is up to date. On false, create a replacement from the new preset and dispose the previous figure. Body and clothing changes require refitting. Schedule these on release of a slider. Avoid rebuilding on every drag event.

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
