// Procedural geometry authored for Humagen (original code, no third-party assets).
void StyleTwinBraids() {
    const auto &nodes = human.p;
    float occZ = 9.f, earMaxX = 0.f, earMinY = 9.f, earMinZ = 9.f, earMaxZ = -9.f;
    for (auto pr : panels) {
        Vec vs[3] = {nodes[pr.a], nodes[pr.b], nodes[pr.c]};
        for (int q = 0; q < 3; q++) {
            Vec p = vs[q];
            if (p.y > 1.62f && p.z < 0.f) occZ = Min(occZ, p.z);
            if (std::abs(p.x) > 0.068f && p.y > 1.60f && p.y < 1.70f && p.z > -0.05f && p.z < 0.03f) {
                earMaxX = Max(earMaxX, std::abs(p.x));
                earMinY = Min(earMinY, p.y);
                earMinZ = Min(earMinZ, p.z);
                earMaxZ = Max(earMaxZ, p.z);
            }
        }
    }
    if (earMaxX <= 0.f) earMaxX = 0.082f;
    if (earMinY >= 9.f) { earMinY = 1.614f; earMinZ = -0.039f; earMaxZ = 0.025f; }
    if (occZ >= 9.f) occZ = -0.09f;

    auto bindHead = Pair(J::Head, J::Head, 0);
    int salt = face.hairRGB ^ (face.seed * 493);

    // Reserve both complete plaits, including ties and tips, before sampling
    // scalp detail. No shape of skull can truncate the second braid.
    constexpr int portraitSegs = 56;
    const int braidSegs = scene ? 42 : portraitSegs;
    const int sides = scene ? 6 : 8;
    const int fibers = scene ? 2 : 3;
    const int tasselN = scene ? 20 : 28;
    const int tieSides = 12, tieSegs = 2, tasselSegs = 4;
    const int braidCards = 6 * (sides + fibers);
    const int tailCards = braidCards + 2 * (tieSides + tasselN);
    const int tailTris = 2 * braidCards * (braidSegs + 1) + 4 * (tieSides * tieSegs + tasselN * tasselSegs);
    // Four steps per scalp card. Keep 800 triangles and 900 vertices
    // clear for the standard shell.
    const int rootsLeft = std::min({(scene ? 2250 : 4000) - tailCards,
                                    ((scene ? 17200 : 34200) - tailTris) / 8,
                                    ((scene ? 21600 : 43100) - tailTris - 2 * tailCards) / 10});
    auto rowSeed = [&](int row, int sd) { return row * 0.25f + Grain(sd) * 0.24f; };
    auto tintBase = [&](int sd, float edge) {
        float a = Grain(sd + 4);
        auto tint = Shade(Fibre, 0.86f + 0.34f * a);
        float grey = Smooth(0.40f, 0.84f, face.age);
        float silver = grey * (0.056f + 0.12f * Grain(sd + 6));
        tint = Lerp(tint, Dye(0xb8a190, tint.a), Grain(sd + 38) < silver ? 0.21f + 0.18f * a : 0.f);
        if (edge < 0.006f) tint = Shade(tint, 1.f + 0.10f * (1.f - Smooth(0.f, 0.006f, edge)));
        return tint;
    };

    float y0 = earMinY + 0.022f;
    // Use the neck seam in head coordinates, so the plaits fall more
    // vertically on smaller frames and clear broader shoulders in a turn.
    float neckHalf = 0;
    for (int k : Border) neckHalf = Max(neckHalf, std::abs(nodes[k].x));
    const float broad = Smooth(.044f, .0505f, neckHalf);
    const float yEnd = 1.472f + .006f * broad;
    Vec braidStartL = Vec(-(earMaxX * 0.48f + 0.014f), y0,
                          Min(earMinZ - 0.012f, occZ + 0.022f));
    Vec braidStartR = Vec((earMaxX * 0.48f + 0.014f), y0,
                          Min(earMinZ - 0.012f, occZ + 0.022f));

    // Fit the combed ribbons to the actual skin. Bin head triangles by
    // stereographic projection from below the skull. Nearby directions
    // share a short list, even at the crown and along the centre part.
    const Vec centreOfHead(0, 1.678f, 0);
    constexpr int cells = 36;
    auto project = [](Vec v) { return v / Max(0.001f, v.length() + v.y); };
    auto cell = [&](float x) { return std::clamp(int((0.5f + x * 0.35f) * cells), 0, cells - 1); };
    struct Facet { Vec ab, bc, ca, normal; float plane; };
    vector<Facet> facets;
    std::array<vector<int>, cells * cells> bins;
    for (auto [a, b, c] : panels) {
        Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
        if (mid.y < 1.590f || Hairline(mid) < -0.022f) continue;
        Vec u = nodes[a] - centreOfHead, v = nodes[b] - centreOfHead, w = nodes[c] - centreOfHead;
        Vec n = Cross(v - u, w - u);
        float sign = Sign(Dot(n, u));
        int index = int(facets.size());
        facets.push_back({Cross(u, v) * sign, Cross(v, w) * sign, Cross(w, u) * sign,
                          n * sign, std::abs(Dot(n, u))});
        Vec p = project(u), q = project(v), r = project(w);
        Vec lo = Min(p, Min(q, r)), hi = Max(p, Max(q, r));
        // Allow for the slight outward curvature of projected edges.
        for (int z = cell(lo.z - 0.018f); z <= cell(hi.z + 0.018f); ++z)
            for (int x = cell(lo.x - 0.018f); x <= cell(hi.x + 0.018f); ++x)
                bins[z * cells + x].push_back(index);
    }
    auto fitted = [&](Vec p, float clearance) {
        Vec d = (p - centreOfHead).unit(), q = project(d);
        float radius = 0;
        for (int i : bins[cell(q.z) * cells + cell(q.x)]) {
            const auto &f = facets[i];
            if (Dot(f.ab, d) < -1.e-9f || Dot(f.bc, d) < -1.e-9f || Dot(f.ca, d) < -1.e-9f) continue;
            float denom = Dot(f.normal, d);
            if (denom > 1.e-10f) radius = Max(radius, f.plane / denom);
        }
        return radius > 0 ? centreOfHead + d * (radius + clearance) : p;
    };

    // The occipital radius varies independently of ear width. Seat each
    // braid on its own fitted scalp patch, then ease into the long free
    // section, which retains the clearance behind the collar.
    const Vec deltaL = fitted(braidStartL + up * 0.006f, 0.0028f) - braidStartL;
    const Vec deltaR = fitted(braidStartR + up * 0.006f, 0.0028f) - braidStartR;
    auto axisAt = [&](Vec start, float s, float u) {
        float y = Lerp(y0, yEnd, u);
        float x0 = std::abs(start.x);
        float xTgt = 0.071f + 0.003f * std::sin(u * 3.f);
        float x = s * Lerp(x0, xTgt, Smooth(0.f, 0.35f, u));
        // Leave the nape before turning down. The lower arc follows the
        // outer carrier envelope even when the head turns thirty degrees.
        float z = Lerp(start.z, -.124f, 1.f - std::exp(-5.f * u)) - .058f * u;
        z += .014f * u * u - .023f * broad * Smooth(.10f, .95f, u);
        float root = Max(0.f, 1.f - u / 0.21f);
        return Vec(x, y, z) + (s < 0.f ? deltaL : deltaR) * (root * root);
    };

    struct Root { Vec p, normal; float edge; int seed; };
    vector<Root> samples;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1.f) { u = 1.f - u; v = 1.f - v; }
            float w = 1.f - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            if (n == Vec{}) continue;
            float edge = Hairline(p);
            if (edge < 0.0005f) continue;
            bool temple = std::abs(p.x) > 0.046f && p.z > earMinZ - 0.013f && p.z < earMaxZ + 0.021f;
            if (temple && p.y < 1.691f) continue;
            if (hat && (p.y > 1.699f || p.z > 0.038f || edge < 0.003f)) continue;
            samples.push_back({p, n, edge, seed});
        }
    }
    // Spread any reduction evenly over the whole surface instead of
    // exhausting the root budget partway through a panel traversal.
    const int count = int(samples.size());
    const int primary = std::min(count, rootsLeft);
    const int secondary = std::min(rootsLeft - primary, hat ? count * 2 : count * 2 / 3);
    for (int i = 0; i < count; ++i) {
        const auto &[p, n, edge, seed] = samples[i];
        const float s = Sign(p.x);
        const Vec target = s < 0.f ? braidStartL + deltaL : braidStartR + deltaR;
        Vec flow = ProjectOnPlane(target - p, n).unit();
        flow = (flow + ProjectOnPlane(Vec(0.f, -0.15f, -0.25f), n).unit() * 0.3f).unit();

        // A direct projection towards the low tie runs sideways (sometimes
        // downwards) on the forehead. Lift off the hairline first, then
        // turn back over the temple and finally towards the gathering point.
        const float front = Smooth(0.020f, 0.069f, p.z);
        const float temple = Smooth(0.046f, 0.065f, std::abs(p.x)) * Smooth(-0.065f, -0.023f, p.z);
        const float centre = Smooth(0.021f, 0.002f, std::abs(p.x)) * Smooth(-0.044f, 0.013f, p.z);
        const float margin = Smooth(0.033f, 0.004f, edge);
        const float lift = Max(centre, Max(front, temple) * (0.46f + 0.54f * margin));
        const float lateral = 0.26f - 0.21f * centre + 0.07f * std::sin(253.f * p.x + 44.f * p.z);
        Vec swept = ProjectOnPlane(Vec(s * lateral, 0.17f + margin * (0.36f + front * 0.52f), -1.f), n).unit();
        if (swept != Vec{}) flow = Lerp(flow, swept, lift).unit();
        if (flow == Vec{}) continue;
        const float fade = Smooth(0.001f, 0.014f, edge);
        float dist = (target - p).length();
        float span = (0.018f + 0.014f * Grain(seed + 2) + Min(0.015f, dist * 0.04f)) * (0.67f + 0.33f * fade);
        if (temple > 0 && flow.y < -0.05f) span = Min(span, (p.y - 1.690f) / -flow.y);
        if (span < 0.005f) continue;
        if (hat && flow.y > 0.08f) span = Min(span, (1.702f - p.y) / flow.y);
        auto tint = tintBase(seed, edge);
        tint = Lerp(tint, SkinTint, 0.19f * (1.f - fade));
        tint.a = Lerp(0.35f, 1.f, fade);
        const float breadth = (scene ? 0.00186f : 0.00145f) * (0.80f + 0.4f * Grain(seed + 3)) *
                              (0.62f + 0.38f * fade);
        const float rise = (0.0024f + 0.0017f * fade) * (hat ? 0.55f : 1.f);
        const int row = fade < 0.4f || Grain(seed + 50) > 0.71f ? 1 : 0;
        auto comb = [&](Vec direction, float length, float width, float height, float bend, float tile, Color col) {
            int first = int(vertices.size());
            Comb(p, n, direction, length, width, height, bend, tile, col, 4, 8, bindHead);
            for (int v = first; v < int(vertices.size()); v += 2) {
                float t = detail[v].y;
                float clearance = 0.00088f + height * (3.4f * t * (1.f - t) + 0.38f * t);
                float entry = Lerp(0.12f + 0.22f * fade, 1.f, Smooth(0.f, 0.4f, t));
                Vec mid = (vertices[v] + vertices[v + 1]) * 0.5f;
                for (int j = v; j < v + 2; ++j) {
                    vertices[j] = fitted(Lerp(mid, vertices[j], entry), clearance);
                    colors[j].a = Pixel::channel(Lerp(col.a, 1.f, Smooth(0.08f, 0.57f, t)));
                }
            }
        };
        if ((i + 1) * primary / count != i * primary / count) {
            comb(flow, span, breadth, rise, 0.0015f * (Grain(seed + 5) - 0.5f), rowSeed(row, seed + 41), tint);
        }
        int layers = (i + 1) * secondary / count - i * secondary / count;
        for (int layer = 0; layer < layers; ++layer) {
            const float sweep = (hat ? 0.46f : 0.24f) * (Grain(seed + 57 + layer) - 0.5f);
            Vec fine = (flow + Cross(n, flow) * sweep).unit();
            int tile = !hat && (fade < 0.7f || Grain(seed + 56) < 0.24f) ? 3 : 1;
            comb(fine, span * 0.94f, breadth * 0.77f, rise * 1.08f, 0.0012f * (Grain(seed + 6 + layer) - 0.5f),
                 rowSeed(tile, seed + 43 + layer), Shade(tint, 1.06f));
        }
    }

    constexpr float tieAt = 0.76f;
    constexpr float cycles = 3.18f;
    for (int side = 0; side < 2; side++) {
        float s = side == 0 ? -1.f : 1.f;
        Vec start = side == 0 ? braidStartL : braidStartR;
        int seedS = salt + (side == 0 ? 2100 : 2600);
        auto tint = Shade(Fibre, 0.86f + 0.34f * Grain(seedS + 4));
        tint.a = 0.97f;
        Vec tieC = axisAt(start, s, tieAt);
        Vec tasselBase = axisAt(start, s, tieAt - 0.009f);
        Vec axisDown = (axisAt(start, s, tieAt + 0.005f) - axisAt(start, s, tieAt - 0.005f)).unit();

        for (int k = 0; k < 3; k++) {
            float phi = float(k) * (Tau / 3.f);
            // Sample the figure eight finely enough to round the crossings.
            // The strands draw together under the elastic so their combined
            // diameter never exceeds the band at the join.
            struct Section { Vec p, across, normal; float r, theta; };
            Section sections[portraitSegs + 2];
            for (int j = 0; j <= braidSegs; j++) {
                float u = float(j) / float(braidSegs);
                float ub = u * tieAt;
                float theta = u * cycles * Tau + phi;
                float gather = Smooth(0.81f, 1.f, u);
                float release = Smooth(0.f, 0.11f, u);
                float rStr = Lerp(0.0074f, 0.0052f, u) * (1.f - 0.34f * gather) * (0.20f + 0.80f * release);
                float ampA = rStr * (0.54f + 0.77f * release) * (1.f - 0.55f * gather);
                float ampB = rStr * (0.33f + 0.53f * release) * (1.f - 0.55f * gather);
                Vec ax = axisAt(start, s, ub);
                Vec aPrev = axisAt(start, s, Max(0.f, ub - 0.005f));
                Vec aNext = axisAt(start, s, Min(1.f, ub + 0.005f));
                Vec axisTan = (aNext - aPrev).unit();
                Vec e1 = ProjectOnPlane(right, axisTan).unit();
                Vec e2 = Cross(axisTan, e1).unit();
                Section &sec = sections[j];
                sec.p = ax + e1 * (ampA * std::sin(theta)) + e2 * (ampB * std::sin(2.f * theta));
                sec.r = rStr;
                sec.theta = theta;
            }
            // Keep the opaque portion of each bundle through the full weave.
            // Only its final tucked segment fades, inside the elastic.
            Section &end = sections[braidSegs + 1];
            end = sections[braidSegs];
            end.p += axisDown * 0.0024f;
            end.r *= 0.8f;
            for (int j = 0; j <= braidSegs + 1; j++) {
                auto &sec = sections[j];
                Vec prev = j == 0 ? sec.p : sections[j - 1].p;
                Vec next = j == braidSegs + 1 ? sec.p : sections[j + 1].p;
                Vec tangent = (next - prev).unit();
                sec.across = ProjectOnPlane(right, tangent).unit();
                sec.normal = Cross(tangent, sec.across).unit();
            }
            for (int i = 0; i < sides; i++) {
                float a0 = float(i) * (Tau / float(sides));
                float a1 = float(i + 1) * (Tau / float(sides));
                float tile = Grain(seedS + 40 + k * 11 + i) * 0.49f;
                for (int j = 0; j <= braidSegs + 1; j++) {
                    const auto &sec = sections[j];
                    float u = j > braidSegs ? 1.f : 0.39f * float(j) / float(braidSegs);
                    Vec n0 = sec.across * std::cos(a0) + sec.normal * std::sin(a0);
                    Vec n1 = sec.across * std::cos(a1) + sec.normal * std::sin(a1);
                    Vec q = sec.p + (n0 + n1) * (0.5f * sec.r);
                    Vec hw = (n1 - n0) * (0.5f * sec.r);
                    auto col = Shade(tint, 0.84f + 0.37f * (0.5f + 0.5f * std::sin(2.f * sec.theta)));
                    Ribbon(q, hw, u, col, 8.125f, tile, bindHead, n0, true);
                    anatomy.back() = Attr(n1.x, n1.y, n1.z, -(1.f + u));
                }
            }
            for (int fb = 0; fb < fibers; fb++) {
                float afb = phi + float(fb + 1) * (Tau / float(fibers + 1)) + 0.6f;
                int rowF = (fb % 2 == 0) ? 1 : 3;
                for (int j = 0; j <= braidSegs; j++) {
                    float u = float(j) / float(braidSegs);
                    const auto &sec = sections[j];
                    Vec radial = sec.across * std::cos(afb) + sec.normal * std::sin(afb);
                    Vec across = sec.normal * std::cos(afb) - sec.across * std::sin(afb);
                    Vec q = sec.p + radial * (sec.r + 0.00035f);
                    float hwF = (scene ? 0.0019f : 0.0012f) * (1.f - 0.70f * u * u) *
                                (0.16f + 0.84f * Smooth(0.f, 0.11f, u));
                    Ribbon(q, across * hwF, u, Shade(tint, 1.05f), 8.f,
                           rowSeed(rowF, seedS + 60 + k * 13 + fb), bindHead, radial, true);
                }
            }
        }

        {
            float rTie = 0.0068f;
            Vec axisTan = axisDown;
            Vec te1 = right - axisTan * Dot(axisTan, right);
            if (te1.length2() < 0.05f) te1 = right;
            te1 = te1.unit();
            if (te1 == Vec{}) te1 = right;
            Vec te2 = Cross(axisTan, te1).unit();
            if (te2 == Vec{}) te2 = back;
            for (int i = 0; i < tieSides; i++) {
                float a0 = float(i) * (Tau / float(tieSides));
                float a1 = float(i + 1) * (Tau / float(tieSides));
                Vec n0 = te1 * std::cos(a0) + te2 * std::sin(a0);
                Vec n1 = te1 * std::cos(a1) + te2 * std::sin(a1);
                auto tintT = Shade(Fibre, 0.42f + 0.10f * Grain(seedS + 90 + i));
                tintT.a = 0.95f;
                for (int j = 0; j <= tieSegs; j++) {
                    float t = float(j) / float(tieSegs);
                    Vec c = tieC + axisTan * ((t - 0.5f) * 0.006f);
                    Vec q = c + (n0 + n1) * (0.5f * rTie);
                    Vec edge = (n1 - n0) * (0.5f * rTie);
                    Ribbon(q, edge, t, tintT, 8.25f, Grain(seedS + 95 + i) * 0.25f, bindHead, n0, true);
                }
            }
        }

        {
            for (int i = 0; i < tasselN; i++) {
                float a = float(i) * (Tau / float(tasselN)) + Grain(seedS + 120 + i) * 0.5f;
                Vec drift = right * std::cos(a) + back * std::sin(a);
                float len = 0.036f + 0.012f * Grain(seedS + 140 + i);
                Vec ptsT[6];
                for (int j = 0; j <= tasselSegs; j++) {
                    float t = float(j) / float(tasselSegs);
                    Vec q = tasselBase + axisDown * (len * t) + drift * (0.002f + 0.008f * t);
                    ptsT[j] = q;
                }
                int row = (i % 3 == 0) ? 0 : ((i % 2 == 0) ? 1 : 3);
                auto col = Shade(tint, 0.9f + 0.25f * Grain(seedS + 150 + i));
                for (int j = 0; j <= tasselSegs; j++) {
                    float t = float(j) / float(tasselSegs);
                    Vec pPrev = j > 0 ? ptsT[j - 1] : ptsT[j];
                    Vec pNext = j + 1 <= tasselSegs ? ptsT[j + 1] : ptsT[j];
                    Vec tan = (pNext - pPrev).unit();
                    if (tan == Vec{}) tan = Vec(0.f, -1.f, 0.f);
                    Vec across = Cross(tan, drift).unit();
                    if (across == Vec{}) across = right;
                    float hw = (scene ? 0.0050f : 0.0036f) * (1.f - 0.75f * t * t);
                    Ribbon(ptsT[j], across * hw, t, col, 8.f, rowSeed(row, seedS + 160 + i), bindHead, drift, true);
                }
            }
        }
    }
}
