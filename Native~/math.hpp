#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <stdexcept>
#include <vector>

namespace wlface {
using std::vector;
constexpr float PI = 3.14159265358979323846f;
constexpr float Tau = 2 * PI;
inline float Clamp(float v, float l, float h) {
    return std::clamp(v, l, h);
}
inline float Clamp01(float v) {
    return Clamp(v, 0, 1);
}
inline float InverseLerp(float a, float b, float t) {
    return a == b ? 0 : Clamp01((t - a) / (b - a));
}
inline float Smooth(float a, float b, float x) {
    float t = Clamp01((x - a) / (b - a));
    return t * t * (3 - 2 * t);
}
inline float Bell(float x, float width) {
    float t = x / width;
    return std::exp(-t * t);
}
inline float Sign(float x) {
    return x < 0 ? -1 : 1;
}
inline float Grain(int seed) {
    uint32_t a = uint32_t(seed) * 0x9e3779b9u;
    a = (a ^ (a >> 16)) * 0x7feb352du;
    return (a ^ (a >> 15)) * (1.f / 4294967296.f);
}
struct Vec {
    float x, y, z;
    constexpr Vec(float x = 0, float y = 0, float z = 0) : x(x), y(y), z(z) {}
    Vec operator+(Vec a) const { return {x + a.x, y + a.y, z + a.z}; }
    Vec operator-(Vec a) const { return {x - a.x, y - a.y, z - a.z}; }
    Vec operator*(float s) const { return {x * s, y * s, z * s}; }
    Vec operator/(float s) const { return {x / s, y / s, z / s}; }
    void operator+=(Vec a) { *this = *this + a; }
    void operator-=(Vec a) { *this = *this - a; }
    void operator*=(float a) { *this = *this * a; }
    bool operator==(Vec b) const { return (*this - b).length2() < 1.e-10f; }
    float length2() const { return x * x + y * y + z * z; }
    float length() const { return std::sqrt(length2()); }
    Vec unit() const {
        float s = length();
        return s > 1.e-5f ? *this / s : Vec{};
    }
};
constexpr Vec up(0, 1, 0), forward(0, 0, 1), back(0, 0, -1), right(1, 0, 0);
inline Vec operator*(float s, Vec v) {
    return v * s;
}
inline Vec Cross(Vec a, Vec b) {
    return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x};
}
inline float Dot(Vec a, Vec b) {
    return a.x * b.x + a.y * b.y + a.z * b.z;
}
inline Vec ProjectOnPlane(Vec a, Vec n) {
    return n.length2() > 0 ? a - n * (Dot(a, n) / n.length2()) : a;
}
inline float Min(float a, float b) {
    return std::min(a, b);
}
inline float Max(float a, float b) {
    return std::max(a, b);
}
inline Vec Min(Vec a, Vec b) {
    return {Min(a.x, b.x), Min(a.y, b.y), Min(a.z, b.z)};
}
inline Vec Max(Vec a, Vec b) {
    return {Max(a.x, b.x), Max(a.y, b.y), Max(a.z, b.z)};
}
template <class T> T Lerp(T a, T b, float t) {
    return a + (b - a) * Clamp01(t);
}
inline float Lerp(float a, float b, float t) {
    return a + (b - a) * Clamp01(t);
}
struct Color {
    float r, g, b, a;
};
inline Color Lerp(Color a, Color b, float t) {
    return {Lerp(a.r, b.r, t), Lerp(a.g, b.g, t), Lerp(a.b, b.b, t), Lerp(a.a, b.a, t)};
}
inline Color Dye(int rgb, float gloss) {
    return {(rgb >> 16) / 255.f, ((rgb >> 8) & 255) / 255.f, (rgb & 255) / 255.f, gloss};
}
inline Color Shade(Color c, float s) {
    return {c.r * s, c.g * s, c.b * s, c.a};
}
struct Pixel {
    uint8_t r, g, b, a;
    static uint8_t channel(float v) { return uint8_t(std::nearbyint(Clamp01(v) * 255)); }
    Pixel(Color c) : r(channel(c.r)), g(channel(c.g)), b(channel(c.b)), a(channel(c.a)) {}
    operator Color() const { return {r / 255.f, g / 255.f, b / 255.f, a / 255.f}; }
};
struct Attr {
    float x, y, z, w;
};
struct Binding {
    float weight0, weight1, w2, w3;
    int boneIndex0, boneIndex1, b2, b3;
};
enum class J : int { Neck = 3, Head = 4 };
inline Binding Pair(J a, J b, float t) {
    t = Clamp01(t);
    if (t > .5f) {
        std::swap(a, b);
        t = 1 - t;
    }
    return {1 - t, t, 0, 0, int(a), int(b), 0, 0};
}
enum class HairStyle : int {
    Crop = 0, Quiff = 1, Curls = 2, Ponytail = 3,
    BuzzCut = 4, Receding = 5, SidePart = 6, Pixie = 7,
    Bob = 8, LongWaves = 9, CurlyShag = 10, TightCoils = 11,
    TopBun = 12, TwinBraids = 13
};
enum class BeardStyle : int { Shaved, Stubble, Moustache, Full };
// Blittable FaceSpec v1. The packed target order places age before square.
struct FaceSpec {
    int version, seed;
    float sex, bmi, european, african, eastAsian;
    float jaw, chin, cheekbones, nose, noseWidth, eyeSpacing, eyeSize, brows, lips, ears, forehead, eyeTilt;
    float jawAngle, jawDrop, projection, underbite, cleft, cheekHollow, cheekVolume, cheekHeight;
    float temple, fullness, mouthDepth, mouthWidth, corners, browDepth, eyeBag, lidFold;
    float square, rectangular, diamond, age;
    HairStyle hair;
    BeardStyle beard;
    int skinRGB, hairRGB, irisRGB;
    float faceBreadth, midfaceHeight, faceTaper;
    float foreheadSlope, foreheadWidth;
    float browAngle, browArch;
    float eyeDepth, eyeLevel, eyeWidth, lidOpening, lidHood;
    float noseLength, noseProjection, bridgeWidth, bridgeHeight, noseHump, tipAngle, tipWidth, nostrilFlare;
    float cheekProjection, cheekPadWidth;
    float upperLipHeight, lowerLipHeight, cupidsBow, mouthLevel, philtrumDepth;
    float chinTaper, chinPad;
    float jawWidth, jawCornerDepth, jawLineCurve;
    float earHeight, earSpread, earLobe;
    float submentalFullness;
    float noseOffset, cornerSkew;
    float jowlFullness, nasolabialDepth;
    int shapeProfile;
    float browWeight, lashWeight, lipTint, lipPress;
    float lowerMidfaceHeight, innerEyeFold, jawSquareness, columella;
    float hairline, templeRecession, hairVolume;
    float browThickness, browPeak, lidSkew;
};
static_assert(offsetof(FaceSpec, faceBreadth) == 176);
static_assert(offsetof(FaceSpec, shapeProfile) == 336);
static_assert(offsetof(FaceSpec, hairline) == 372);
static_assert(offsetof(FaceSpec, browThickness) == 384);
static_assert(offsetof(FaceSpec, lidSkew) == 392);
static_assert(sizeof(FaceSpec) == 99 * 4 && sizeof(Binding) == 32 && sizeof(Vec) == 12);
} // namespace wlface
