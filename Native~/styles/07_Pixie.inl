// Original procedural pixie cut, using the fitted HM08 scalp and HairLocks atlas.
void StylePixie() {
    const auto &nodes = human.p;
    const int salt = face.hairRGB ^ (face.seed * 493);
    // The eyebrows are already fitted and emitted when BuildLocks runs.
    // Use their actual upper extent, including the fine tips, for clearance.
    float browTop = 1.680f;
    for (int i = 0; i < int(vertices.size()); i++)
        if (detail[i].z == Brow) browTop = Max(browTop, vertices[i].y);
    const float browFloor = browTop + .0035f;

    // Front depth of the deformed forehead. Each fringe edge is checked in
    // this surface, not just at the centreline of its ribbon.
    struct Patch {
        Vec a, du, dv;
        float inv;
    };
    constexpr int bins = 24;
    std::array<vector<Patch>, bins * bins> forehead;
    auto Bin = [](float v, float origin) { return std::clamp(int((v - origin) * 125), 0, bins - 1); };
    if (!hat) {
        for (auto [a, b, c] : panels) {
            Vec p = nodes[a], q = nodes[b], r = nodes[c];
            if (Max(p.y, Max(q.y, r.y)) < browFloor || Max(p.z, Max(q.z, r.z)) < .025f) continue;
            Vec u = q - p, v = r - p;
            float det = u.x * v.y - u.y * v.x;
            if (std::abs(det) < 1e-10f) continue;
            int x0 = Bin(Min(p.x, Min(q.x, r.x)), -.096f), x1 = Bin(Max(p.x, Max(q.x, r.x)), -.096f);
            int y0 = Bin(Min(p.y, Min(q.y, r.y)), 1.64f), y1 = Bin(Max(p.y, Max(q.y, r.y)), 1.64f);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    forehead[y * bins + x].push_back({p, u, v, 1 / det});
        }
    }
    auto FrontDepth = [&](float x, float y) {
        float z = 0;
        for (const auto &f : forehead[Bin(y, 1.64f) * bins + Bin(x, -.096f)]) {
            float dx = x - f.a.x, dy = y - f.a.y;
            float u = (dx * f.dv.y - dy * f.dv.x) * f.inv;
            float v = (dy * f.du.x - dx * f.du.y) * f.inv;
            if (u >= -1e-5f && v >= -1e-5f && u + v <= 1.00001f)
                z = Max(z, f.a.z + u * f.du.z + v * f.dv.z);
        }
        return z;
    };

    struct Sample { Vec p, n; int seed; float edge; };
    vector<Sample> samples, fringe;
    const int rounds = scene || hat ? 3 : 2;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count * rounds; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) { u = 1 - u; v = 1 - v; }
            float w = 1 - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            float edge = Hairline(p) + .0032f * (Grain(seed + 2) - .5f);
            if (edge < -.0007f || n == Vec{} || (hat && p.y > 1.708f)) continue;
            if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) continue;
            samples.push_back({p, n, seed, edge});
            if (!hat && p.z > .038f && n.z > .39f && p.y > browFloor + .015f && p.y < 1.762f &&
                p.x > -.050f && p.x < .031f)
                fringe.push_back({p, n, seed, edge});
        }
    }

    constexpr int baseSteps = 4, fringeSteps = 6;
    int shellVertices = int(shellTangents.size()), shellTriangles = 0;
    int firstShell = int(vertices.size()) - shellVertices;
    for (int i = int(triangles.size()) - 3; i >= 0 && triangles[i] >= firstShell; i -= 3)
        shellTriangles++;
    int triangleBudget = (scene ? 18000 : 35000) - shellTriangles;
    int vertexBudget = (scene ? 22500 : 44000) - shellVertices;
    int fringeCards = std::min({int(fringe.size()), scene ? 300 : 550,
        triangleBudget / (2 * fringeSteps), vertexBudget / (2 * (fringeSteps + 1))});
    int cards = std::min({int(samples.size()), scene ? 1670 : 3300,
        (scene ? 2250 : 4000) - fringeCards,
        (triangleBudget - 2 * fringeSteps * fringeCards) / (2 * baseSteps),
        (vertexBudget - 2 * (fringeSteps + 1) * fringeCards) / (2 * (baseSteps + 1))});
    const auto binding = Pair(J::Head, J::Head, 0);

    for (int i = 0; i < cards; i++) {
        const auto &[p, n, seed, edge] = samples[(size_t(2 * i + 1) * samples.size()) / (2 * cards)];
        float r = Grain(seed + 3), a = Grain(seed + 4), w = Grain(seed + 5);
        float fade = Smooth(-.002f, .012f, edge);
        float crown = Smooth(1.685f, 1.762f, p.y);
        float front = Smooth(.010f, .065f, p.z) * Smooth(1.693f, 1.743f, p.y);
        float temple = Smooth(.041f, .067f, std::abs(p.x)) * Smooth(1.734f, 1.684f, p.y);
        float nape = Smooth(-.027f, -.076f, p.z) * Smooth(1.743f, 1.672f, p.y);
        float rear = Smooth(.005f, -.045f, p.z) * Smooth(1.754f, 1.698f, p.y);
        float rearLayer = Smooth(.010f, -.038f, p.z) * Smooth(1.688f, 1.722f, p.y) * Smooth(1.775f, 1.736f, p.y);
        float wave = std::sin(136 * p.x + 102 * p.z), group = std::sin(252 * p.x - 187 * p.z);
        Vec flow = Vec(.49f + .27f * wave, -.73f + .48f * crown, -.86f);
        flow = Lerp(flow, Vec(1.32f, -.57f, .43f), front);
        flow = Lerp(flow, Vec(.08f * Sign(p.x), -.72f, -.41f), Max(nape, temple));
        if (hat) flow = Vec(.13f * Sign(p.x), -1, -.33f);
        flow = ProjectOnPlane(flow, n).unit();
        if (flow == Vec{}) flow = ProjectOnPlane(right, n).unit();
        flow = (flow + Cross(n, flow) * (.16f * group + .25f * (r - .5f))).unit();
        Vec across = Cross(n, flow).unit();

        float length = (.009f + .019f * crown + .005f * front) * (.78f + .38f * r);
        length *= (.46f + .54f * fade) * (1 - .60f * temple) * (1 - .43f * nape);
        length += .0040f * rearLayer * fade;
        float lift = (.0030f + .0055f * crown + .0015f * front) * (.85f + .30f * w);
        lift *= (.42f + .58f * fade) * (1 - .49f * temple) * (1 - .38f * nape);
        lift += .0021f * rearLayer * fade;
        float shell = hat ? 0 : rear * (.00012f + (.0012f + .0008f * crown) * Smooth(.002f, .020f, edge));
        if (!hat && p.z > .038f && flow.y < 0)
            length = Min(length, Max(.002f, (p.y - browFloor - .004f) / -flow.y));
        if (hat) { length = Min(length, .010f); lift = Min(lift, .0022f); }
        float width = (scene ? .00265f : .0019f) * (.84f + .32f * a) * (.60f + .40f * fade) * (1 + .18f * rear);
        float row = a < .70f + .18f * rear ? 0 : a < .96f + .04f * rear ? .25f : .75f;
        float tile = row + .004f + .238f * Grain(seed + 41);
        if (row > 0) width *= .82f;
        auto tint = Lerp(Shade(Fibre, .89f + .25f * w + .05f * wave), SkinTint,
                         .30f * (1 - fade) + .06f * Max(temple, nape));
        float silver = Smooth(.40f, .84f, face.age) * (.056f + .31f * temple);
        if (Grain(seed + 38) < silver)
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * r);
        tint.a = .45f + .55f * fade;
        for (int k = 0; k <= baseSteps; k++) {
            float t = float(k) / baseSteps, crest = 4 * t * (1 - t);
            // Short nape fibres must clear the dark undercoat at their first
            // visible segment; retain a clipped lower edge and a raised tier above it.
            float h = shell * Smooth(0, .23f, t) + lift * t * (1.87f - 1.11f * t) - 2.3f * length * length * t * t;
            Vec centre = p + flow * (length * t) + n * h
                         + across * (length * (.055f * wave * crest + .12f * (a - .5f) * t * t));
            Vec half = (across + n * ((w - .5f) * .62f * t)) * (width * (1 - .70f * t * t));
            if (hat) centre.y = Min(centre.y, 1.712f - std::abs(half.y));
            Ribbon(centre, half, t, Shade(tint, .85f + .23f * t + .13f * crest), 8, tile, binding, n);
        }
    }

    // Three tiers of jagged, diagonal locks. The long inner tier reaches the
    // low corner, with progressively shorter, raised swaths over it.
    for (int i = 0; i < fringeCards; i++) {
        const auto &[p, n, seed, edge] = fringe[(size_t(2 * i + 1) * fringe.size()) / (2 * fringeCards)];
        float r = Grain(seed + 13), a = Grain(seed + 14), w = Grain(seed + 15);
        int layer = std::min(2, int(3 * Grain(seed + 16)));
        float endX = Min(.050f, p.x + .032f + .019f * r - .005f * layer);
        float diagonal = Smooth(-.028f, .046f, endX);
        float endY = browFloor + .005f + .024f * (1 - diagonal) + .0047f * layer + .005f * (a - .5f);
        endY = Max(browFloor + .004f, Min(p.y - .005f, endY));
        float dx = endX - p.x, dy = endY - p.y;
        float width = (scene ? .0032f : .00235f) * (.78f + .42f * w) * (1 - .12f * layer);
        Vec centres[fringeSteps + 1], halves[fringeSteps + 1];
        bool valid = true;
        for (int k = 0; k <= fringeSteps; k++) {
            float t = float(k) / fringeSteps, crest = 4 * t * (1 - t);
            Vec heading(dx * (1.22f - .44f * t), dy * (.62f + .76f * t), 0);
            heading = heading.unit();
            Vec half = Vec(-heading.y, heading.x, 0) * (width * (1 - .76f * t * t));
            Vec q(p.x + dx * t * (1.22f - .22f * t), p.y + dy * t * (.62f + .38f * t), p.z);
            q.y = Max(q.y, browFloor + std::abs(half.y));
            float z = FrontDepth(q.x, q.y);
            float zl = FrontDepth(q.x - half.x, q.y - half.y);
            float zr = FrontDepth(q.x + half.x, q.y + half.y);
            if (z <= 0 || zl <= 0 || zr <= 0) { valid = false; break; }
            float offset = (.0040f + .0018f * layer + .0009f * w) * Smooth(0, .37f, t) + .0015f * crest;
            q.z = k == 0 ? p.z : Max(z, Max(zl, zr)) + offset;
            centres[k] = q;
            halves[k] = half;
        }
        if (!valid) continue;
        float tileRow = layer == 0 ? 0 : .25f;
        float tile = tileRow + .004f + .238f * Grain(seed + 42);
        auto tint = Shade(Fibre, .87f + .11f * layer + .16f * r);
        float temple = Smooth(.038f, .060f, std::abs(p.x));
        float silver = Smooth(.40f, .84f, face.age) * (.056f + .31f * temple);
        if (Grain(seed + 38) < silver)
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * r);
        tint.a = .83f + .17f * Smooth(-.001f, .006f, edge);
        for (int k = 0; k <= fringeSteps; k++) {
            float t = float(k) / fringeSteps;
            Vec guide = Lerp(n, Vec(.36f * centres[k].x / .060f, 0, 1).unit(), t).unit();
            Ribbon(centres[k], halves[k], t, Shade(tint, .84f + .24f * t + .09f * 4 * t * (1 - t)),
                   8, tile, binding, guide);
        }
    }
}
