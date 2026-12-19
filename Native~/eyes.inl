struct LidMotion {
    int vertex;
    Vec close, curve;
};
vector<LidMotion> lidMotion;
static constexpr int RidgeLeft[] = {209, 208, 205, 204, 206, 207, 212};
static constexpr int RidgeRight[] = {6984, 6983, 6980, 6979, 6981, 6982, 6987};
Vec Lid(int side, bool upper, float u, int row = 3) {
    float q = Clamp01(u) * 14;
    int j = std::min((int)q, 13);
    auto Point = [&](int column) { return human.p[Data.Lid(side, upper ? column : (28 - column) % 28, row)]; };
    return Lerp(Point(j), Point(j + 1), q - j);
}

// The lid rolls forward over the corneal apex midway, and the
// upper margin comes to rest just in front of the lower one.
LidMotion Close(int index, int side, bool upper, float u, int row = 3) {
    auto top = Lid(side, true, u);
    auto bottom = Lid(side, false, u);
    float arch = std::sin(u * PI);
    // The temporal canthus is a shared, rigid end of both
    // margins. Let the last two columns rotate into that point.
    float weight = (1 - Smooth(3, 10, row)) * Smooth(13, 11, u * 14);
    auto seam = Lerp(bottom, top, .20f);
    seam.z = Max(bottom.z, top.z) + arch * (upper ? .00147f : .00121f);
    // Compress the aperture without crossing the two inner
    // walls. Preserve a narrow dark parting along the margins.
    seam.y += arch * (upper ? .00011f : -.00011f);
    auto travel = (seam - (upper ? top : bottom)) * weight;
    if (row < 3) {
        int j = (int)std::nearbyint(u * 14);
        auto here = human.p[Data.Lid(side, upper ? j : 28 - j, row)];
        float depth = row == 0 ? .0042f : row == 1 ? .0026f : .0012f;
        float spread = row == 0 ? .0024f : row == 1 ? .0010f : .00036f;
        Vec destination = seam + Vec(0, upper ? spread : -spread, -depth);
        travel = Lerp(here, destination, Smooth(0, 3, j) * Smooth(13, 11, j)) - here;
    }
    // The nasal corner is fixed and the very deepest row
    // connects to the orbital wall. Roll into both attachments.
    float nasal = Smooth(.5f, 3.5f, u * 14);
    travel *= nasal * (row == 0 ? .5f : 1);
    if (row < 2) {
        // The deep wall at the tear duct flexes vertically
        // but stays tethered laterally to the orbital rim.
        float free = Smooth(2, 5, u * 14);
        travel.x *= free;
        travel.y *= .35f + .65f * free;
    }
    float bulge = arch * weight * nasal * (upper ? .00136f : .00032f);
    return LidMotion(index, travel, forward * bulge);
}

