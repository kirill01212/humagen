# Humagen — Procedural Characters for Unity

Free, open-source (GPL-3.0) runtime character generator for Unity 6. Describe a person with physical measurements, shape the face, pick a hairstyle and an outfit, and the kit builds skinned, rigged meshes with clothing fitted to that exact body. It works in Play mode, in an Edit Mode window and in player builds.

**[Try the browser demo](https://papanov.dev/demo/)** on the [Papa NOV studio site](https://papanov.dev/) (WebGL, about 170 MB download, desktop browser with WebGL 2 recommended).

![Four generated characters in the demo studio](Documentation~/images/lineup.jpg)

| | |
|---|---|
| ![Edit Mode window](Documentation~/images/editor.jpg) | ![Faces and hairstyles](Documentation~/images/faces.jpg) |
| ![Thermal suit on two body types](Documentation~/images/bodies.jpg) | ![Scene lighting in Built-in and URP](Documentation~/images/lighting.jpg) |

## Features

- **Measured bodies.** Height, body mass index, muscle, frame, shoulder width and a blend between the female and male bases. Mass is derived from height and BMI.
- **Faces.** A face model with 60 morph fields behind controls for age, jaw, cheekbones, nose, eyes, lips and more; skin detail, eyes and eyebrows, four hairstyles. A native solver builds the head and joins it to the neck.
- **Clothing that fits.** Procedural garment patterns are cut and relaxed on each body: everyday wear, field uniform with plate carrier, thermal base layer, wetsuit, life vest and more. Layers are fitted against the body and each other to avoid clipping; the fit follows the arm pose.
- **Edit Mode window.** *Window > Humagen*: edit body, face and outfit, undo/redo, random characters, save and load JSON presets.
- **Unity Humanoid.** Every character gets a Humanoid Avatar, so standard Mecanim clips play on it.
- **Export.** Prefab with all generated meshes and materials, or FBX through Unity's FBX Exporter.
- **Demo studio.** A Play mode scene with four editable characters, camera framings and drag-to-rotate. The same scene is the browser demo.
- **Render pipelines.** Built-in and Universal (URP 17.3). Characters follow scene lights, shadows, light probes and reflection probes.
- **Background fitting.** Refits run in stages off the main thread on desktop. The previous character stays visible until the replacement is ready.

## Requirements

- Unity **6000.3.29f1** or a later 6000.x release (developed and tested with 6000.3.29f1).
- Built-in Render Pipeline or Universal Render Pipeline 17.3.
- Desktop editor and players: Linux x86-64 (tested, glibc 2.27+), Windows x64 and macOS Intel/Apple Silicon (native binaries included, not yet tested in Unity on those systems).
- WebGL: works in the browser demo build; see [Limitations](#limitations).
- Modules: IMGUI and JSON Serialization (installed automatically). Animation is optional and enables the Humanoid API. FBX export needs `com.unity.formats.fbx` 5.0+.
- Installing from a git URL needs [Git](https://git-scm.com/) on your PATH.

## Installation

### Option A: Unity Package Manager (git URL)

1. Open **Window > Package Management > Package Manager**.
2. Click **+ > Install package from git URL...**
3. Enter `https://github.com/kirill01212/humagen.git` and click **Install**.

To pin a version, append a tag: `https://github.com/kirill01212/humagen.git#v1.0.0`. Or add the line to `Packages/manifest.json`:

```json
"com.papanov.humagen": "https://github.com/kirill01212/humagen.git#v1.0.0"
```

The package appears as **Humagen** under *Packages*. To get the demo scene, select **Humagen** in the Package Manager, open the **Samples** tab and click **Import** next to **Demo Studio**. The scene is then `Assets/Samples/Humagen/1.0.0/Demo Studio/Studio.unity`.

### Option B: .unitypackage

Download `Humagen-<version>.unitypackage` from the [Releases](https://github.com/kirill01212/humagen/releases) page and choose **Assets > Import Package > Custom Package...**. Import everything. The kit lands in `Assets/PapaNov/Humagen`, the demo scene is `Assets/PapaNov/Humagen/Demo/Studio.unity`.

Use one installation method per project, not both.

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

If your scripts use assembly definitions, reference `PapaNov.Humagen`. The full guide covers presets, wardrobe IDs, staged fitting, Humanoid animation, export and lighting: [Documentation/QuickStart.md](Documentation/QuickStart.md).

## Running the tests

The package ships 132 EditMode test cases (presets, fitting of every garment, faces, the base layer and the studio panel; a full run takes several minutes). To run them in your project, add the Test Framework and mark the package as testable in `Packages/manifest.json`:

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
- WebGL has no background threads: fitting runs on the main thread, so the page pauses briefly during a refit. Copy/Paste JSON in the browser uses an in-page buffer. Mobile browsers were only tested by emulation; the demo needs a large download and a lot of memory.
- URP: no additional-light shadows, light cookies, light layers, probe blending or box projection on characters. Deferred rendering was not tested.
- Clothing follows the skeleton through linear skinning during animation; deep knee bends and large neck turns show the usual skinning creases. Clavicles, fingers, toes, eyes and jaw are not part of the Humanoid mapping.
- FBX export stores geometry, skeleton, vertex colours and material slots; the kit's own shading needs the prefab export.
- Exported prefabs are large (a Scene detail character is about 28–45 MB).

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
