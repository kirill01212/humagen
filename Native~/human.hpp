#pragma once
#include "source.hpp"
namespace wlface {
struct Human {
    const Source &Data;
    vector<Vec> p;
    static constexpr int Paired = 28;
    Human(const Source &data, const FaceSpec &f) : Data(data), p(data.male.size()) {
        float axes[32];
        std::memcpy(axes, &f.jaw, 28 * sizeof(float));
        axes[28] = f.age;
        axes[29] = f.square;
        axes[30] = f.rectangular;
        axes[31] = f.diamond;
        float sex = f.sex, bmi = f.bmi, mass = (bmi - 24) / (bmi < 24 ? 7 : 12);
        // Blend relative to the corresponding HM08 neutral in source
        // units. Keep the rig and the size of the body fixed.
        for (int j = 0; j < Data.ids.size(); j++) {
            int i = Data.ids[j];
            Vec a = Data.male[i], b = Data.female[i];
            auto Weighted = [&](int axis, int slot) {
                const auto &x = Data.bases[axis];
                const auto &y = Data.bases[axis + 1];
                int k = slot * 3;
                return Vec(x[k] * f.african + y[k] * f.eastAsian, x[k + 1] * f.african + y[k + 1] * f.eastAsian,
                           x[k + 2] * f.african + y[k + 2] * f.eastAsian) *
                       .0001f;
            };
            // The internal returns meet on a submillimetre arc.
            // Carry the cheek displacement through the commissure as
            // one translation to preserve the gaps between its six rows.
            auto local = (a - Vec(0, 9.3003f, .51f)) * .101f;
            float corner = Lobe(std::abs(local.x) - .022f, .015f) * Lobe(local.y + .182f, .016f) *
                           Lobe(local.z - .095f, .021f);
            auto Delta = [&](int axis) {
                auto outer = Weighted(axis, j);
                if (corner <= 0) return outer;
                int anchorIndex =
                    std::lower_bound(Data.ids.begin(), Data.ids.end(), a.x < 0 ? 430 : 7190) - Data.ids.begin();
                auto anchor = Weighted(axis, anchorIndex);
                return Lerp(outer, anchor, corner);
            };
            a = (a + Delta(0) - Vec(0, 9.3003f, .51f)) * .101f;
            b = (b + Delta(2) - Vec(0, 7.8643f, .42f)) * .107f;
            p[i] = Lerp(a, b, sex) + up * 1.78f;
        }
        for (int k = 0; k < 2; k++) {
            float w = (k == 0 ? 1 - sex : sex) * std::abs(mass) * .61f * .00001f;
            if (w == 0) continue;
            const auto &delta = Data.macro[4 * k + (mass > 0 ? 3 : 2)];
            for (int i : Data.ids) {
                int j = 3 * i;
                p[i] += Vec(delta[j], delta[j + 1], delta[j + 2]) * w;
            }
        }
        for (int k = 0; k < 32; k++) {
            float value = axes[k];
            // Continuous compression at the ends. Keep the slope positive
            // even at +/-1, unlike a clamp on the original morph target.
            float scale = .90f;
            switch (k) {
            case 1:
                scale = .36f;
                break;
            case 12:
            case 15:
            case 25:
                scale = .41f;
                break;
            case 13:
            case 14:
            case 16:
            case 26:
            case 27:
                scale = .68f;
                break;
            case 19:
            case 20:
            case 21:
            case 29:
            case 30:
            case 31:
                scale = .58f;
                break;
            }
            float u = std::abs(value);
            // HM08's lip-volume decrease collapses the vermilion to a line
            // well before -1. Ease the thin end; keep the full range positive.
            if (k == 8 && value < 0) u *= .55f;
            auto Weight = [scale](float t) { return t * scale / (scale + (1 - scale) * t) * .0000104f; };
            float w = Weight(u);
            if (w == 0) continue;
            // At the small end of the ear target the back of the helix
            // can pass through the concha. Keep the full height excursion
            // and ease the contraction across the folded cartilage only.
            float radial = w;
            if (k == 9 && value < -.5f) {
                float excess = u - .5f;
                radial = Weight(.5f + excess / (1 + 6 * excess));
            }
            const auto &delta = Data.feature[k < Paired ? 2 * k + (value > 0 ? 1 : 0) : Paired + k];
            for (int i = 0; i < delta.size(); i += 4)
                p[delta[i]] += Vec(delta[i + 1] * radial, delta[i + 2] * w, delta[i + 3] * radial);
        }
        // The six bases already encode the sex blend. After accumulating
        // the morphs once, constrain only the mouth and mobile eye margins.
        LipContact();
        RestingLids(f);
        FinishRims(f);
        RollLips(f.cupidsBow);
    }
    void RollLips(float bow);

