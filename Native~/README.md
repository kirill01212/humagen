# AtelierFace native face solver

This folder holds the C++20 source of `AtelierFace`, the native library that
builds Humagen heads. Unity ignores folders whose names end in `~`, so
the source ships with the package but is never imported or compiled by the
Editor. The package uses the prebuilt binaries in `Plugins/`. Build from this
folder only to audit, modify or port the solver.

## Shipped plug-ins

Verify each file relative to the package root with a SHA-256 utility.

| File | SHA-256 |
|---|---|
| `Plugins/x86_64/libAtelierFace.so` | `19890f71c092b84780fee65ae49271639d97ad528ba5ff0bf6d2249aecfa6564` |
| `Plugins/x86_64/AtelierFace.dll` | `812228bf2b8e8ec2c3d04301deaf3537e4c1140bc976c069a54261e9530cd2bb` |
| `Plugins/macOS/libAtelierFace.dylib` | `1a2c98dcfbb6c613a6db8f5d0b5961024d790271e097b08b28c45b4310968fde` |
| `Plugins/WebGL/libAtelierFace.a` | `0a246632a5e52b311af812193d18978c58bf445d718c3b176fe82a9f433a2c31` |

## What the solver does

The solver reads the MakeHuman HM08 base mesh and facial morph data that the
package stores in its runtime data files. For each face it then:

- sculpts the head from the face parameters in `FaceSpec` (`WLF_Sculpt`),
  including lid, lip, ear, jaw and nose refinements;
- joins the head to the neck of the generated body (`WLF_Join`);
- generates the eyes, lashes, eyebrows, scalp hair, beard and ponytail
  (`WLF_Eyes`, `WLF_Groom`);
- fills the orthographic skin chart used for diffusion and self-occlusion
  (`WLF_Dermis`);
- computes blink blend-shape deltas (`WLF_Pose`).

Unity owns the final mesh, blend shapes and materials. The solver runs on the
CPU, uses only the C++ standard library, starts no threads and has no
rendering pipeline dependency. `Runtime/FaceMesh.cs` calls the ten C exports
(`WLF_Load`, `WLF_Sculpt`, `WLF_Join`, `WLF_Eyes`, `WLF_Groom`, `WLF_Copy`,
`WLF_Normals`, `WLF_Dermis`, `WLF_Pose`, `WLF_Free`) through
`DllImport("AtelierFace")`, or `__Internal` on WebGL.

The `groomed` argument of `WLF_Sculpt` selects the hair detail:
`0` builds the head without hair fibres, `1` full detail, `2` the lighter strand layout used for
`DetailProfile.Scene`.

## Files

`face.cpp` is the only translation unit. It includes the other files.

| File | Contents |
|---|---|
| `face.cpp` | C exports, vertex stream layout, skin chart and blink deltas |
| `math.hpp` | Vector and colour helpers, hash, `FaceSpec` layout |
| `source.hpp` | Reader for the packed little-endian HM08 data |
| `throat.hpp` | Harmonic coordinate between the jaw and the neck boundary |
| `human.hpp` | HM08 morph blending, mouth corners and eyelid protection |
| `mesh.hpp` | Mesh builder (`Tailor`), includes the `.inl` parts below |
| `planes.inl` | Cross-section of the inner lip contact, included by `human.hpp` |
| `features.inl` | Landmark-relative controls on the shared skin nodes before joining the neck and generating the eyes |
| `skin.inl` | Throat fit, neck join, skin charts, lid lines and moisture |
| `brows.inl` | Eyebrow hairs |
| `eyes.inl` | Lids, eyeballs, tear meniscus and lashes |
| `optics.inl` | Cornea, tear film and limbus layers |
| `hair.inl` | Hairline, styles 0–3, beard and style dispatch |
| `hair_pattern.inl` | Temporary HM08 registration surface for the original four haircuts |
| `styles/*.inl` | Styles 4–13, included by the same translation unit |

Crop, Quiff, Curls and Ponytail use the 1.3.0 scalp to select root
triangles, card layers, widths and directions. The original scalp depends
on the first 44 fields, including the landmarks that established its
coordinate frame. Only these four styles evaluate that calibration.
Each tuft follows the corresponding quad of the finished head, even
where the diagonal changed. The solver rotates its local frame, then
applies the hairline, temple and volume controls. The cap still takes
precedence. Facial hair uses the current jaw, lip clearance and neck
binding. Different heads therefore produce different vertex streams.

