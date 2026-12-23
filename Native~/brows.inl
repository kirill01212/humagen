// The brow spans the steep roll from forehead to eye socket.
// Interpolate depth on the actual skin after offsetting each
// root in the XY plane. Bin triangles along the brow for reuse.
struct BrowSurface {
    struct Patch {
        Vec a, b, c;
        float inv;
    };
    vector<Patch> bins[16][16];
    static int Height(float y) { return std::clamp(int((y - 1.630f) * 128), 0, 15); }
    static int Bin(float x) { return std::clamp((int)(std::abs(x) * 250), 0, 15); }

    BrowSurface(const Tailor &surface, int side) {
        const auto &nodes = surface.human.p;
        for (int i = 0; i < surface.panels.size(); i++) {
            auto panel = surface.panels[i];

            auto a = nodes[panel.a];
            if (a.x * side < 0 || a.y < 1.625f || a.y > 1.755f || a.z < .042f) continue;
            auto b = nodes[panel.b];
            auto c = nodes[panel.c];
            int lo = Min(Bin(a.x), Min(Bin(b.x), Bin(c.x)));
            int hi = Max(Bin(a.x), Max(Bin(b.x), Bin(c.x)));
            int low = Height(std::min({a.y, b.y, c.y})), high = Height(std::max({a.y, b.y, c.y}));
            b -= a;
            c -= a;
            float det = b.x * c.y - b.y * c.x;
            if (std::abs(det) < 1e-11f) continue;
            Patch patch{a, b, c, 1 / det};
            for (int j = lo; j <= hi; j++)
                for (int k = low; k <= high; k++)
                    bins[j][k].push_back(patch);
        }
    }
    float Depth(Vec p) {
        float z = 0;
        const auto &bin = bins[Bin(p.x)][Height(p.y)];

        for (const auto &f : bin) {
            float x = p.x - f.a.x, y = p.y - f.a.y;
            float u = (x * f.c.y - y * f.c.x) * f.inv;
            float v = (y * f.b.x - x * f.b.y) * f.inv;
            if (u >= 0 && v >= 0 && u + v <= 1) z = Max(z, f.a.z + u * f.b.z + v * f.c.z);
        }
        return z > 0 ? z : p.z;
    }
};
void Eyebrow(int side, auto point) {
    // The inner hairs rise, the outer hairs lie along the ridge.
    // The two arches follow their own landmarks and follicle seeds.
    BrowSurface surface(*this, side);
    const float thickScale = std::exp(.65f * face.browThickness) * (1 + .14f * face.browWeight);
    const float thickness = thickScale * (.0054f - .0011f * face.sex);
    const float tPeak = Clamp(.68f + .16f * face.browPeak, .46f, .86f);
    auto Taper = [&](float t) { return (1 - .58f * Smooth(Max(.42f, tPeak - .08f), 1.f, t)) * (.86f + .14f * Smooth(0.f, .18f, t)); };
    float fibreLuma = .299f * Fibre.r + .587f * Fibre.g + .114f * Fibre.b;
    float clearance = 0;
    for (int col = 1; col < 14; col++)
        clearance = Max(clearance, human.p[Data.Lid(side, col, 3)].y + .00165f);
    {
        // Interpolate signed distance before applying the soft edge.
        // A colour baked at the sparse ridge vertices misses the arch
        // between rows. UV3.xy is free here, well above the throat.
        std::array<Vec, 13> arc;
        for (int j = 0; j < arc.size(); j++)
            arc[j] = point(j / 12.f);
        // The follicles and the shade between the hairs: single hairs do
        // not cover the skin completely.
        float density = (.070f - .014f * face.sex) * Clamp(1 - .82f * fibreLuma, .06f, 1.f);
        density *= Clamp(1 + .80f * face.browWeight, .08f, 1.9f) * Clamp(.72f + .28f * thickScale, .55f, 1.25f);
        for (int vertex = 0; vertex < (int)sources.size(); vertex++) {
            int node = sources[vertex];
            auto q = human.p[node];
            if (q.y < 1.625f || q.y > 1.755f || q.z < .042f || q.x * side <= 0) continue;
            int j = 0;
            while (j < 11 && side * (q.x - arc[j + 1].x) > 0)
                j++;
            auto a = arc[j];
            auto b = arc[j + 1];
            float u = InverseLerp(a.x, b.x, q.x);
            float t = (j + u) / 12;
            auto on = Lerp(a, b, u);
            float width = Max(.0032f, .70f * thickness * Taper(t));
            float mid = Max(clearance + .25f * width, on.y + .00020f);
            float dy = q.y - mid;
            float vertMask = Bell(dy, Max(.0052f, 1.55f * width));
            shape[vertex].x = Clamp(dy / width, -4.f, 4.f);
            shape[vertex].y = density * vertMask * Bell(q.x - on.x, .0038f) * (1 - .25f * t) * Smooth(-.06f, .14f, t);
        }
    }
    // Every hair is a separate fibre. Its direction turns along the brow:
    // the medial head rises almost vertically and fans out, in the body the
    // lower hairs climb outwards while the upper ones descend to meet them
    // on the ridge, and the tail lies along the arc. Length, thickness and
    // the taper of the tip differ from hair to hair.
    const int count = scene ? 440 : 580 - int(40 * face.sex);
    for (int j = 0; j < count; j++) {
        int seed = face.seed + side * 481 + j * 7;
        // One hair in five is a fine stray off the common lie.
        bool stray = j % 5 == 4;
        float t = .955f * (j + Grain(seed)) / count;
        // Skin shows between the first hairs and at the very end.
        if (Grain(seed + 46) > .34f + .66f * Smooth(0, .18f, t)) continue;
        if (Grain(seed + 47) < Smooth(.74f, .99f, t)) continue;
        float head = Smooth(.30f, .04f, t), tail = Smooth(.50f, .95f, t);
        float band = thickness * Taper(t);
        // Roots fill the band with a triangular profile: denser at
        // the centre, thinning softly towards both edges, so the
        // brow has no hard geometric edge.
        float v = (Grain(seed + 2) + Grain(seed + 13) - 1.f) * (stray ? 1.45f : 1.08f);
        float edgeFade = Smooth(.40f, 1.05f, std::abs(v));
        float headFade = Smooth(.22f, 0.f, t);
        float tailFade = Smooth(.78f, 1.f, t);
        auto a = point(t);
        float middle = a.y;
        a.y = Max(middle + (.48f * v - .04f * head) * band, clearance);
        auto ahead = point(Min(1.f, t + .03f)), behind = point(Max(0.f, t - .03f));
        Vec along(ahead.x - behind.x, ahead.y - behind.y, 0);
        along = along.unit();
        Vec rise = Vec(-along.y, along.x, 0) * float(side);
        float group = std::sin(t * 61 + 2.7f * v + side * 2 + 9 * face.brows);
        float lie = Lerp(.28f, -.12f, .5f * Clamp(v, -1, 1) + .5f) * (1 - .65f * tail);
        float angle = Lerp(lie, .68f - .16f * v, head) + .26f * (Grain(seed + 4) - .5f) + .11f * group;
        if (stray) angle += .50f * (Grain(seed + 8) - .5f);
        // The shaft bends towards the temple; upright hairs bend the most.
        float bend = (.28f + .30f * Grain(seed + 9)) * (.45f + .72f * head) + .25f * Max(0.f, angle - .5f);
        float bandFactor = Clamp(band / .0050f, .42f, 1.55f);
        float length = (.0036f + .0028f * Grain(seed + 1)) * (1 - .52f * tail) * (1 - .26f * head) *
                       (1 - .10f * face.sex) * (stray ? 1.12f : 1) * (.55f + .45f * bandFactor);
        // An upright hair ends at the upper edge of the brow.
        float topEdge = middle + (.38f + .34f * Grain(seed + 10)) * band + .0004f;
        float room = topEdge - a.y;
        length = Min(length, Max(.0022f, room / Max(.25f, std::sin(Max(.05f, angle - .5f * bend)))));
        float lift = .00042f + .00078f * Grain(seed + 3);
        float half = stray ? .000078f + .000040f * Grain(seed + 5)
                           : (.000084f + .000044f * Grain(seed + 5)) * (1 - .06f * face.sex);
        // Some tips stay blunt, others thin out over the last third.
        float taper = .50f + .42f * Grain(seed + 11);
        Vec normal = Vec(side * (.1f + .8f * t * t), -.07f, 1).unit();
        auto tint = Shade(Fibre, .68f + .60f * Grain(seed + 6));
        tint = Lerp(tint, SkinTint, (stray ? .40f : .20f) + .08f * t);
        const int steps = scene ? 3 : 5;
        // A fuller arch has broader shafts and stronger pigment between
        // follicles. Preserve the placement and number of hairs.
        half *= Clamp(1 + .52f * face.browWeight, .38f, 1.65f) * (.82f + .18f * Clamp(thickScale, .5f, 1.6f));
        half *= (1 - .32f * edgeFade) * (1 - .22f * headFade);
        float darkenAmt = (1 - .80f * Smooth(.42f, .78f, fibreLuma)) * .34f * face.browWeight;
        tint = Shade(tint, Clamp(1 - darkenAmt, .68f, 1.30f));
        tint = Lerp(tint, SkinTint, Clamp(.08f - .10f * face.browWeight + .36f * edgeFade + .28f * headFade + .18f * tailFade, .02f, .68f));
        if (scene) half *= 1.12f;
        Vec q = a;
        for (int row = 0; row <= steps; row++) {
            float u = float(row) / steps, bow = 4 * u * (1 - u);
            float turn = angle - bend * u;
            Vec heading = along * std::cos(turn) + rise * std::sin(turn);
            if (row) q += heading * (length / steps);
            q.y = Max(q.y, clearance);
            q.z = surface.Depth(q) + .00018f + lift * (.7f * bow + .45f * u);
            auto edge = Vec(-heading.y, heading.x, 0) * (half * (1 - taper * u * u));
            Ribbon(q, edge, u, tint, Brow, Grain(seed + 5), Pair(J::Head, J::Head, 0), normal);
        }
    }
}
