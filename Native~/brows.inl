// The brow spans the steep roll from forehead to eye socket.
// Interpolate depth on the actual skin after offsetting each
// root in the XY plane. Bin triangles along the brow for reuse.
struct BrowSurface {
    struct Patch {
        Vec a, b, c;
        float inv;
    };
    vector<Patch> bins[16][16];
    static int Height(float y) { return std::clamp(int((y - 1.649f) * 250), 0, 15); }
    static int Bin(float x) { return std::clamp((int)(std::abs(x) * 250), 0, 15); }

    BrowSurface(const Tailor &surface, int side) {
        const auto &nodes = surface.human.p;
        for (int i = 0; i < surface.panels.size(); i++) {
            auto panel = surface.panels[i];

            auto a = nodes[panel.a];
            if (a.x * side < 0 || a.y < 1.645f || a.y > 1.72f || a.z < .046f) continue;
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
        float density = .24f - .04f * Fibre.r - .03f * face.sex;
        for (int vertex = 0; vertex < (int)sources.size(); vertex++) {
            int node = sources[vertex];
            auto q = human.p[node];
            if (q.y < 1.646f || q.y > 1.724f || q.z < .045f || q.x * side <= 0) continue;
            int j = 0;
            while (j < 11 && side * (q.x - arc[j + 1].x) > 0)
                j++;
            auto a = arc[j];
            auto b = arc[j + 1];
            float u = InverseLerp(a.x, b.x, q.x);
            float t = (j + u) / 12;
            auto on = Lerp(a, b, u);
            float width = (.0062f - .00118f * face.sex) * (1 - .51f * t * t);
            float mid = Max(clearance + .25f * width, on.y + .00043f);
            shape[vertex].x = (q.y - mid) / width;
            shape[vertex].y = density * Bell(q.x - on.x, .0042f) * (1 - .21f * t) * Smooth(-.09f, .125f, t);
        }
    }
    // Every hair is a separate fibre. Its direction turns along the brow:
    // the medial head rises almost vertically and fans out, in the body the
    // lower hairs climb outwards while the upper ones descend to meet them
    // on the ridge, and the tail lies along the arc. Length, thickness and
    // the taper of the tip differ from hair to hair.
    const float thickness = .0080f - .0022f * face.sex;
    const int count = scene ? 185 : 480 - int(60 * face.sex);
    for (int j = 0; j < count; j++) {
        int seed = face.seed + side * 481 + j * 7;
        // One hair in six is a fine stray off the common lie.
        bool stray = j % 6 == 5;
        float t = .955f * (j + Grain(seed)) / count;
        // Skin shows between the first hairs and at the very end.
        if (Grain(seed + 46) > .34f + .66f * Smooth(0, .15f, t)) continue;
        if (Grain(seed + 47) < Smooth(.78f, .99f, t)) continue;
        float head = Smooth(.25f, .03f, t), tail = Smooth(.50f, .95f, t);
        float band = thickness * (1 - .71f * t * t) * (.64f + .36f * Smooth(0, .21f, t));
        // Roots fill the band evenly; strays also start outside it.
        float v = (stray ? 2.3f : 2) * (Grain(seed + 2) - .5f);
        auto a = point(t);
        float middle = a.y + .06f * band;
        a.y = Max(middle + (.47f * v - .08f * head) * band, clearance);
        auto ahead = point(Min(1.f, t + .03f)), behind = point(Max(0.f, t - .03f));
        Vec along(ahead.x - behind.x, ahead.y - behind.y, 0);
        along = along.unit();
        Vec rise = Vec(-along.y, along.x, 0) * float(side);
        float group = std::sin(t * 61 + 2.7f * v + side * 2 + 9 * face.brows);
        float lie = Lerp(.44f, -.17f, .5f * Clamp(v, -1, 1) + .5f) * (1 - .66f * tail);
        float angle = Lerp(lie, 1.06f - .20f * v, head) + .26f * (Grain(seed + 4) - .5f) + .11f * group;
        if (stray) angle += .50f * (Grain(seed + 8) - .5f);
        // The shaft bends towards the temple; upright hairs bend the most.
        float bend = (.30f + .34f * Grain(seed + 9)) * (.45f + .80f * head) + .30f * Max(0.f, angle - .5f);
        float length = (.0047f + .0038f * Grain(seed + 1)) * (1 - .58f * tail) * (1 - .36f * head) *
                       (1 - .12f * face.sex) * (stray ? 1.16f : 1);
        // An upright hair ends at the upper edge of the brow.
        float room = middle + .5f * band + .0003f + .0009f * Grain(seed + 10) - a.y;
        length = Min(length, Max(.0022f, room / Max(.25f, std::sin(Max(.05f, angle - .5f * bend)))));
        float lift = .00042f + .00078f * Grain(seed + 3);
        float half = stray ? .000062f + .000030f * Grain(seed + 5)
                           : (.000100f + .000056f * Grain(seed + 5)) * (1 - .10f * face.sex);
        // Some tips stay blunt, others thin out over the last third.
        float taper = .50f + .42f * Grain(seed + 11);
        Vec normal = Vec(side * (.1f + .8f * t * t), -.07f, 1).unit();
        auto tint = Shade(Fibre, .68f + .60f * Grain(seed + 6));
        tint = Lerp(tint, SkinTint, (stray ? .34f : .12f) + .06f * t);
        const int steps = scene ? 3 : 5;
        if (scene) half *= 1.48f;
        Vec q = a;
        for (int row = 0; row <= steps; row++) {
            float u = float(row) / steps, bow = 4 * u * (1 - u);
            float turn = angle - bend * u;
            Vec heading = along * std::cos(turn) + rise * std::sin(turn);
            if (row) q += heading * (length / steps);
            q.y = Max(q.y, clearance);
            q.z = surface.Depth(q) + .00015f + lift * (.7f * bow + .45f * u);
            auto edge = Vec(-heading.y, heading.x, 0) * (half * (1 - taper * u * u));
            Ribbon(q, edge, u, tint, Brow, Grain(seed + 5), Pair(J::Head, J::Head, 0), normal);
        }
    }
}
