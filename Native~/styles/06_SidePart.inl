// Original procedural side part, using fitted HM08 scalp geometry and HairLocks.
void StyleSidePart() {
    const auto &nodes = human.p;
    const int salt = face.hairRGB ^ (face.seed * 493);
    // Index the actual crown in the XZ plane. The long combed locks can bend
    // around the skull without making a high ridge on a narrower head.
    struct Patch {
        Vec a, du, dv;
        float inv;
    };
    constexpr int bins = 24;
    std::array<vector<Patch>, bins * bins> crownSurface;
    auto Bin = [](float v, float origin) { return std::clamp(int((v - origin) * 125), 0, bins - 1); };
    float skullWidth = .055f;
    if (!hat) {
        for (auto [a, b, c] : panels) {
            Vec p = nodes[a], q = nodes[b], r = nodes[c];
            if (Min(p.y, Min(q.y, r.y)) < 1.687f) continue;
            if (p.y > 1.715f) skullWidth = Max(skullWidth, std::abs(p.x));
            Vec s(p.x, p.z, p.y), u(q.x - p.x, q.z - p.z, q.y - p.y), v(r.x - p.x, r.z - p.z, r.y - p.y);
            float det = u.x * v.y - u.y * v.x;
            if (std::abs(det) < 1e-10f) continue;
            int x0 = Bin(Min(p.x, Min(q.x, r.x)), -.096f), x1 = Bin(Max(p.x, Max(q.x, r.x)), -.096f);
            int z0 = Bin(Min(p.z, Min(q.z, r.z)), -.112f), z1 = Bin(Max(p.z, Max(q.z, r.z)), -.112f);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    crownSurface[z * bins + x].push_back({s, u, v, 1 / det});
        }
    }
    auto SurfaceHeight = [&](float x, float z) {
        float y = 0;
        for (const auto &f : crownSurface[Bin(z, -.112f) * bins + Bin(x, -.096f)]) {
            float dx = x - f.a.x, dz = z - f.a.y;
            float u = (dx * f.dv.y - dz * f.dv.x) * f.inv;
            float v = (dz * f.du.x - dx * f.du.y) * f.inv;
            if (u >= -1e-5f && v >= -1e-5f && u + v <= 1.00001f)
                y = Max(y, f.a.z + u * f.du.z + v * f.dv.z);
        }
        return y;
    };
    auto PartX = [&](float z) {
        return -skullWidth * (.57f - .15f * Smooth(.067f, -.042f, z));
    };
    constexpr float partBack = -.039f;
    float partFront = partBack;
    if (!hat) {
        // Find the actual front intersection of the off-centre part and
        // hairline on this head. The part continues back towards the crown.
        for (float z = .094f; z > partBack; z -= .001f) {
            float x = PartX(z), y = SurfaceHeight(x, z);
            if (y > 1.710f && Hairline(Vec(x, y, z)) > .0005f) {
                partFront = z;
                break;
            }
        }
    }
    const int partCards = partFront > partBack + .024f ? (scene ? 40 : 60) : 0;
    auto PartMask = [&](Vec p) {
        return partCards ? Smooth(partBack - .006f, partBack + .005f, p.z) *
                           Smooth(partFront + .009f, partFront, p.z) * Smooth(1.707f, 1.728f, p.y) : 0.f;
    };

    struct Sample { Vec p, n; int seed; float edge; };
    vector<Sample> samples;
    const int rounds = scene || hat ? 3 : 2;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        // Supplemental samples continue the standard sequence in each patch.
        for (int j = 0; j < count * rounds; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) { u = 1 - u; v = 1 - v; }
            float w = 1 - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            float edge = Hairline(p);
            if (edge < .0005f || n == Vec{} || (hat && p.y > 1.708f)) continue;
            if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) continue;
            if (PartMask(p) > .50f && std::abs(p.x - PartX(p.z)) < .0018f) continue;
            samples.push_back({p, n, seed, edge});
        }
    }
    constexpr int steps = 4;
    int shellVertices = int(shellTangents.size()), shellTriangles = 0;
    int firstShell = int(vertices.size()) - shellVertices;
    for (int i = int(triangles.size()) - 3; i >= 0 && triangles[i] >= firstShell; i -= 3)
        shellTriangles++;
    int cards = std::min({int(samples.size()), scene ? 2020 : 3820,
        (scene ? 2250 : 4000) - partCards,
        ((scene ? 18000 : 35000) - shellTriangles) / (2 * steps) - partCards,
        ((scene ? 22500 : 44000) - shellVertices) / (2 * (steps + 1)) - partCards});
    const auto binding = Pair(J::Head, J::Head, 0);

    for (int i = 0; i < cards; i++) {
        const auto &[p, n, seed, edge] = samples[(size_t(2 * i + 1) * samples.size()) / (2 * cards)];
        float r = Grain(seed + 3), a = Grain(seed + 4), w = Grain(seed + 5);
        float fade = Smooth(.0005f, .013f, edge);
        float comb = Smooth(1.698f, 1.733f, p.y) * Smooth(-.061f, -.023f, p.z);
        float part = PartX(p.z), partMask = PartMask(p);
        float side = Sign(p.x - part);
        float distance = std::abs(p.x - part);
        float valley = Lerp(1.f, Smooth(.0020f, .0095f, distance), partMask);
        float temple = Smooth(.043f, .066f, std::abs(p.x)) * Smooth(1.730f, 1.684f, p.y);
        float bankRise = side > 0 ? partMask * Smooth(.003f, .015f, distance) *
            Smooth(.060f, .026f, distance) * Smooth(-.027f, .053f, p.z) : 0.f;

        // Short left bank and longer right bank: the roots leave the same
        // curved seam in opposite directions. Both banks turn into the nape.
        Vec flow = Lerp(Vec(.10f * Sign(p.x), -.83f, -.85f),
                        side < 0 ? Vec(-.82f, -.36f, -.76f) : Vec(1.30f, .05f, -.46f), comb);
        flow = Lerp(flow, Vec(0, .14f, -.92f), .74f * temple);
        if (hat) flow = Vec(.13f * Sign(p.x), -1, -.33f);
        flow = ProjectOnPlane(flow, n).unit();
        if (flow == Vec{}) flow = ProjectOnPlane(right, n).unit();
        float wave = std::sin(137 * p.z + 85 * p.x);
        flow = (flow + Cross(n, flow) * (.065f * wave + .13f * (r - .5f))).unit();
        Vec across = Cross(n, flow).unit();

        float length = (.012f + comb * (side < 0 ? .005f : .025f)) * (.83f + .34f * r);
        length *= (.50f + .50f * fade) * (1 - .48f * temple);
        float lift = (.0030f + .00105f * comb + .0034f * bankRise) * (.60f + .40f * valley) * (.86f + .28f * w);
        lift *= (.45f + .55f * fade) * (1 - .35f * temple);
        float width = (scene ? .00265f : .00192f) * (.78f + .22f * valley) * (.86f + .28f * a);
        float shell = hat ? 0.f : temple * (.00012f + (.0012f + .0008f * Smooth(1.677f, 1.764f, p.y)) * Smooth(.002f, .020f, edge));
        if (hat) { length = Min(length, .010f); lift = Min(lift, .0022f); }

        bool onCrown = !hat && n.y > .43f && p.y > 1.722f;
        if (onCrown) {
            // A lock must turn down with the surface before reaching the ear.
            // Shorten the complete curve if its landing leaves the upper skull.
            for (int trial = 0; trial < 3; trial++) {
                Vec end = p + flow * length;
                if (SurfaceHeight(end.x, end.z) >= 1.711f) break;
                length *= .68f;
            }
            across = Vec(flow.z, 0, -flow.x).unit();
        }
        float row = a < .74f ? 0 : a < .985f ? .25f : .75f;
        float tile = row + .004f + .238f * Grain(seed + 41);
        if (row > 0) width *= .83f;
        // The shallow seam stays hair-coloured, even when the banks separate.
        auto tint = Lerp(Shade(Fibre, (.88f + .22f * w) * (.86f + .14f * valley)),
                         SkinTint, .48f * (1 - fade) + .06f * temple);
        float silver = Smooth(.40f, .84f, face.age) * (.056f + .31f * temple);
        if (Grain(seed + 38) < silver)
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * r);
        tint.a = .16f + .84f * fade;

        for (int k = 0; k <= steps; k++) {
            float t = float(k) / steps;
            float h = shell * Smooth(0, .23f, t) + lift * t * (1.82f - .94f * t);
            Vec centre = p + flow * (length * t) + across * (length * .035f * wave * t * t);
            Vec half = across * (width * (1 - .64f * t * t));
            if (k && onCrown) {
                if (partMask > .45f) {
                    float seam = PartX(centre.z);
                    centre.x = seam + side * Max(.00125f + std::abs(half.x), side * (centre.x - seam));
                }
                float y = SurfaceHeight(centre.x, centre.z);
                float yl = SurfaceHeight(centre.x - half.x, centre.z - half.z);
                float yr = SurfaceHeight(centre.x + half.x, centre.z + half.z);
                if (y > 0) centre.y = Max(y, Max(yl, yr)) + h / Max(.56f, n.y);
                else centre += n * (h - 2.6f * length * length * t * t);
            } else {
                centre += n * (h - 2.6f * length * length * t * t);
            }
            if (hat) centre.y = Min(centre.y, 1.712f - std::abs(half.y));
            Ribbon(centre, half, t, Shade(tint, .88f + .22f * t + .08f * 4 * t * (1 - t)), 8, tile, binding, n);
        }
    }

    // A narrow bed of cropped roots sits in the part itself. Its overlapping
    // cards follow the fitted crown, filling the shallow valley without a bare
    // slit. The combed banks diverge around this bed with different elevations.
    for (int i = 0; i < partCards; i++) {
        int seed = salt + 7919 * (i + 1);
        float r = Grain(seed + 2), w = Grain(seed + 3);
        float z0 = Lerp(partFront, partBack, (i + .25f) / partCards);
        float z1 = Max(partBack - .004f, z0 - (.008f + .003f * r));
        float offset = .00034f * (w - .5f), width = .00130f + .00020f * r;
        float x0 = PartX(z0) + offset, y0 = SurfaceHeight(x0, z0);
        if (y0 <= 0) continue;
        float yl = SurfaceHeight(x0 - .001f, z0), yr = SurfaceHeight(x0 + .001f, z0);
        float yb = SurfaceHeight(x0, z0 - .001f), yf = SurfaceHeight(x0, z0 + .001f);
        Vec n = yl > 0 && yr > 0 && yb > 0 && yf > 0 ? Vec(yl - yr, .002f, yb - yf).unit() : up;
        float endBlend = Smooth(partBack - .003f, partBack + .018f, z0);
        auto tint = Lerp(Shade(Fibre, .84f + .16f * w), SkinTint, (.26f + .12f * r) * endBlend);
        float silver = .056f * Smooth(.40f, .84f, face.age);
        if (Grain(seed + 38) < silver)
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * r);
        tint.a = .60f + .40f * Smooth(.0005f, .008f, Hairline(Vec(x0, y0, z0)));
        float tile = .004f + .238f * Grain(seed + 41);
        Vec centres[steps + 1], halves[steps + 1];
        bool valid = true;
        for (int k = 0; k <= steps; k++) {
            float t = float(k) / steps;
            float z = Lerp(z0, z1, t), x = PartX(z) + offset;
            Vec half(-width * (1 - .25f * t * t), 0, 0);
            float y = SurfaceHeight(x, z), left = SurfaceHeight(x + half.x, z), rightY = SurfaceHeight(x - half.x, z);
            if (y <= 0 || left <= 0 || rightY <= 0) { valid = false; break; }
            float rise = .00275f * Smooth(0, .24f, t) / Max(.52f, n.y);
            centres[k] = Vec(x, k == 0 ? y0 : Max(y, Max(left, rightY)) + rise, z);
            halves[k] = half;
        }
        if (!valid) continue;
        for (int k = 0; k <= steps; k++) {
            float t = float(k) / steps;
            Ribbon(centres[k], halves[k], t, Shade(tint, .90f + .15f * t), 8, tile, binding, n);
        }
    }
}
