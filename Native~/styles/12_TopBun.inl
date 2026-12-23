// Procedural geometry authored for Humagen (original code, no third-party assets).
void StyleTopBun() {
    const auto &nodes = human.p;
    float crownY = -9.f;
    Vec bunTop(0.f, -9.f, 0.f);
    for (int i : Data.ids) {
        Vec p = nodes[i];
        crownY = Max(crownY, p.y);
        if (std::abs(p.x) < .018f && p.z > -.036f && p.z < -.006f && p.y > bunTop.y) bunTop = p;
    }
    Vec bunBase = Vec(0.f, crownY - 0.005f, -0.024f);
    if (bunTop.y > -9.f) bunBase = Vec(0.f, bunTop.y + 0.0015f, bunTop.z);
    const Vec bunCenter = bunBase + Vec(0.f, .026f, -.006f);
    constexpr float rx = .041f, ry = .028f, rz = .039f;

    auto bindHead = Pair(J::Head, J::Head, 0);
    int salt = face.hairRGB ^ (face.seed * 493);

    int cardsLimit = scene ? 2120 : 3850;
    int trisLimit = scene ? 17200 : 34000;
    int vertsLimit = scene ? 21600 : 42800;
    int cardsUsed = 0, trisUsed = 0, vertsUsed = 0;
    auto budgetCommit = [&](int segs) {
        cardsUsed += 1;
        trisUsed += 2 * segs;
        vertsUsed += 2 * (segs + 1);
    };
    auto rowSeed = [&](int row, int sd) { return row * 0.25f + Grain(sd) * 0.24f; };
    auto tintBase = [&](int sd) {
        float a = Grain(sd + 4);
        auto tint = Shade(Fibre, 0.86f + 0.34f * a);
        float grey = Smooth(0.40f, 0.84f, face.age);
        float silver = grey * (0.056f + 0.12f * Grain(sd + 6));
        tint = Lerp(tint, Dye(0xb8a190, tint.a), Grain(sd + 38) < silver ? 0.21f + 0.18f * a : 0.f);
        return tint;
    };

    if (!hat) {
        // The underlayer runs from the gathered roots over the entire
        // ellipsoid. Carry each end past the pole before the atlas fades.
        int strandsA = scene ? 44 : 68;
        int segsA = scene ? 12 : 16;
        float halfA = scene ? .0068f : .0048f;
        for (int si = 0; si < strandsA; si++) {
            int seed = salt + 3000 + si * 613;
            float lon0 = float(si) * (Tau / float(strandsA)) + Grain(seed) * 0.018f;
            float twist = 2.65f + 0.13f * Grain(seed + 1);
            Vec pts[17];
            for (int j = 0; j <= segsA; j++) {
                float t = float(j) / float(segsA);
                float lat = Lerp(-0.45f * PI, 0.67f * PI, t);
                float lon = lon0 + twist * t;
                float cl = std::cos(lat), sl = std::sin(lat);
                Vec q = bunCenter + right * (rx * cl * std::cos(lon)) + back * (rz * cl * std::sin(lon)) +
                        up * (ry * sl);
                if (j == 0) q = Lerp(bunBase + up * 0.002f, q, 0.35f);
                q = Lerp(bunCenter, q, .924f);
                pts[j] = q;
            }
            auto tint = Shade(Fibre, (0.72f + 0.23f * Grain(seed + 5)) * (0.90f + 0.10f * Grain(seed + 6)));
            tint.a = 0.97f;
            int rowA = (si % 2 == 0) ? 0 : 1;
            for (int j = 0; j <= segsA; j++) {
                float t = float(j) / float(segsA);
                Vec q = pts[j];
                Vec dd = q - bunCenter;
                Vec sn = Vec(dd.x / (rx * rx), dd.y / (ry * ry), dd.z / (rz * rz)).unit();
                if (sn == Vec{}) sn = up;
                Vec pPrev = j > 0 ? pts[j - 1] : pts[j];
                Vec pNext = j + 1 <= segsA ? pts[j + 1] : pts[j];
                Vec tan = (pNext - pPrev).unit();
                if (tan == Vec{}) tan = up;
                Vec across = Cross(tan, sn).unit();
                if (across == Vec{}) across = right;
                float hw = halfA * (.25f + .75f * std::abs(std::cos(PI * Lerp(-.45f, .67f, t))));
                Ribbon(q, across * hw, t * t, tint, 8.125f, rowSeed(rowA, seed + 10), bindHead, sn, true);
            }
            budgetCommit(segsA);
        }

        // The outer locks wind up the sides and return into the crown.
        // Latitude now controls both height and radius, so a lock cannot
        // continue outwards once it starts wrapping over the top. Adjacent
        // strands share a fold and separate just enough to catch the light.
        for (int layer = 0; layer < 2; ++layer) {
            const bool fine = layer != 0;
            const int strands = fine ? (scene ? 20 : 36) : (scene ? 78 : 128);
            const int segs = scene ? 17 : 22;
            const float half = fine ? .00145f : (scene ? .0044f : .0032f);
            for (int si = 0; si < strands; ++si) {
                int seed = salt + (fine ? 8000 + si * 863 : 5000 + si * 719);
                float az = (si + .45f * Grain(seed)) * Tau / strands;
                float twist = 4.23f + .18f * std::sin(2 * az) + .11f * Grain(seed + 1);
                float fold = std::cos(6 * az + .67f * std::sin(3 * az));
                float height = .0026f * fold + .0013f * (Grain(seed + 2) - .5f);
                if (fine) height += .00165f;
                Vec pts[23], normalsAt[23];
                for (int j = 0; j <= segs; ++j) {
                    float t = float(j) / segs;
                    float lat = PI * Lerp(-.38f, .565f, t);
                    float ang = az + twist * t + .17f * std::sin(PI * t);
                    float cl = std::cos(lat), sl = std::sin(lat);
                    float x = cl * std::cos(ang), z = cl * std::sin(ang);
                    Vec q = bunCenter + right * (rx * x) + back * (rz * z) + up * (ry * sl);
                    Vec n = Vec(x / rx, sl / ry, -z / rz).unit();
                    float tuck = Smooth(.76f, 1.f, t);
                    float offset = height * std::sin(PI * t) - .006f * tuck;
                    pts[j] = q + n * offset;
                    normalsAt[j] = n;
                }
                auto tint = Shade(Fibre, 1.03f + .24f * fold + .21f * (Grain(seed + 4) - .5f));
                float tile = rowSeed(fine ? 3 : 1, seed + 12);
                for (int j = 0; j <= segs; ++j) {
                    float t = float(j) / segs;
                    Vec tan = (pts[std::min(j + 1, segs)] - pts[std::max(j - 1, 0)]).unit();
                    Vec across = Cross(tan, normalsAt[j]).unit();
                    float breadth = half * (.43f + .57f * std::sin(PI * t));
                    Ribbon(pts[j], across * breadth, t, tint, 8.f, tile, bindHead, normalsAt[j], true);
                }
                budgetCommit(segs);
            }
        }

        {
            int tieSides = 12;
            int tieSegs = 3;
            float rTie = 0.017f;
            for (int i = 0; i < tieSides; i++) {
                float a = (float(i) + 0.5f) * (Tau / float(tieSides));
                auto tint = Shade(Fibre, 0.42f + 0.26f * Grain(salt + 700 + i));
                tint.a = 0.95f;
                for (int j = 0; j <= tieSegs; j++) {
                    float t = float(j) / float(tieSegs);
                    float yy = 0.002f + 0.007f * t;
                    Vec c = bunBase + Vec(0.f, yy, -0.001f);
                    Vec axis = right * std::cos(a) + back * std::sin(a);
                    Vec edge = back * std::cos(a) - right * std::sin(a);
                    Vec q = c + axis * (rTie * 0.96f);
                    Ribbon(q, edge * (rTie * 0.32f), t, tint, 8.25f, Grain(41 + i) * 0.25f, bindHead, axis, true);
                }
                budgetCommit(tieSegs);
            }
        }
    }

    // Project combed locks on this head's triangles, including at the
    // temple. Bin triangles by ray direction to keep this an exact fit
    // without traversing the entire scalp for each point on a lock.
    const Vec head(0, crownY - .091f, -.012f);
    struct Facet { Vec ab, bc, ca, normal; float plane; };
    constexpr int resolution = 14;
    auto cell = [](float x) { return std::clamp(int((1 + x) * (.5f * resolution)), 0, resolution - 1); };
    auto index = [](int x, int y, int z) { return (x * resolution + y) * resolution + z; };
    vector<vector<int>> bins(resolution * resolution * resolution);
    vector<Facet> facets;
    for (auto [a, b, c] : panels) {
        Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
        if (Hairline(mid) < -.026f || (mid.y < 1.686f && std::abs(mid.x) > .067f && mid.z > -.022f))
            continue;
        Vec u = nodes[a] - head, v = nodes[b] - head, w = nodes[c] - head;
        Vec normal = Cross(v - u, w - u);
        float sign = Sign(Dot(normal, u));
        int id = int(facets.size());
        facets.push_back({Cross(u, v) * sign, Cross(v, w) * sign, Cross(w, u) * sign,
                          normal * sign, std::abs(Dot(normal, u))});
        // A ray through the triangle is a normalised convex combination
        // of its corner rays. Its pre-normalisation length is at least
        // the smallest pairwise dot product, which bounds the expansion.
        u = u.unit(); v = v.unit(); w = w.unit();
        float pad = 1.00001f - Min(Dot(u, v), Min(Dot(v, w), Dot(w, u)));
        Vec lo = Min(u, Min(v, w)), hi = Max(u, Max(v, w));
        for (int x = cell(lo.x - pad); x <= cell(hi.x + pad); ++x)
            for (int y = cell(lo.y - pad); y <= cell(hi.y + pad); ++y)
                for (int z = cell(lo.z - pad); z <= cell(hi.z + pad); ++z)
                    bins[index(x, y, z)].push_back(id);
    }
    auto exactRadius = [&](Vec d, float fallback) {
        int bin = index(cell(d.x), cell(d.y), cell(d.z));
        float best = 0;
        for (int id : bins[bin]) {
            const auto &f = facets[id];
            if (Dot(f.ab, d) < -1.e-9f || Dot(f.bc, d) < -1.e-9f || Dot(f.ca, d) < -1.e-9f) continue;
            float denominator = Dot(f.normal, d);
            if (denominator > 1.e-10f) best = Max(best, f.plane / denominator);
        }
        return best > 0 ? best : fallback;
    };
    // Supplement the original follicles with further independent
    // samples on each patch. Thin over all patches, never stop halfway
    // around the head when the remaining triangle allowance runs out.
    constexpr int rootSegs = 4;
    const int allowance = std::min({cardsLimit - cardsUsed,
                                    (trisLimit - trisUsed) / (2 * rootSegs),
                                    (vertsLimit - vertsUsed) / (2 * (rootSegs + 1))});
    struct Sample { Vec p, n; int seed; float edge; };
    vector<Sample> samples;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count * (hat ? 5 : 3); j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1.f) { u = 1.f - u; v = 1.f - v; }
            float w = 1.f - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            if (n == Vec{}) continue;
            float edge = Hairline(p);
            if (edge < 0.f || (std::abs(p.x) > .067f && p.y < 1.686f && p.z > -.022f)) continue;
            if (!hat && (p - bunBase).length2() < .009f * .009f) continue;
            if (hat) {
                float hem = 1.700f + .15f * (p.z - .002f);
                if (edge < .0025f || p.y > Min(1.697f, hem + .010f) ||
                    (p.z > .034f && p.y < hem - .003f)) continue;
            }
            samples.push_back({p, n, seed, edge});
        }
    }
    const int draw = std::min(allowance, int(samples.size()));
    for (int i = 0; i < draw; ++i) {
        const auto &[p, n, seed, edge] = samples[(size_t(2 * i + 1) * samples.size()) / (2 * draw)];
        float fade = Smooth(0, .014f, edge);
        float w = Grain(seed + 3), a = Grain(seed + 9);
        float crownK = Smooth(1.677f, 1.764f, p.y);
        float dist = (bunBase - p).length();
        Vec radial = (p - head).unit();
        float radius = (p - head).length();
        Vec toBun = ProjectOnPlane(bunBase - p, radial).unit();
        if (toBun == Vec{}) toBun = ProjectOnPlane(back, radial).unit();
        // Side locks ascend into the sweep. Purely horizontal cards above
        // the ear would cross the bare temple before they reach the bun.
        float temple = Smooth(.040f, .065f, std::abs(p.x)) * Smooth(-.041f, -.005f, p.z);
        Vec swept = ProjectOnPlane(Vec(0, .84f, -.87f), radial).unit();
        float drawBack = hat ? .81f : .62f * temple * Smooth(1.745f, 1.690f, p.y);
        Vec flow = Lerp(toBun, swept, drawBack).unit();
        float group = std::sin(185 * p.x + 146 * p.z + 103 * p.y);
        flow = (flow + Cross(radial, flow) * (.055f * group + .101f * (a - .5f))).unit();
        if (flow == Vec{}) continue;
        float span = .026f + .012f * crownK + Min(.014f, dist * .065f);
        if (hat) span = .024f;
        span *= (.84f + .32f * w) * (.70f + .30f * fade);
        // Keep the crest of the combed hair below the band.
        if (hat && flow.y > .08f) span = Min(span, (1.700f - p.y) / flow.y);
        float arc = Min(span, .95f * dist) / Max(.05f, radius);
        float lift = (hat ? .0021f : .0045f + .0011f * crownK) * (.91f + .18f * a);
        lift *= .48f + .52f * fade;
        float breadth = (scene ? .00475f : .00345f) * (.85f + .30f * w);
        breadth *= hat ? 1.22f : .48f + .52f * fade;
        int row = Grain(seed + 50) < .60f ? 0 : 1;
        float tile = rowSeed(row, seed + 41);
        auto tint = Shade(tintBase(seed), .98f + .065f * group);
        auto rootTint = Lerp(tint, SkinTint, (hat ? .10f : .40f) * (1 - fade));
        for (int j = 0; j <= rootSegs; ++j) {
            float t = float(j) / rootSegs;
            float c = std::cos(arc * t), s = std::sin(arc * t);
            Vec direction = radial * c + flow * s;
            Vec tangent = flow * c - radial * s;
            Vec normal = Lerp(n, direction, .7f * t).unit();
            float crest = 4 * t * (1 - t);
            float h = .00048f + lift * (.84f * crest + .24f * t);
            // Clear the curvature across the first pair of ribbon edges.
            Vec q = j == 0 ? p + n * .00036f : head + direction * (exactRadius(direction, radius) + h);
            float entry = hat ? .46f : .12f + .43f * fade;
            float shape = Lerp(entry, 1.f, Smooth(0, .33f, t)) * (1 - .75f * t * t);
            Vec width = Cross(normal, tangent).unit() * (breadth * shape);
            auto colour = Lerp(rootTint, tint, Smooth(0, .62f, t));
            colour.a = Lerp(hat ? .87f : .13f + .84f * fade, 1.f, Smooth(.09f, .56f, t));
            Ribbon(q, width, t, Shade(colour, .89f + .17f * crest + .09f * t),
                   8.f, tile, bindHead, normal);
        }
    }
}