    // One arc for the outer rim and both inner returns. Begin the
    // descent near the midline so a lowered corner does not leave a
    // flat shelf in the middle. Locate the tubercle by mouth width.
    static float LipArc(float mid, float corner, float t, float bow) {
        float u = Smooth(.16f, 1.f, t);
        float rise = .00062f + .00065f * bow;
        return Lerp(mid, corner, u) + rise * Lobe(t - .37f, .31f);
    }

    // Maintain thickness on the inner lip returns and a crease
    // outside the upper tarsal plate when the fold is very low.
    void FinishRims(FaceSpec f) {
        for (int k : Data.contours) {
            auto q = p[k];
            float cleft = Lobe(std::abs(q.x) - .008f, .011f) * Lobe(q.y - p[5214].y, .012f) *
                          Lobe(q.z - p[5214].z, .014f);
            p[k].z += .00046f * f.cleft * cleft;
        }
        for (int s = -1; s <= 1; s += 2)
            for (int j = 1; j < 14; j++) {
                auto Node = [&](int row) { return Data.Lid(s, j, row); };
                int bottom = Data.Lid(s, 28 - j, 3);
                float middle = Smooth(1, 5, j) * Smooth(13, 9, j);
                float h = (p[Node(3)].y - p[bottom].y) * .5f;
                float open = Max(0, .0027f * middle - h);
                for (int r = 0; r < 10; r++)
                    p[Node(r)].y += open * (1 - Smooth(3, 10, r));
                auto lo = p[Node(4)];
                auto hi = p[Node(9)];
                for (int r = 5; r <= 8; r++) {
                    int k = Node(r);
                    auto roll = Lerp(lo, hi, (r - 4) * .20f);
                    float bump = r == 7 ? -.00059f : r == 8 ? .00041f : .00023f;
                    p[k].y = Lerp(p[k].y, roll.y, .83f * middle);
                    p[k].z = Lerp(p[k].z, roll.z + bump, .37f * middle);
                }
            }
        for (int s = -1; s <= 1; s += 2) {
            // Spread a compressed inner return over its adjacent
            // nodes before fitting the mobile outer margin.
            int k = Data.Lid(s, 27, 0);
            auto end = p[Data.Lid(s, 0, 0)];
            auto next = p[Data.Lid(s, 26, 0)];
            p[k] = Lerp(p[k], .5f * (end + next), Smooth(.00016f, 0, end.y - p[k].y));
        }
        // Six consecutive rings, from the vermilion into the mouth.
        // Constrain each wall relative to the arc through the two
        // commissures. Do not weld the lips together.
        float mid = .5f * (p[468].y + p[494].y);
        for (int side = -1; side <= 1; side += 2) {
            auto Corner = [&](int j) { return side < 0 ? j : (38 - j) % 38; };
            auto tip = p[Mouth[1][Corner(12)]];
            for (int j = 0; j <= 19; j++) {
                int col = Corner(j);
                int stop = side > 0 && (j == 0 || j == 19) ? 0 : 6;
                for (int r = 0; r < stop; r++) {
                    int k = Mouth[r][col];
                    auto q = p[k];
                    float t = std::abs(q.x / tip.x);
                    float centre = LipArc(mid, tip.y, t, f.cupidsBow);
                    float gap = std::array{.00126f, .00082f, .00039f, .00031f, .00070f, .0017f}[r] *
                                (1 - .44f * Smooth(.65f, 1, t));
                    if (j <= 10) q.y = Max(q.y, centre + gap);
                    if (j >= 13) q.y = Min(q.y, centre - gap);
                    if (j == 11 || j == 12) q.y = centre + gap * (j == 11 ? .54f : -.47f);
                    if (r >= 2 && r <= 4) {
                        float prev = p[Mouth[r - 1][col]].z;
                        q.z = Min(q.z, prev - .00038f);
                    }
                    // Continue into the buccal cavity without folding
                    // the rear commissure over the following ring.
                    if (r == 5 && j >= 10 && j <= 13) {
                        int back = side < 0 ? InnerLeft[j - 10] : InnerRight[j - 10];
                        q = Lerp(p[Mouth[4][col]], p[back], .48f);
                    }
                    p[k] = q;
                }
            }
        }
    }