void BindEyelids() {
    vector<int> byNode(human.p.size(), -1);
    for (int side : {-1, 1})
        for (int j = 1; j < 28; j++)
            if (j != 14)
                for (int r = 0; r < 10; r++) {
                    int k = Data.Lid(side, j, r);
                    byNode[k] = lidMotion.size();
                    lidMotion.push_back(Close(-1, side, j < 14, std::min(j, 28 - j) / 14.f, r));
                }
    for (int i = 0; i < (int)sources.size(); i++) {
        int k = byNode[sources[i]];
        if (k < 0) continue;
        auto m = lidMotion[k];
        if (m.vertex < 0)
            lidMotion[k].vertex = i;
        else {
            m.vertex = i;
            lidMotion.push_back(m);
        }
    }
    lidMotion.erase(
        std::remove_if(lidMotion.begin(), lidMotion.end(), [](LidMotion m) { return m.vertex < 0; }),
        lidMotion.end());
}
void HumanEye(int side) {
    const auto &p = human.p;
    auto centre = (Lid(side, true, .48f) + Lid(side, false, .48f)) * .5f;
    centre.y += .00054f + .00041f * Smooth(-.23f, .46f, face.brows);
    centres[side < 0 ? 0 : 1] = centre;
    float radius = .00576f * (1 + .05f * face.eyeSize);
#include "optics.inl"
    Meniscus(side);
    if (!groomed) return;
    Lashes(side);
    Eyebrow(side, [&](float t) {
        auto ridge = side < 0 ? RidgeLeft : RidgeRight;
        float q = .24f + t * 5.76f;
        int i = Min(5, (int)q);
        // A shared tangent at each landmark keeps the follicle direction
        // continuous across the six spans, including at the eyebrow peak.
        float u = q - i;
        Vec left = p[ridge[i]], right = p[ridge[i + 1]];
        Vec start = (right - p[ridge[std::max(i - 1, 0)]]) * .5f;
        Vec end = (p[ridge[std::min(i + 2, 6)]] - left) * .5f;
        auto a = Lerp(left, right, u * u * (3 - 2 * u)) +
                 u * (1 - u) * ((1 - u) * start - u * end);
        float arch = .00033f + .00116f * face.sex + .0021f * face.eyeTilt;
        a.y += arch * std::sin(t * 3.13f) - .0034f + .0004f * face.sex;
        a.y += (.0038f * face.brows + .00016f) * (1 - t) * (1 - t);
        a.y += side * (.00050f + .00145f * face.brows) * std::sin(t * 3.14f);
        a.z += .00046f;
        return a;
    });
}

// The tear meniscus lies in the angle between the globe and the posterior
// edge of the lower margin (lid row 2), above the moist slope that gives the
// lid its visible thickness. The strip shares the blink of those two rows,
// also where the sclera disappears behind the lid.
void Meniscus(int side) {
    int start = vertices.size();
    for (int j = 1; j <= 13; ++j) {
        float u = j / 14.f;
        float span = Smooth(0, 4, j) * Smooth(14, 10, j);
        auto inner = Lid(side, false, u, 2), rim = Lid(side, false, u);
        auto deep = Close(-1, side, false, u, 2), edge = Close(-1, side, false, u);
        for (int row = 0; row < 3; ++row) {
            float t = .5f * row;
            // From the slope of the margin, over its edge, towards the globe.
            float slope = row == 0 ? .46f : 0;
            Vec q = Lerp(inner, rim, slope) +
                    (row == 0 ? Vec(0, .00005f, .00013f) : row == 1 ? Vec(0, .00011f, .00017f) : Vec(0, .00036f, -.00028f)) * span;
            int i = vertices.size();
            vertices.push_back(q);
            weights.push_back(Pair(J::Head, J::Head, 0));
            colors.push_back(SkinTint);
            detail.push_back({u, t, 6.4f, span});
            anatomy.push_back({float(side), 0, u, 0});
            lidMotion.push_back(LidMotion(i, Lerp(deep.close, edge.close, slope), Lerp(deep.curve, edge.curve, slope)));
            if (i >= start + 3 && row)
                triangles.insert(triangles.end(), {i - 4, i - 3, i, i - 4, i, i - 1});
        }
    }
}