After shape controls and contour smoothing, `PolishExpression` adjusts resting lid clearance and mouth corners. The eye surfaces and blink motion use these final landmarks.

The first 176 bytes of the native face record match 1.3.0. The additional
40 float32 controls follow `irisRGB` in declaration order. The int32 styling
field `shapeProfile` at offset 336 precedes fourteen manual float32 values
(`browWeight`, `lashWeight`, `lipTint`, `lipPress`,
`lowerMidfaceHeight`, `innerEyeFold`, `jawSquareness`, `columella`,
`hairline`, `templeRecession`, `hairVolume`,
`browThickness`, `browPeak`, `lidSkew`), for 396 bytes in total. Both profiles
share a single protected morph base. The solver adds the 32 morph controls
once, fits the rims, then applies the landmark-relative edits. Missing JSON
extensions default to zero. Version 1 presets can render differently.
WLF_Load checks this stride before WLF_Sculpt can run. WLF_Groom fits
the hairline and volume before computing ribbon tangents and normals.
Replace all plug-ins together with the managed assembly.

## Build

All platforms use the same compiler flags:

```
-std=c++20 -O3 -fvisibility=hidden -fvisibility-inlines-hidden -fwrapv -ffp-contract=off -fno-math-errno
```

`-ffp-contract=off` and `-fwrapv` keep float and integer results independent
of instruction selection. Hidden visibility leaves only the ten `WLF_*`
functions exported. Run the commands below from this folder. Copy the result
to the matching `Plugins` folder of the package (paths below are relative to
this folder) and restart Unity after replacing a native library.

### Linux x86-64

Toolchain: GCC/G++ 15.2.0 and GNU binutils on x86-64 Linux.

```bash
g++ -std=c++20 -O3 -fvisibility=hidden -fvisibility-inlines-hidden -fwrapv \
    -ffp-contract=off -fno-math-errno -fPIC -shared -Wl,-z,defs -Wl,-z,relro,-z,now \
    -o libAtelierFace.so face.cpp
cp libAtelierFace.so ../Plugins/x86_64/libAtelierFace.so
```

`build_linux.sh` runs the same compile into a directory of your choice. The
`.symver` directive in `face.cpp` binds `atan2f` to its baseline glibc version,
so the library runs on glibc 2.27 and later. With GCC 15.2.0
(Ubuntu 15.2.0-16ubuntu1) the result is byte-identical to the shipped
`Plugins/x86_64/libAtelierFace.so` (SHA-256
`19890f71c092b84780fee65ae49271639d97ad528ba5ff0bf6d2249aecfa6564`).

### Windows x64