    static constexpr int InnerLeft[4] = {3728, 560, 561, 3711}, InnerRight[4] = {10396, 7301, 7302, 10379};
    static constexpr int Mouth[6][38] = {
        {509,  508,  507,   506,  505,  5361, 504,  497,   498,  499,  3734, 500,  501,
         3705, 503,  502,   510,  511,  512,  513,  7260,  7259, 7258, 7251, 7252, 10373,
         7250, 7249, 10402, 7248, 7247, 7246, 7253, 11963, 7254, 7255, 7256, 7257},
        {468,  465,  462,   459,  453,  5353, 449,  417,   416,  430,  3733, 428,  429,
         3706, 443,  438,   476,  482,  488,  494,  7243,  7237, 7231, 7198, 7203, 10374,
         7189, 7188, 10401, 7190, 7176, 7177, 7209, 11955, 7213, 7218, 7221, 7224},
        {474,  473,  472,   471,  470,  5362, 469,  419,   418,  433,  3732, 431,  432,
         3707, 444,  437,   475,  481,  487,  493,  7242,  7236, 7230, 7197, 7204, 10375,
         7192, 7191, 10400, 7193, 7178, 7179, 7225, 11964, 7226, 7227, 7228, 7229},
        {520,  521,  522,   514,  515,  5360, 516,  421,   420,  436,  3731, 434,  435,
         3708, 445,  446,   519,  518,  517,  523,  7264,  7265, 7266, 7206, 7205, 10376,
         7195, 7194, 10399, 7196, 7180, 7181, 7263, 11962, 7262, 7261, 7268, 7267},
        {537,  538,  539,   531,  532,  5359, 533,  525,   524,  528,  3730, 526,  527,
         3709, 529,  530,   536,  535,  534,  540,  7279,  7280, 7281, 7275, 7274, 10377,
         7272, 7271, 10398, 7273, 7269, 7270, 7278, 11961, 7277, 7276, 7283, 7282},
        {554,  555,  556,   548,  549,  5350, 550,  542,   541,  545,  3729, 543,  544,
         3710, 546,  547,   553,  552,  551,  557,  7294,  7295, 7296, 7290, 7289, 10378,
         7287, 7286, 10397, 7288, 7284, 7285, 7293, 11952, 7292, 7291, 7298, 7297},
    };

    // Follow the rise from the middle of the contact line towards
    // the two corners. A straight channel between the moist inner
    // rolls would let daylight through in profile. Keep the rolls
    // separate and move both surfaces on the same smooth arc.
    void LipContact() {
        auto left = p[535];
        auto right = p[7280];
        float width = Max(.005f, (right.x - left.x) * .31f);
        for (int i : Data.contours) {
            Vec d = p[i] - (p[i].x < 0 ? left : right);
            if (std::abs(d.x) > 3 * width || std::abs(d.y) > .014f || std::abs(d.z) > .014f) continue;
            float roll = Lobe(d.x, width) * Lobe(d.y, .0054f) * Lobe(d.z, .0057f);
            p[i].y += roll * .00089f;
        }
    }