void Lashes(int side) {
    // Lashes leave the margin in two or three rows and their tips gather
    // into separate tufts: a few hairs of different length that converge,
    // with skin visible between neighbouring tufts. The lower row is short,
    // fine and sparse and points down, away from the wet margin. Lashes
    // are darker than scalp hair.
    auto dark = Lerp(Shade(Fibre, .45f), Dye(0x1c130e, Fibre.a), .58f);
    for (int upper = 1; upper >= 0; upper--) {
        const int tufts = upper ? 27 : 19;
        const float lo = upper ? .13f : .21f, hi = upper ? .89f : .87f;
        for (int c = 0; c < tufts; c++) {
            int key = c * 131 + side * 51 + face.seed * 7 + (upper ? 0 : 977);
            float centre = lo + (hi - lo) * (c + .5f + .62f * (Grain(key) - .5f)) / tufts;
            float span = Smooth(.14f, .40f, centre) * Smooth(.90f, .70f, centre);
            float outer = Smooth(.35f, .85f, centre);
            float lockAngle = std::sin(48 * centre + side * 1.6f + 7 * face.eyeTilt);
            // Long and short tufts alternate irregularly. The longest lash
            // keeps the base length; the average is shorter.
            float reach = (.68f + .32f * Grain(key + 1)) * (c % 3 == 1 ? .82f : 1);
            float tuftLength = upper ? (.0054f + .0009f * face.sex) * (.60f + .40f * span + .06f * outer) *
                                           (1.14f - .12f * face.sex) * reach
                                     : .0024f * (.55f + .45f * span) * reach;
            float tuftCurl = upper ? .54f + .26f * Grain(key + 2) + .08f * lockAngle : -.80f - .40f * Grain(key + 2);
            // Every lash sweeps towards the temple, the outer ones the most.
            float tuftRake = side * ((upper ? -.08f + .46f * centre + .50f * Smooth(.55f, .95f, centre)
                                            : -.30f + 1.10f * centre) + .10f * lockAngle +
                                     .44f * (Grain(key + 3) - .5f));
            int hairs = upper ? 2 + int(1.9f * Grain(key + 4) + .9f * span) : 1 + int(1.4f * Grain(key + 4) + .5f * span);
            float breadth = (hi - lo) / tufts * (upper ? .95f : .50f);
            // Lashes emerge from the outer margin, clear of the corneal
            // cap. Follow the exact two skinned endpoints.
            const int row = 4;
            Vec apex = Lid(side, upper, centre, row);
            for (int h = 0; h < hairs; h++) {
                int seed = key * 13 + h * 29 + 5;
                float across = hairs > 1 ? h / float(hairs - 1) - .5f : 0;
                float u = centre + breadth * (across + .20f * (Grain(seed) - .5f));
                float length = tuftLength * (.62f + .40f * Grain(seed + 1)) * (1 - .28f * std::abs(across));
                auto root = Lid(side, upper, u, row) + forward * .00018f;
                root.y += (upper ? 1 : -1) * .00024f * Grain(seed + 7);
                // Aim every hair of the tuft at its common tip.
                float gather = upper ? .48f : .50f;
                float rake = tuftRake + gather * (apex.x - root.x) / tuftLength + side * .07f * (Grain(seed + 3) - .5f);
                float curl = tuftCurl + gather * (apex.y - root.y) / tuftLength +
                             (upper ? .09f : .15f) * (Grain(seed + 2) - .5f);
                int first = vertices.size();
                float width = (upper ? .000150f : .000062f) * (.84f + .32f * Grain(seed + 4)) * (.86f + .20f * span);
                // Start nearly tangent to the plate, then curl up. A lower
                // lash bends away from the wet margin.
                auto tint = upper ? Shade(dark, .80f + .40f * Grain(seed + 5)) : Lerp(dark, Fibre, .35f);
                for (int step = 0; step <= 6; ++step) {
                    float t = step / 6.f;
                    float bend = upper ? .34f : -.16f;
                    Vec shaft(rake * (.62f + .38f * t), curl + bend * (t - 1), (upper ? 1 : .80f) - .26f * t);
                    auto edge = right * (width * (1 - .88f * t * t * (upper ? t : 1)));
                    Ribbon(root + shaft * (length * t), edge, t, tint, Lash, Grain(seed + 6),
                           Pair(J::Head, J::Head, 0), forward);
                }
                int cell = (int)std::floor(u * 14);
                auto a = Close(first, side, upper, cell / 14.f, row);
                auto b = Close(first, side, upper, (cell + 1) / 14.f, row);
                float part = u * 14 - cell;
                auto close = Lerp(a.close, b.close, part);
                auto curve = Lerp(a.curve, b.curve, part);
                for (int i = first; i < vertices.size(); i++) {
                    float sweep = upper ? length * (curl + .34f) * detail[i].y : 0;
                    lidMotion.push_back(LidMotion(i, close - up * sweep, curve));
                }
            }
        }
    }
}
