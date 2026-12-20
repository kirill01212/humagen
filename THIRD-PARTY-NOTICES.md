# Third-party notices

Humagen is project code by Papa NOV under GPL-3.0-only with an additional permission for Unity and platform components (`LICENSE`, `LICENSE-EXCEPTION.md`), or under a commercial license (`COMMERCIAL-LICENSE.md`). All third-party parts listed here are under terms compatible with GPL-3.0: CC0 1.0, MIT, Apache-2.0 WITH LLVM-exception and ZPL-2.1, plus GCC runtime code under the GCC Runtime Library Exception. It also contains processed third-party data under CC0 1.0 and compiler runtime portions inside the native face solver. Their notices follow and must be kept with copies of the package. `Third-Party Notices.txt` holds the same notices as plain text for the `.unitypackage`. The file-level register is `LICENSES/Files.txt`, input hashes are in `LICENSES/Sources.txt`, the CC0 dedication is `LICENSES/CC0-1.0.txt` and the native runtime notices are `LICENSES/NativeRuntime.txt`.

```text
Humagen | Third-Party Notices

See LICENSES/Files.txt for file assignments, LICENSES/Sources.txt for input
hashes and LICENSES/CC0-1.0.txt for the CC0 1.0 Universal dedication.
The inputs listed below are used under CC0. Project code, integration and
processing are separate contributions. This notice adds no license terms.

MakeHuman Community
The HM08 base and UVs, rig weights, body and facial targets come from
revision a8bc2d54ff0ac92e78ff71431b1023eda42bf482. The base mesh credits
Data Collection AB, Joel Palmius and Jonas Hauquier. Only selected data
was converted for use by the runtime. The body and head share Human.bytes.
Related data files are Pattern.bytes, Physique.bytes, Grip.bytes, HandRig.bytes,
BreastTargets.bytes and FaceBases.bytes. The FaceSpec base face shares european, african and eastAsian
correspond to the MakeHuman targets named caucasian, african and asian.
The head and hand textures use the system skin inputs
middleage_caucasian_male and young_caucasian_female. The head maps are
repacked and the hand maps retain only the hand regions and their margins.
No MakeHuman application or add-on code is included.
https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/LICENSE.md
https://static.makehumancommunity.org/about/license.html
https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html

Poly Haven
Cotton Jersey, Denim Fabric, Rough Linen and Brown Leather maps were
processed into Textile.png and TextileSurface.png.
https://polyhaven.com/a/cotton_jersey
https://polyhaven.com/a/denim_fabric
https://polyhaven.com/a/rough_linen
https://polyhaven.com/a/brown_leather
https://polyhaven.com/license

Katsukagi, 3DTextures.me
Fabric Nylon Weave 001 provides base color, height and roughness for
Carrier/FieldDye.png, Carrier/FieldNormal.png, Woodland/UniformDye.png and
Woodland/UniformNormal.png. Cutting patterns and hardware are project work.
https://3dtextures.me/2020/06/11/fabric-nylon-weave-001/
https://3dtextures.me/about/

Runtime dependencies
AtelierFace is a project-built native face solver for Linux x86-64,
Windows x64 and macOS (Intel and Apple Silicon). The WebGL build links the
same project code as Plugins/WebGL/libAtelierFace.a, compiled with Unity's
bundled Emscripten; it embeds libc++ header code under Apache-2.0 WITH
LLVM-exception and Unity links the Emscripten runtime into WebGL players.
See LICENSES/NativeRuntime.txt
for compiler support notices, runtime terms and host dependencies. Linux
requires glibc 2.27 or later. The demo uses Unity's IMGUI
font. Unity components and the shader includes UnityCG.cginc, UnityLightingCommon.cginc and AutoLight.cginc are provided
by the host editor or player. No font, external service or runtime model
download is required.
```

## WebGL solver and browser demo

`Plugins/WebGL/libAtelierFace.a` is the project's face solver compiled to WebAssembly object code with the Emscripten toolchain bundled with Unity 6000.3.29f1. It contains project code and inline template code from the LLVM libc++ headers (Apache-2.0 WITH LLVM-exception, whose exception covers object code embedded by compilation). Unity links the Emscripten C/C++ runtime (MIT / University of Illinois NCSA) when you build a WebGL player.

The browser demo on the project site is a Unity WebGL player build of the demo scene. Unity's WebGL runtime and the linked Emscripten runtime are part of that build only, not of this package.