    void RestingLids(FaceSpec f) {
        float bias = .00026f * std::sin(f.mouthWidth * 7 + f.eyeTilt * 2);
        // Spread the opening over the whole tarsal plate. Moving only
        // the free margin folds the skin over itself above the lashes.
        float arching = Smooth(-.25f, .50f, f.brows);
        float deep = Smooth(.02f, .47f, f.eyeSpacing) * Smooth(.32f, -.18f, f.brows);
        // An adult palpebral fissure is about 9-10 mm high: the upper margin
        // crosses the iris 1-2 mm below the limbus, not near the pupil.
        float lift = Clamp(.00345f - .00098f * arching - .00135f * deep + .00016f * f.eyeTilt, .0018f, .0039f);
        // A raised brow need not expose the entire iris. Relax the
        // plate progressively on open sockets, leaving both corners fixed.
        float rest = Smooth(-.19f, .34f, f.brows) * (.00131f + .00064f * f.eyeSize);
        for (int side = -1; side <= 1; side += 2)
            for (int j = 1; j < 14; j++) {
                float arch = std::sin(j * PI / 14);
                float lateral = (j - 7) / 7.f;
                float overhang = .00071f + .00041f * f.age + .00015f * f.eyeSize + side * bias;
                // The peak of the upper arc is nasal to the low point of
                // the lower one. Thicken the free edges before the fold.
                overhang += .00155f * lateral + .00038f * Lobe(j - 10, 3);
                // At the lateral canthus the upper and lower returns
                // are only a few tenths of a millimetre apart.
                float fade = Smooth(13, 10, j);
                overhang = Lerp(.00060f + .00034f * f.age, overhang, fade);
                // Taper positive eye-bag lift towards the fixed medial canthus (col 0)
                // so the inner return and corner rim do not crush into the tear duct.
                float bagLift = f.eyeBag > 0 ? f.eyeBag * Smooth(1, 3, j) : f.eyeBag;
                float lower = Lerp(.00014f, .00038f - .00091f * lateral + .00056f * bagLift, fade);
                float inner = Lobe(j - 3, 5);
                float outer = Lobe(j - 9, 4.5f);
                // The mobile lid hangs further over a deep socket. Move
                // the high point of the arc as well as changing aperture.
                float lid = Clamp(.52f + 1.13f * f.eyeTilt - .71f * f.brows + .27f * f.eyeSize, 0, 1);
                float fold = Clamp01(.38f - f.lidFold + .27f * f.eyeBag);
                float peak = Lobe(j - 6.3f + 2.8f * f.eyeTilt, 6);
                float mobile = Smooth(2, 6, j) * Smooth(11, 7, j);
                float awake = lift + .00026f * side * fold + .00051f * outer +
                              .00096f * f.brows * (outer - inner) - (.00019f + .00117f * deep) * inner;
                // Avoid counting the eye-bag target as closure of the
                // upper lid as well. Keep the lower rim on the globe.
                float settle = .00054f + .00024f * f.age - .00042f * f.eyeSize;
                settle -= .00071f * Smooth(.29f, .64f, f.eyeBag);
                float aperture = (awake - rest - settle) * Smooth(0, 6, j) * Smooth(13, 7, j);
                overhang += mobile * (.00156f * lid - .00096f * fold * inner - .00072f * peak +
                                      .00072f * (f.eyeBag - f.brows) * outer);
                // Hood over the temporal half of the eye. The lower pad
                // meets the punctum medially, then falls away to the side.
                overhang += fade * (outer * (.00075f + .00086f * f.eyeSize) - .00032f * inner);
                lower += fade * (.00055f * inner - .00031f * outer);
                lower -= mobile * (.00057f - .00062f * f.eyeSize - .00077f * f.eyeBag);
                // The tarsal plates wrap around the outside of the globe.
                // Advance their rims together, narrowing the exposed white
                // on the temporal side without shortening the blink.
                float wrap = Lobe(j - 9.85f, 5.2f);
                overhang += .00089f * wrap;
                lower += .00081f * wrap;
                // The tarsus is thickest over the iris. Taper the roll
                // before the canthi while keeping the blink line in place.
                float plate = Smooth(1, 6, j) * Smooth(13, 8, j);
                for (int row = 0; row < 10; row++) {
                    float t = 1 - Smooth(3, 10, row);
                    float ridge = std::array{0.f,     0.f,     0.f,      .00032f, .00062f,
                                             .00048f, .00009f, -.00096f, .00102f, .00066f}[row];
                    float pad = std::array{0.f,     0.f,     0.f,     .00014f,  .00032f,
                                           .00044f, .00038f, .00018f, -.00008f, 0.f}[row];
                    int top = Data.Lid(side, j, row), bottom = Data.Lid(side, 28 - j, row);
                    float hood = Smooth(6, 8, row) * Smooth(10, 8, row);
                    float heavy = hood * fold * (.54f + .46f * outer) * mobile;
                    p[top] +=
                        arch * Vec(0, -overhang * t - .00066f * hood - .00096f * heavy,
                                   ridge * fade * (.45f + .55f * plate) * (1 + mobile * (.48f * fold - .29f)) +
                                       .00027f * t + .00091f * heavy);
                    float slide = 1 - Smooth(4, 10, row);
                    p[top] += aperture * slide * Vec(0, 1, -.16f);
                    p[bottom] +=
                        arch * Vec(0, lower * t,
                                   (1.00f + .16f * inner) * pad * fade + (.00021f + .00055f * inner) * t);
                    float rim = wrap * Smooth(0, 4, row) * Smooth(10, 5, row);
                    p[top].z += rim * (.00104f + .00048f * plate);
                    if (row == 4 || row == 5) {
                        auto margin = p[Data.Lid(side, j, 3)];
                        float taper = (1 - plate) * (row == 4 ? .29f : .17f);
                        p[top] = Lerp(p[top], margin, taper);
                    }
                    p[bottom].z += rim * .00133f;
                }
            }
        // The inner return tapers to fractions of a millimetre at the
        // outer canthus. Redistribute its two intermediate rings on the
        // morphed section so eye tilt cannot collapse the fold.
        for (int s = -1; s <= 1; s += 2)
            for (int j = 10; j <= 18; j++) {
                auto socket = p[Data.Lid(s, j, 0)];
                auto margin = p[Data.Lid(s, j, 3)];
                float t = Smooth(4, 1, std::abs(j - 14));
                for (int row = 1; row <= 2; row++) {
                    int index = Data.Lid(s, j, row);
                    p[index] = Lerp(p[index], Lerp(socket, margin, row / 3.f), t);
                }
            }
    }

    static float Lobe(float d, float width) {
        float t = Max(0, 1 - d * d / (width * width));
        return t * t;
    }

};
#include "planes.inl"
} // namespace wlface