Toolchain: [Zig 0.15.2](https://ziglang.org/download/0.15.2/) on Linux. No
Windows SDK is needed. Math functions are imported from the system's Universal
CRT, which also prevents calls being folded into a non-UCRT `sincosf` helper.
The import library `umath.lib` is a build input only.

```bash
cat > umath.def <<'EOF'
LIBRARY api-ms-win-crt-math-l1-1-0.dll
EXPORTS
  atan2f
  ceilf
  cosf
  expf
  floorf
  nearbyintf
  sinf
  sqrtf
EOF
zig dlltool -m i386:x86-64 -d umath.def -l umath.lib
zig c++ -target x86_64-windows-gnu -std=c++20 -O3 -fvisibility=hidden \
    -fvisibility-inlines-hidden -fwrapv -ffp-contract=off -fno-math-errno -fmath-errno \
    -shared -s -o AtelierFace.dll face.cpp umath.lib
cp AtelierFace.dll ../Plugins/x86_64/AtelierFace.dll
```

### macOS (universal: Intel and Apple Silicon)

Toolchain: Zig 0.15.2 for compiling (its headers, Apple platform declarations
and LLVM C++ runtime), plus `ld64.lld` and `llvm-lipo` from LLVM/LLD 21. No
Apple SDK is needed. Each slice targets macOS 11.0, exports only the ten C
functions and receives an ad hoc code signature from LLD.

```bash
ZIG=zig                       # path to the zig executable
ZIGDIR=$(dirname "$(command -v $ZIG)")
printf '_WLF_%s\n' Copy Dermis Eyes Free Groom Join Load Normals Pose Sculpt > exports.txt
FLAGS="-std=c++20 -O3 -fvisibility=hidden -fvisibility-inlines-hidden -fwrapv -ffp-contract=off -fno-math-errno"
for pair in x86_64:x86_64 aarch64:arm64; do
  arch=${pair%%:*}; cpu=${pair##*:}
  # Compile with Zig and record its link plan to find face.o and the C++ runtime archives.
  $ZIG c++ -target $arch-macos.11.0 $FLAGS -fPIC -shared -s -v -o $cpu-stage.dylib face.cpp > $cpu-link.txt 2>&1
  objs=$(grep '^zig ld ' $cpu-link.txt | tr ' ' '\n' | grep -E '/(face\.o|libc\+\+abi\.a|libc\+\+\.a)$')
  mkdir -p $cpu
  ld64.lld -arch $cpu -dylib -install_name @rpath/libAtelierFace.dylib \
      -platform_version macos 11.0 15.5 -dead_strip -adhoc_codesign \
      -exported_symbols_list exports.txt -o $cpu/libAtelierFace.dylib \
      $objs "$ZIGDIR/lib/libc/darwin/libSystem.tbd"
done
llvm-lipo -create x86_64/libAtelierFace.dylib arm64/libAtelierFace.dylib -output libAtelierFace.dylib
cp libAtelierFace.dylib ../Plugins/macOS/libAtelierFace.dylib
```

The link plan must list exactly three inputs (`face.o`, `libc++abi.a`,
`libc++.a`). Zig's cache paths differ between machines, so they are read
from each run rather than hard-coded. Distribution outside your own machine
may require proper code signing and notarization.

### WebGL

Toolchain: the Emscripten bundled with Unity 6000.3.29f1, found under the
Editor's `Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten` folder.
The flags are the same plus `-fexceptions`, because Unity links WebGL players
with JavaScript exception catching. The archive is linked statically
(`__Internal`).

```bash
EM=/path/to/Unity/Editor/Data/PlaybackEngines/WebGLSupport/BuildTools/Emscripten
cat > em_config.py <<EOF
LLVM_ROOT = '$EM/llvm'
BINARYEN_ROOT = '$EM/binaryen'
NODE_JS = '$EM/node/node'
CACHE = '$EM/emscripten/cache'
FROZEN_CACHE = True
EOF
export EM_CONFIG=$PWD/em_config.py
python3 $EM/emscripten/em++.py -std=c++20 -O3 -fvisibility=hidden -fvisibility-inlines-hidden \
    -fwrapv -ffp-contract=off -fno-math-errno -fexceptions -c face.cpp -o face.o
python3 $EM/emscripten/emar.py rcs libAtelierFace.a face.o
cp libAtelierFace.a ../Plugins/WebGL/libAtelierFace.a
```

With Unity 6000.3.29f1 on Linux the result is byte-identical to the shipped
`Plugins/WebGL/libAtelierFace.a` (SHA-256
`0a246632a5e52b311af812193d18978c58bf445d718c3b176fe82a9f433a2c31`).
Mesh counts match the desktop libraries. Vertex positions can differ in the
last float digits because the C math library differs.

## License

The solver source is part of Humagen and is released under
GPL-3.0-only with the additional permission in `LICENSE-EXCEPTION.md`, or a
commercial license from Papa NOV, like the rest of the package. See [`../LICENSE`](../LICENSE),
[`../LICENSE-EXCEPTION.md`](../LICENSE-EXCEPTION.md) and
[`../COMMERCIAL-LICENSE.md`](../COMMERCIAL-LICENSE.md). It contains no third-party
source code. The `Grain` hash in `math.hpp` uses the golden-ratio multiplier
and one multiplier from the public-domain hash-prospector `lowbias32` hash.
The MakeHuman data the solver reads is CC0 1.0 and ships separately in the
package. The compiled binaries contain compiler runtime portions. Their
notices are in `../THIRD-PARTY-NOTICES.md` and `../LICENSES/NativeRuntime.txt`.
