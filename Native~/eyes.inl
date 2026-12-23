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
    // Scale the corneal bulge to the actual aperture so a small
    // eye does not overstrain the inner rows when it closes.
    float gap = Max(.002f, top.y - bottom.y);
    float gapScale = Clamp(gap / .0092f, .70f, 1.25f);
    if (row >= 4) {
        // The tarsal rows behind the free edge must never run past
        // row 3 on the closing stroke. Hold the invariant for both lids.
        auto edge = Close(index, side, upper, u, 3);
        if (upper) {
            if (travel.y < edge.close.y) travel.y = edge.close.y;
        } else {
            if (travel.y > edge.close.y) travel.y = edge.close.y;
        }
    }
    float bulge = arch * weight * nasal * (upper ? .00138f * gapScale : .00030f * gapScale);
    return LidMotion(index, travel, forward * bulge);
}

// Resting-expression polish. Runs after Features(), before JoinNeck
// and before any eye or brow vertex is built: it eases the central
// resting aperture towards a calm gaze and relaxes over-lifted
// mouth corners. Move the socket walls with the lid rims so their
// spacing and the blink seam survive a change of aperture.
void PolishExpression() {
    auto &p = human.p;
    for (int side : {-1, 1}) {
        // Keep the width of the opening in proportion to its height.
        // A single smooth field spans both canthi and the inner walls.
        Vec centre = .5f * (Lid(side, true, .5f) + Lid(side, false, .5f));
        float span = std::abs(Lid(side, true, 1).x - Lid(side, true, 0).x);
        float stretch = (.036f + .034f * face.sex) * Smooth(.040f, .030f, span) *
                        Smooth(-1, -.38f, face.eyeWidth);
        if (stretch > 0) {
            for (int k : Data.ids) {
                Vec q = p[k] - centre;
                if (std::abs(q.x) >= .029f || std::abs(q.y) >= .021f || std::abs(q.z) >= .030f) continue;
                float w = Smooth(.029f, .016f, std::abs(q.x)) * Smooth(.021f, .006f, std::abs(q.y)) *
                          Smooth(.030f, .010f, std::abs(q.z)) * Smooth(.005f, .014f, side * p[k].x);
                p[k].x += stretch * q.x * w;
            }
        }
        // Extend the slope of the tear duct into the nasal wall.
        // Translate the hidden returns with the exposed corner.
        Vec inner = Lid(side, true, 0);
        for (int k : Data.ids) {
            Vec q = p[k] - inner;
            if (std::abs(q.x) >= .014f || std::abs(q.y) >= .017f || std::abs(q.z) >= .021f) continue;
            float w = Smooth(.014f, .002f, std::abs(q.x)) * Smooth(.017f, .005f, std::abs(q.y)) *
                      Smooth(.021f, .007f, std::abs(q.z));
            p[k].y -= .00079f * w;
        }
        float gap = Lid(side, true, .5f).y - Lid(side, false, .5f).y;
        float browGap = p[side < 0 ? 204 : 6979].y - Lid(side, true, .5f).y;
        // HM08 already supplies most of the sex-dependent aperture.
        // Share a small correction between both margins. Keep enough
        // clearance for the hood. Avoid reopening a deliberately narrow
        // eye when the user lowers the upper lid.
        float narrow = Smooth(.0125f, .0072f, gap);
        float clearance = Smooth(.0006f, .0024f, browGap);
        float reserve = Smooth(.0054f, .0086f, gap);
        float relax = Smooth(0, -1, face.lidOpening);
        float lift = .00050f * narrow * clearance * (1 - reserve * relax);
        float lowDrop = .00024f * narrow + .00024f + .00038f * Smooth(.55f, 1.f, face.eyeBag) * narrow;
        float excess = Max(0.f, gap - .0108f);
        float drop = .00072f * std::tanh(excess * 400.f);
        float deltaY = lift - drop - reserve * (.00095f + .00095f * relax);
        float skew = side * face.lidSkew;
        float skewDelta = skew >= 0 ? .00060f * skew : .00145f * skew * Smooth(.0038f, .0072f, gap);
        float hoodY = .32f * lift;
        float medialDeficit = 0;
        for (int j = 1; j < 14; j++) {
            float arch = std::sin(j * PI / 14) * Smooth(0, 2.5f, j) * Smooth(14, 11.5f, j);
            float colClear = p[Data.Lid(side, j, 9)].y - p[Data.Lid(side, j, 4)].y;
            float minGap = .00022f + .00038f * std::sin(j * PI / 14);
            float localRoom = p[Data.Lid(side, j, 3)].y - p[Data.Lid(side, 28 - j, 3)].y;
            float colDelta = deltaY > 0 ? deltaY * Smooth(.0015f, .0040f, colClear) : deltaY;
            colDelta += skewDelta;
            float roomScale = Smooth(minGap, minGap + .00055f, localRoom);
            if (colDelta < 0) colDelta *= roomScale;
            float drape = Max(0.f, -skew) * Smooth(.0015f, .0040f, colClear) * roomScale;
            for (int row = 0; row < 10; row++) {
                int k = Data.Lid(side, j, row);
                float rowW = row < 3 ? 0.f : row <= 4 ? 1.f : 1 - Smooth(4, 10, row);
                float hoodW = Smooth(5, 7, row) * Smooth(10, 8, row);
                p[k].y += colDelta * arch * rowW + hoodY * arch * hoodW;
                if (row >= 5 && row <= 9) {
                    p[k].y -= arch * .00095f * drape;
                    p[k].z += arch * .00080f * drape;
                }
            }
            for (int row = 3; row <= 7; row++) {
                float lw = 1 - Smooth(4, 8, row);
                p[Data.Lid(side, 28 - j, row)].y -= lowDrop * arch * arch * lw;
            }
            if (j == 1)
                medialDeficit = Max(0.f, .00011f - (p[Data.Lid(side, 0, 3)].y - p[Data.Lid(side, 27, 3)].y));
            if ((j == 1 || j == 2) && medialDeficit > 0)
                for (int row = 3; row <= 7; row++) {
                    float lw = 1 - Smooth(4, 8, row);
                    p[Data.Lid(side, 28 - j, row)].y -= medialDeficit * (j == 1 ? 1.f : .65f) * lw;
                }
            {
                float gapDeficit = minGap - (p[Data.Lid(side, j, 3)].y - p[Data.Lid(side, 28 - j, 3)].y);
                if (gapDeficit > 0)
                    for (int row = 3; row <= 7; row++) {
                        float lw = 1 - Smooth(4, 8, row);
                        p[Data.Lid(side, 28 - j, row)].y -= gapDeficit * lw;
                    }
            }
            // Blend the lower lid into the cheek along the meridian.
            // Preserve the rim and the fold of the inner surface. Use
            // arc length so closely spaced rows stay in their order.
            auto lower = [&](int r) -> Vec & { return p[Data.Lid(side, 28 - j, r)]; };
            float length[11] = {};
            for (int r = 4; r <= 10; ++r)
                length[r] = length[r - 1] + (lower(r) - lower(r - 1)).length();
            float amount = arch * (.74f - .18f * face.age - .08f * face.eyeBag);
            for (int r = 4; r < 10; ++r) {
                float t = length[r] / Max(length[10], .001f);
                Vec target = lower(3) + (lower(10) - lower(3)) * t;
                lower(r) += (target - lower(r)) * amount;
            }
        }
        // The mobile plate ends at row 0. A tilted, wide-open eye can
        // lift it through the fixed return behind it. Give the return
        // clearance over both inner rows, leaving the blink path and
        // the visible margin alone. Skip the canthi where the fold
        // turns sideways and vertical clearance no longer applies.
        for (int j = 3; j <= 11; ++j) {
            int socket = Data.Lid(side, j, 0);
            int next = Data.Lid(side, j, 1);
            float clearance = Max(p[socket].y, p[next].y) + .00035f;
            for (int k : Data.neighbours[socket]) {
                if (k == next || k == Data.Lid(side, j - 1, 0) || k == Data.Lid(side, j + 1, 0)) continue;
                p[k].y = Max(p[k].y, clearance);
            }
            // A low brow can also pinch the outside of the fold.
            // Reserve 0.1 mm above the hood, up to half the room left.
            float hood = p[Data.Lid(side, j, 8)].y;
            float brow = p[Data.Lid(side, j, 10)].y;
            auto &crease = p[Data.Lid(side, j, 9)];
            crease.y = Max(crease.y, Min(hood + .00010f, .5f * (hood + brow)));
        }
    }
    float midY = .5f * (p[468].y + p[494].y);
    for (int side : {-1, 1}) {
        Vec corner = side < 0 ? p[379] : p[7139];
        float excess = corner.y - midY - .0006f;
        if (excess <= 0) continue;
        float relax = Min(.0013f, excess * .42f);
        for (int k : Data.ids) {
            if (throat.boundary[k] || throat.coordinate[k] < 1) continue;
            Vec q = p[k];
            float w = Bell(q.x - corner.x, .011f) * Bell(q.y - corner.y, .012f) *
                      Smooth(.060f, .085f, q.z) * Smooth(.008f, .020f, std::abs(q.x));
            p[k].y -= relax * w;
        }
    }
    FacialPlane();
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
    auto topLid = Lid(side, true, .48f), botLid = Lid(side, false, .48f);
    auto centre = (topLid + botLid) * .5f;
    float radius = .00596f * (1 + .022f * face.eyeSize);
    // Seat the iris so the lower lid meets the limbus and the upper
    // lid covers the top of the iris, instead of showing a full disc.
    float idealY = botLid.y + radius + .00020f;
    float baseY = centre.y + .00148f + .00024f * Smooth(-.23f, .46f, face.brows);
    float floorY = centre.y + .00030f;
    float ceilY = Max(topLid.y - .00215f, floorY);
    centre.y = Clamp(Lerp(baseY, idealY, .68f), floorY, ceilY);
    centres[side < 0 ? 0 : 1] = centre;
#include "optics.inl"
    Meniscus(side);
    if (!groomed) return;
    Lashes(side);
    Eyebrow(side, [&](float t) {
        auto ridge = side < 0 ? RidgeLeft : RidgeRight;
        float q = .72f + t * 4.88f;
        int i = Min(5, (int)q);
        // A shared tangent at each landmark keeps the follicle direction
        // continuous across the six spans, including at the eyebrow peak.
        float u = q - i;
        Vec left = p[ridge[i]], right = p[ridge[i + 1]];
        Vec start = (right - p[ridge[std::max(i - 1, 0)]]) * .5f;
        Vec end = (p[ridge[std::min(i + 2, 6)]] - left) * .5f;
        auto a = Lerp(left, right, u * u * (3 - 2 * u)) +
                 u * (1 - u) * ((1 - u) * start - u * end);
        float yMed = Lerp(p[ridge[1]].y, p[ridge[2]].y, .30f);
        float yLat = Lerp(p[ridge[4]].y, p[ridge[5]].y, .50f);
        a.y = Lerp(Lerp(yMed, yLat, t), a.y, .28f);
        float tPeak = Clamp(.68f + .16f * face.browPeak, .46f, .86f);
        float uArch = t < tPeak ? t / Max(.1f, tPeak) : (1 - t) / Max(.1f, 1 - tPeak);
        float sharp = Lerp(.85f, 1.35f, .5f * face.browPeak + .5f);
        float sArch = std::pow(Clamp01(uArch), sharp);
        float archCurve = sArch * (3 - 2 * sArch);
        archCurve = Lerp(archCurve, std::pow(Clamp01(uArch), 1.15f), .35f * Smooth(-.2f, 1.f, face.browPeak));
        float baseArch = .0011f + .0011f * face.sex + .0005f * face.eyeTilt;
        float archAmt = baseArch + .0028f * face.browArch;
        // Ground male brows on the supraorbital crest; women sit subtly higher.
        a.y += archAmt * (archCurve - .32f) - .00145f + .00115f * face.sex;
        // Climb linearly with browAngle up to tPeak, then gently level off and turn
        // down over the outer tail so angled brows keep a natural lateral break.
        float ramp = t < tPeak ? t : tPeak + .20f * (t - tPeak);
        float tiltAmt = (.0010f + .0007f * face.sex) + .0046f * face.browAngle;
        float tailDrop = (.0015f + .0010f * face.sex + .0016f * Smooth(-.3f, 1.f, face.browArch)) *
                         Smooth(tPeak, 1.f, t);
        a.y += tiltAmt * (ramp - .44f) - tailDrop;
        float innerLift = (face.brows < 0 ? .0023f : .0033f) * face.brows + .00018f;
        a.y += innerLift * (1 - t) * (1 - t);
        a.y += side * face.lidSkew * .0015f * (.4f + .6f * archCurve);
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
    auto dark = Lerp(Shade(Fibre, .48f), Dye(0x221812, Fibre.a), .52f);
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
            float tuftLength = upper ? (.0031f + .0012f * face.sex) * (.62f + .38f * span + .06f * outer) * reach
                                     : .00145f * (.55f + .45f * span) * reach;
            float tuftCurl = upper ? (.32f + .14f * face.sex) + .20f * Grain(key + 2) + .06f * lockAngle : -.80f - .40f * Grain(key + 2);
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
                float width = (upper ? .000122f : .000038f) * (.84f + .32f * Grain(seed + 4)) * (.86f + .20f * span);
                // Keep roots on their lid rows, including during the blink.
                width *= Clamp(1 + .65f * face.lashWeight, .32f, 1.75f);
                length *= Clamp(1 + .34f * face.lashWeight, .55f, 1.45f);
                // Start nearly tangent to the plate, then curl up. A lower
                // lash bends away from the wet margin.
                auto tint = upper ? Shade(dark, .80f + .40f * Grain(seed + 5)) : Lerp(SkinTint, Lerp(dark, Fibre, .35f), Clamp(.42f + .38f * face.lashWeight + .18f * face.sex, .15f, .95f));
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
