#pragma once
#include "human.hpp"
#include "throat.hpp"
namespace wlface {
struct Tailor {
    const Source &Data;
    const Throat &throat;
    FaceSpec face;
    Human human;
    bool groomed, hat, scene;
    Color SkinTint, Fibre;
    vector<Vec> vertices, normals, smooth, shape, before;
    vector<int> triangles, sources, map;
    vector<Binding> nodeWeight, weights;
    vector<Pixel> colors;
    struct SkinSample {
        Color pigment;
        float undercoat;
    };
    vector<SkinSample> skin;
    // Lateral movement of each node caused by a positive foreheadWidth.
    // Empty otherwise. The hair roots stay on the neutral surface, so the
    // painted undercoat subtracts it to end at the same margin.
    vector<float> foreheadShift;
    vector<Attr> detail, anatomy;
    Vec centres[2];
    float depth[2];
    int skinCount, skinIndices;
    struct Panel {
        int a, b, c;
    };
    vector<Panel> panels;
    // Single hairs (lashes, brows, stubble) are narrower than a pixel in
    // every game view. Keep the half-width vector of each pair of ribbon
    // vertices: the shader turns the strip to the eye and holds its width
    // at one pixel, trading the lost width for coverage.
    static constexpr float Lash = 7, Brow = 7.2f, Bristle = 7.4f;
    vector<std::pair<int, Vec>> strands;
    // UV3 (centreline tangent) for the scalp undercoat shell (kind
    // 8.35): the shell is a single triangle soup, so its flow tangent
    // cannot be recovered from vertex pairs and is stored directly.
    vector<std::pair<int, Vec>> shellTangents;
    Tailor(const Source &data, const Throat &neck, const FaceSpec &spec, int hair, bool cap)
        : Data(data), throat(neck), face(spec), human(data, spec), groomed(hair != 0), hat(cap), scene(hair == 2),
          SkinTint(Dye(spec.skinRGB, .24f)), Fibre(Dye(spec.hairRGB, .195f)), smooth(data.male.size()),
          map(data.uv.size() / 2), nodeWeight(data.male.size()), skin(data.male.size()) {
        int reserve = groomed ? 42000 : 6200;
        vertices.reserve(reserve);
        colors.reserve(reserve);
        weights.reserve(reserve);
        detail.reserve(reserve);
        anatomy.reserve(reserve);
        shape.reserve(reserve);
        triangles.reserve(reserve * 3);
        panels.reserve(8600);
        sources.reserve(4600);
    }
#include "features.inl"
#include "skin.inl"
#include "brows.inl"
#include "eyes.inl"
#include "hair.inl"
#include "styles/04_BuzzCut.inl"
#include "styles/05_Receding.inl"
#include "styles/06_SidePart.inl"
#include "styles/07_Pixie.inl"
#include "styles/08_Bob.inl"
#include "styles/09_LongWaves.inl"
#include "styles/10_CurlyShag.inl"
#include "styles/11_TightCoils.inl"
#include "styles/12_TopBun.inl"
#include "styles/13_TwinBraids.inl"
    void Eyes() {
        HumanEye(-1);
        HumanEye(1);
        BindEyelids();
        anatomy.resize(vertices.size());
    }
};
} // namespace wlface
