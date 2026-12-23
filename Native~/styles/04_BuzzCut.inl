// Original procedural clipped hair, sampling the fitted HM08 scalp and HairLocks atlas.
void StyleBuzzCut() {
    struct Sample {
        Vec p, n;
        int seed;
        float edge;
    };
    vector<Sample> samples;
    const auto &nodes = human.p;
    const int salt = face.hairRGB ^ (face.seed * 493);
    // Extra trials interleave the short cards over the same scalp patches.
    // The first count samples of each patch are the standard root sequence.
    const int rounds = scene ? 4 : 3;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count * rounds; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) {
                u = 1 - u;
                v = 1 - v;
            }
            float w = 1 - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            float edge = Hairline(p);
            if (edge < .0006f || n == Vec{}) continue;
            if (hat && p.y > 1.708f) continue;
            if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) continue;
            samples.push_back({p, n, seed, edge});
        }
    }

    // Count the existing shell before assigning the card quota. Select evenly
    // spaced sample indices across all patches, including the last patches.
    constexpr int steps = 4;
    int shellVertices = int(shellTangents.size()), shellTriangles = 0;
    int firstShell = int(vertices.size()) - shellVertices;
    for (int i = int(triangles.size()) - 3; i >= 0 && triangles[i] >= firstShell; i -= 3)
        shellTriangles++;
    int cards = std::min({int(samples.size()), scene ? 2160 : 3900,
        ((scene ? 18000 : 35000) - shellTriangles) / (2 * steps),
        ((scene ? 22500 : 44000) - shellVertices) / (2 * (steps + 1))});
    const auto binding = Pair(J::Head, J::Head, 0);
    for (int i = 0; i < cards; i++) {
        const auto &[p, n, seed, edge] = samples[(size_t(2 * i + 1) * samples.size()) / (2 * cards)];
        float r = Grain(seed + 3), a = Grain(seed + 4), w = Grain(seed + 5);
        float fade = Smooth(.0006f, .015f, edge);
        float temple = Smooth(.041f, .068f, std::abs(p.x)) * Smooth(1.743f, 1.681f, p.y);
        float clip = (.72f + .28f * fade) * (1 - .10f * temple);
        float shell = hat ? 0 : .00012f + (.0012f + .0008f * Smooth(1.677f, 1.764f, p.y)) * Smooth(.002f, .020f, edge);
        float height = Lerp(.00165f, .00225f, r) * clip;
        float reach = Lerp(.0039f, .0047f, w) * clip;
        float width = (scene ? .00315f : .00222f) * (.92f + .16f * a) * (.86f + .14f * fade);

        Vec flow = Vec(.12f * Sign(p.x), -.60f, -.88f);
        if (hat) {
            flow = Vec(.13f * Sign(p.x), -1, -.33f);
            height *= .90f;
        } else {
            flow += up * (2.1f * (1 - fade));
        }
        flow = ProjectOnPlane(flow, n).unit();
        if (flow == Vec{}) flow = ProjectOnPlane(right, n).unit();
        float angle = (a - .5f) * (.42f + 1.12f * fade);
        flow = (flow * std::cos(angle) + Cross(n, flow) * std::sin(angle)).unit();
        Vec across = Cross(n, flow).unit();

        // Most cards sample densely packed clipped fibres; occasional narrow
        // cards break the grain. The envelope stays at a uniform clip height.
        float row = w < .94f || fade < .65f ? 0 : .25f;
        float tile = row + .004f + .238f * Grain(seed + 41);
        if (row > 0) width *= .88f;
        auto tint = Lerp(Shade(Fibre, .98f + .16f * a), SkinTint, .72f * (1 - fade) + .05f * temple);
        float silver = Smooth(.40f, .84f, face.age) * (.056f + .31f * temple);
        if (Grain(seed + 38) < silver)
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * r);
        tint.a = .10f + .90f * fade;
        for (int k = 0; k <= steps; k++) {
            float t = float(k) / steps;
            // Rise through the shell before the textured portion begins.
            // The exposed length lies close to the skull even on the temples.
            float rise = shell * Smooth(0, .22f, t) + height * t * (2.35f - 1.35f * t);
            Vec centre = p + flow * (reach * t) + n * rise;
            Vec half = (across + n * ((r - .5f) * .16f * t)) * (width * (1 - .38f * t * t));
            if (hat) centre.y = Min(centre.y, 1.712f - std::abs(half.y));
            Ribbon(centre, half, t, Shade(tint, .88f + .19f * t), 8, tile, binding, n);
        }
    }
}
