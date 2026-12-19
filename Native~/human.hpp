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
        // HM08's female maxweight target has zero head support. Carry
        // the bilateral cheek and jaw pads independently of head-fat,
        // so a BMI change remains visible even on a pure female base.
        for (int i : Data.ids) {
            auto &v = p[i];
            float x = std::abs(v.x);
            float cheek = Lobe(x - .049f, .027f) * Lobe(v.y - 1.619f, .045f) * Lobe(v.z - .062f, .047f);
            float jaw = Lobe(x - .046f, .027f) * Lobe(v.y - 1.585f, .026f) * Lobe(v.z - .043f, .043f);
            float fullness = mass * (.63f + .37f * sex);
            v.x += Sign(v.x) * fullness * (.00235f * cheek + .00185f * jaw);
            v.y -= fullness * (.00061f * cheek + .00121f * jaw);
            v.z += fullness * (.0012f * cheek + .00058f * jaw);
        }
        Sculpt(f, sex);
        Mandible(f, sex);
        FairContour();
        AlarFold();
        LipContact();
        Helix(f);
        RestingLids(f);
        FinishRims(f);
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
                    float centre = Lerp(mid, tip.y, Smooth(.45f, 1, t));
                    centre += .00074f * Lobe(std::abs(q.x) - .011f, .0068f);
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

    // The head is built in metres. Keep the sparse cheek and chin
    // transitions continuous without drawing the dense lip or eyelid
    // loops into the surrounding skin.
    static float ContourWeight(Vec q) {
        float x = std::abs(q.x);
        float cheek = Smooth(.025f, .046f, x) * Smooth(1.663f, 1.643f, q.y);
        float chin = Smooth(1.592f, 1.576f, q.y);
        float face = Smooth(.003f, .032f, q.z);
        float jaw = Smooth(1.54f, 1.555f, q.y);
        float brow = Smooth(1.675f, 1.690f, q.y) * Smooth(1.726f, 1.697f, q.y);
        float rear = Smooth(-.057f, -.021f, q.z) * Smooth(1.620f, 1.600f, q.y);
        return Max(face * Max(jaw * Max(cheek, chin), .46f * brow), .82f * rear * cheek * jaw);
    }

    void FairContour() {
        struct Active {
            int node;
            float weight;
            Vec step;
        };
        vector<Active> active(Data.contours.size());
        int count = 0;
        for (int i : Data.contours) {
            float f = ContourWeight(p[i]);
            if (f > .01f) active[count++] = {i, f * .61f, Vec{}};
        }
        for (int pass = 0; pass < 3; pass++) {
            for (int a = 0; a < count; a++) {
                int i = active[a].node;
                auto centre = p[i];
                Vec sum = Vec{};
                float total = 0;
                for (int j : Data.neighbours[i]) {
                    auto d = p[j] - centre;
                    float w = 1 / Max(.001f, d.length());
                    sum += w * d;
                    total += w;
                }
                active[a].step = sum * (active[a].weight / total);
            }
            for (int a = 0; a < count; a++)
                p[active[a].node] += active[a].step;
        }
    }

    // Carry the width of the rising branch along the lower border.
    // Measure in millimetres relative to the chin after the length and
    // projection morphs. Leave the cheek and the throat anchors alone.
    void Mandible(FaceSpec f, float sex) {
        float width = Smooth(-.21f, .20f, f.jaw);
        float baseY = 1000 * p[780].y;
        for (int i : Data.contours) {
            auto v = p[i] * 1000;
            float x = std::abs(v.x), z = v.z;
            if (x < 14 || z < -20 || v.y > baseY + 76) continue;
            float h = v.y - baseY - .69f * (x - 19);
            float body = Smooth(14, 37, x) * Smooth(14, 44, z) * Smooth(89, 68, z) * Lobe(h - 7, 20);
            float rear = Smooth(33, 51, x) * Lobe(z - 7 - 5 * sex, 18) * Lobe(h - 11, 24);
            v.x += Sign(v.x) * ((.34f + 3.65f * width) * body - 1.68f * width * rear);
            v.y += 1.25f * width * rear - (.35f + 1.8f * width) * body;
            p[i] = v * .001f;
        }
    }

    // The HM08 alar base doubles back at the end of the nostril.
    // Fair the cheek-side fold only, keeping the inner opening intact.
    void AlarFold() {
        auto Round = [&](int k, int a, int b, int c, int d, float amount) {
            p[k] = Lerp(p[k], (p[a] + p[b] + p[c] + p[d]) * .25f, amount);
        };
        for (int pass = 0; pass < 2; pass++) {
            Round(288, 337, 358, 5051, 5136, .72f);
            Round(7057, 7099, 7119, 11669, 11750, .72f);
            Round(358, 286, 288, 318, 5137, .65f);
            Round(7119, 7055, 7057, 7080, 11751, .65f);
            Round(286, 320, 326, 333, 358, .61f);
            Round(7055, 7082, 7088, 7095, 7119, .61f);
            Round(5051, 284, 288, 5056, 5139, .62f);
            Round(11669, 7053, 7057, 11673, 11753, .62f);
            Round(5056, 337, 340, 5051, 5055, .46f);
            Round(11673, 7099, 7102, 11669, 11672, .46f);
        }
        // Roll the outer wing away from the vestibule, following the
        // actual nasal width. The interior retains its occluded depth.
        auto left = p[288];
        auto right = p[7057];
        for (int i : Data.contours) {
            auto v = p[i];
            auto d = (v - (v.x < 0 ? left : right)) * 1000;
            if (std::abs(d.x) > 14 || std::abs(d.y) > 15 || std::abs(d.z) > 24) continue;
            float rim = Lobe(d.x, 5.6f) * Lobe(d.y - 1.8f, 6) * Lobe(d.z - 8, 7);
            float crease = Lobe(d.x, 5.4f) * Lobe(d.y - 4, 7) * Lobe(d.z, 4);
            p[i].x += Sign(v.x) * .00078f * rim;
            p[i].z += .00062f * rim - .00054f * crease;
        }
    }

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

    void EarArc(int d, int prev, int k, int next, float w) {
        p[k + d] = Lerp(p[k + d], (p[prev + d] + p[next + d]) * .5f, w);
    }

    // Round the superior helix along the rim without collapsing the
    // return into the scapha. The roll and tilt vary with ear shape.
    void Helix(FaceSpec f) {
        // Shape the antihelix as two roots above the concha. Deform
        // both sides of the cartilage together to preserve thickness.
        auto left = p[5456];
        auto right = p[12055];
        for (int i : Data.contours) {
            auto v = p[i];
            float x = std::abs(v.x), y = v.y * 1000 - 1580, z = v.z * 1000;
            if (x < .061f || z < -27 || z > 23 || y < 29 || y > 103) continue;
            auto local = (v - (v.x < 0 ? left : right)) * 1000;
            float rim = Lobe(z + 6 - .08f * (y - 70), 6) * Lobe(y - 71, 20);
            float fork = Lobe(y - 79 - .36f * z, 4.9f) * Lobe(z - 2, 12);
            float bowl = Lobe(y - 65, 9) * Lobe(z - 2, 9);
            float tragus = Lobe(local.z + .62f, 5.9f) * Lobe(local.y + .4f, 5.1f);
            float notch = Lobe(local.z + 1, 4) * Lobe(local.y + 7, 3.7f);
            float opposite = Lobe(local.z + 6.3f, 4.7f) * Lobe(local.y + 6, 4.3f);
            float lobe = Lobe(local.y + 18, 9) * Lobe(local.z + 11, 11);
            float falloff = Smooth(.062f, .075f, x);
            // The scapha is a narrow trough between the rolled helix and
            // the antihelix; it is what makes the rim read as a tube.
            float scapha = Lobe(z + 1.8f - .08f * (y - 70), 2.8f) * Lobe(y - 76, 16) * (1 - fork);
            float roll = .00228f * rim + .00150f * fork - .00175f * bowl + .00397f * tragus + .00071f * notch +
                         .00129f * opposite - .00140f * scapha;
            p[i].x += Sign(v.x) * falloff * (roll + (.00073f + .00061f * f.ears) * lobe);
            p[i].y += falloff * (.00135f * notch - lobe * (.00086f + .00138f * f.ears + .00118f * f.age));
            p[i].z += falloff * (.00102f * opposite - .00283f * tragus - .00059f * notch);
        }
        for (int side = -1; side <= 1; side += 2) {
            int d = side < 0 ? 0 : 6599;
            EarArc(d, 5416, 5413, 5415, .42f);
            EarArc(d, 5422, 5416, 5413, .26f);
            EarArc(d, 5413, 5415, 5425, .31f);
            EarArc(d, 5438, 5435, 5437, .39f);
            EarArc(d, 5444, 5438, 5435, .28f);
            EarArc(d, 5435, 5437, 5447, .26f);
            float lift = .00062f + .00043f * f.ears;
            p[5435 + d] += Vec(side * .00074f, lift, 0);
            p[5438 + d] += Vec(side * .00056f, .57f * lift, -.00027f);
            p[5437 + d] += Vec(side * .00037f, .36f * lift, .00044f);
        }
    }

    void RoundEars(FaceSpec f) {
        for (int side = -1; side <= 1; side += 2) {
            int d = side < 0 ? 0 : 6599;
            EarArc(d, 5416, 5413, 5415, .37f);
            EarArc(d, 5438, 5435, 5437, .29f);
            // Round the tragus in section. Bring the shoulders of each
            // longitudinal row towards its crest before easing the point.
            // Carry the return inside the concha along with the outer lip.
            int inner = side < 0 ? 0 : 6597;
            auto Round = [&](int top, int tip, int bottom, float pull) {
                Vec apex = p[tip];
                p[tip] = Lerp(apex, (p[top] + p[bottom]) * .5f, .38f);
                p[top] = Lerp(p[top], apex, pull);
                // The intertragic notch folds back under this row. Keep
                // its depth clear of the opposing wall on small ears.
                Vec delta = (apex - p[bottom]) * (.84f * pull);
                delta.z *= .18f;
                p[bottom] += delta;
            };
            Round(5455 + d, 5434 + d, 5443 + d, .32f);
            Round(5477 + d, 5456 + d, 5465 + d, .60f);
            Round(5610 + inner, 5616 + inner, 5673 + inner, .64f);
            Round(5499 + d, 5478 + d, 5487 + d, .31f);

            // Raise the attachment, leaving a free, rounded lower lobe.
            float rise = .0027f + .00046f * f.ears;
            for (int i : {5761, 5768, 5752}) p[i + inner].y += rise;
            for (int i : {5731, 5732, 5743}) p[i + inner].y += .33f * rise;
            EarArc(d, 5420, 5428, 5429, .32f);
            EarArc(d, 5450, 5451, 5454, .32f);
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
                float lower = Lerp(.00014f, .00038f - .00091f * lateral + .00056f * f.eyeBag, fade);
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
                    float pad = std::array{0.f,     0.f,     0.f,     .00021f,  .00055f,
                                           .00086f, .00076f, .00032f, -.00028f, 0.f}[row];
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
                                   (1.19f + .28f * inner) * pad * fade + (.00021f + .00055f * inner) * t);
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

    // Work in local millimetres. Individual asymmetry is tied to the
    // face parameters, independent of hair, clothing and animation.
    void Sculpt(FaceSpec f, float sex) {
        // Roll the mental pad onto its undersurface. Long chins have
        // more slope through the last two rings than short ones.
        float rise = Clamp((p[732].y - p[780].y) * 640, 0, 3.3f);
        float baseY = p[780].y * 1000, baseZ = p[780].z * 1000;
        float bias = std::sin(3.4f + 7 * f.eyeSpacing + 4 * f.mouthWidth + 2 * f.age);
        float taper = Smooth(-.22f, .19f, f.jaw);
        float shortChin = Smooth(.18f, -.07f, f.chin);
        float trim = .24f + .76f * taper;
        for (int i : Data.ids) {
            auto v = p[i] * 1000;
            float x = std::abs(v.x), y = v.y - 1580, z = v.z, s = Sign(v.x);
            // Give the masseter a long falloff up the cheek. Its bulk
            // sits above the angle, tapering into the mandibular body.
            float width = Smooth(-.18f, .3f, f.jaw);
            float masseter = Lobe(x - 57, 22) * Lobe(y - 12, 39) * Lobe(z - 25, 34);
            float gonion = Lobe(x - 55, 23) * Lobe(y + 6, 26) * Lobe(z - 26, 33);
            v.x += s * ((.5f + 1.45f * width + .72f * sex) * masseter - (.13f + 1.25f * width) * gonion);
            v.y += gonion * (.12f + .42f * width);
            v.z -= (1.6f + 2.65f * width + 1.15f * sex) * gonion;
            // The posterior border of the masseter descends in front of
            // the ear. Leave a trough before the neck muscle behind it.
            float rear = z + .36f * y;
            float branch = Smooth(37, 53, x) * Lobe(y - 6, 34) * (1 - .18f * sex);
            float hollowEar = Lobe(rear - 11, 17);
            float roll = Lobe(rear - 26 - 4 * sex, 17);
            v.x += s * branch * (1.28f * roll - 3.23f * hollowEar);
            v.y += branch * (4.63f * Lobe(rear - 3, 25) - .83f * roll);
            // Round the mastoid into the neck behind the jaw. A wide
            // ledge here clears the cheek silhouette as the head turns.
            float mastoid = Smooth(13, 46, x) * Lobe(y - 4, 25) * Lobe(z + 24, 43);
            v.x -= s * (5.9f + 4.6f * width) * mastoid;
            v.z += 4.7f * mastoid;
            // Keep the rear insertion prominent and sweep the body
            // inwards from that corner to the sides of the chin.
            float side = Smooth(17, 52, x);
            float lower = Smooth(59, 14, y) * Smooth(-54, -19, y);
            float ramus = Smooth(-27, 20, z);
            float body = Smooth(12, 50, z);
            float angle = Lobe(z - 30 - 5 * sex, 26) * Lobe(y + 4 - 10 * sex, 21);
            float slope = Smooth(42, 8, y) * Smooth(-45, -17, y);
            float oral = Smooth(64, 91, z) * Smooth(-8, 12, y);
            v.x -= s * trim * side * (lower * (5.9f * ramus + 1.38f * body) * (1 - oral) - 1.52f * angle);
            v.y += trim * side * slope * (4.05f * ramus - .55f * angle);
            float point = Lobe(x, 49) * Smooth(50, 84, z) * Smooth(13, -15, y);
            v.y -= (.6f + 2.68f * shortChin) * point;
            v.z += point * (.74f + 1.25f * sex * shortChin);
            v.z -= trim * side * (1.75f + 2.6f * sex) * angle;
            p[i] = v * .001f;
            if (z < 24 || y > 142) continue;
            v.y += rise * Lobe(x, 37) * Lobe(v.y - baseY, 14) * Lobe(z - baseZ + .15f * x, 10);
            float front = Smooth(.042f, .084f, p[i].z);
            // Rotate the nasal lobule over the sill on the more
            // upturned base, leaving the columella and airways open.
            float wing = Lobe(x - 12, 9) * Lobe(y - 46, 10) * Smooth(101, 111, z);
            float lobule = Lobe(x, 24) * Lobe(y - 49, 23) * Smooth(98, 118, z);
            float ala = Lobe(x - 16, 7) * Lobe(y - 49, 8) * Smooth(95, 105, z);
            float baseRoll = Lobe(x - 9, 13) * Lobe(y - 46, 16) * Smooth(107, 121, z);
            v.y += (1.34f - 1.74f * sex) * wing - 3.18f * sex * lobule;
            v.y += (2.18f - .62f * sex) * baseRoll - .6f * Lobe(x, 6) * Lobe(y - 42, 8) * Smooth(101, 114, z);
            v.x += s * ((.67f - .73f * sex) * wing + .76f * ala);
            v.z += 1.05f * ala + .48f * lobule;
            float orbit = Lobe(x - 33, 27) * Lobe(y - 88, 17) * front;
            float ridge = 103 + .24f * (x - 22) + 3.4f * f.brows;
            float brow = Lobe(x - 28, 34) * Lobe(y - ridge, 15) * front;
            // The glabella and the cheeks break the planar transition
            // between the sockets, nose, and oral mound.
            float bridge = Lobe(x - 14, 15) * Lobe(y - 103, 15) * front;
            float furrow = x - 23 + .43f * (y - 35) - 1.8f * f.noseWidth;
            float fold = Lobe(furrow, 5.4f) * Lobe(y - 35, 19) * front;
            float pad = Lobe(furrow - 7, 9) * Lobe(y - 37, 24) * front;
            float cheek = Smooth(33, 73, z);
            float malar = Lobe(x - 48, 31) * Lobe(y - 57 - .28f * (x - 46), 22) * cheek;
            float hollow = Lobe(x - 51, 26) * Lobe(y - 29 - .34f * (x - 46), 24) * cheek;
            float chin = Lobe(x, 26) * Lobe(y + 10, 17) * front;
            float jaw = Lobe(y + 7 - 9 * sex + .37f * (z - 51), 16) * Lobe(x - 46, 28) * Smooth(24, 47, z);
            float lip = Lobe(x, 27) * Lobe(y - 23, 8) * front;
            float corner = Lobe(x - 23, 16) * Lobe(y - 19, 14) * front;
            v.z += (-2.6f + .71f * sex) * orbit + (3.44f + 4 * f.browDepth) * brow + 3.05f * malar -
                   2.07f * hollow;
            v.z += (1.45f + 3 * f.browDepth) * bridge + (1.52f + .66f * f.age) * pad -
                   (1.12f + 1.23f * f.age) * fold;
            v.y -= (2.35f - 3.2f * f.brows) * bridge - .77f * malar;
            v.x -= s * (1.65f - 1.5f * f.brows) * bridge;
            v.z += Lobe(x - 33, 23) * Lobe(y - 75, 11) * front * (.92f + 1.4f * f.eyeBag);
            v.x += s * (1.64f * malar - 1.74f * hollow + 1.6f * jaw) + bias * (.8f * chin + .5f * jaw);
            v.y += s * bias *
                   (.86f * brow + .52f * corner + .48f * jaw + .42f * Lobe(y - 46, 13) * Lobe(x, 20) * front);
            v.z += 1.34f * chin - 1.1f * lip - 1.43f * front * Lobe(x, 18) * Lobe(y - 2, 5.5f);
            p[i] = v * .001f;
        }
    }
};
} // namespace wlface
