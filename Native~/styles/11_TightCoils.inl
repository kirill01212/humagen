// Original procedural groom: compact fine helices over a rounded foundation,
// sampled from the fitted HM08 scalp and the existing HairLocks atlas.
void StyleTightCoils() {
    const auto &nodes = human.p;
    const auto binding = Pair(J::Head, J::Head, 0);
    const int salt = face.hairRGB ^ (face.seed * 493);
    const float grey = Smooth(.40f, .84f, face.age);
    int shellV = int(shellTangents.size()), shellT = 0;
    if (shellV) {
        const int first = shellTangents.front().first;
        for (int i = int(triangles.size()) - 3; i >= 0 && triangles[i] >= first; i -= 3)
            ++shellT;
    }
    Vec crown;
    for (int i : Data.ids)
        if (nodes[i].y > crown.y) crown = nodes[i];
    const Vec head(0, crown.y - .091f, crown.z - .010f);
    struct Ear { float outer, bottom, top, rear, front; };
    Ear ears[2];
    for (int side = 0; side < 2; ++side) {
        auto &e = ears[side];
        e = {0, 2, 0, 1, -1};
        auto include = [&](Vec p) {
            e.outer = Max(e.outer, std::abs(p.x));
            e.bottom = Min(e.bottom, p.y);
            e.top = Max(e.top, p.y);
            e.rear = Min(e.rear, p.z);
            e.front = Max(e.front, p.z);
        };
        for (int i = 5410; i <= 5500; ++i) include(nodes[i + 6599 * side]);
        for (int i : {5761, 5768, 5752}) include(nodes[i + 6597 * side]);
    }

    struct Sample { Vec p, n; int seed; float edge; };
    vector<Sample> samples;
    for (auto [f, count, scalp] : roots) {
        if (!scalp) continue;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count; ++j) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) { u = 1 - u; v = 1 - v; }
            float w = 1 - u - v;
            Vec p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            Vec n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            float line = Hairline(p);
            float edge = line + .0030f * (Grain(seed + 2) - .52f) +
                         .0008f * std::sin(281 * p.x + 159 * p.z);
            if (line < -.001f || edge < -.0007f || (hat && p.y > 1.705f)) continue;
            edge = Min(edge, line + .001f);
            if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) continue;
            const auto &ear = ears[p.x >= 0 ? 1 : 0];
            if (std::abs(p.x) > Max(.055f, ear.outer - .013f) && p.y < ear.top + .002f &&
                p.y > ear.bottom && p.z > ear.rear && p.z < ear.front) continue;
            samples.push_back({p, n, seed, edge});
        }
    }
    int total = int(samples.size());
    if (!total) return;
    constexpr int baseSteps = 3;
    const int steps = scene ? 7 : 9;
    const float coilEdge = hat ? .003f : .006f;
    int eligible = 0;
    for (const auto &s : samples)
        if (s.edge >= coilEdge) ++eligible;
    const int cards = scene ? 2250 : 4000;
    int tBudget = (scene ? 18000 : 35000) - shellT;
    int vBudget = (scene ? 22500 : 44000) - shellV;
    int base = std::max(0, std::min({total, scene ? 820 : 1370, cards,
                                   tBudget / (2 * baseSteps), vBudget / (2 * (baseSteps + 1))}));
    int coils = std::max(0, std::min({eligible, cards - base, (tBudget - 2 * baseSteps * base) / (2 * steps),
                                     (vBudget - 2 * (baseSteps + 1) * base) / (2 * (steps + 1))}));
    auto tintAt = [&](const Sample &s, int seed, float shade) {
        auto tint = Shade(Fibre, shade);
        float temple = Smooth(.032f, .062f, std::abs(s.p.x)) * Smooth(1.747f, 1.696f, s.p.y);
        if (Grain(seed + 38) < grey * (.056f + .31f * temple))
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * Grain(seed + 2));
        tint = Lerp(tint, SkinTint, .25f * Smooth(.008f, -.002f, s.edge));
        tint.a = .35f + .65f * Smooth(-.001f, .008f, s.edge);
        return tint;
    };
    struct Guide { Vec axis, flow, across, inward; float height, radius, fade, group; };
    auto guide = [&](const Sample &s, int seed) {
        Vec p = s.p;
        const auto &ear = ears[p.x >= 0 ? 1 : 0];
        float r = Grain(seed + 2), w = Grain(seed + 3);
        float fade = Smooth(.001f, .012f, s.edge);
        float high = Smooth(1.677f, 1.765f, p.y);
        float group = std::sin(147 * p.x + 109 * p.z + 121 * p.y);
        Vec radial = (p - head).unit();
        Vec axis = (radial * .38f + s.n * .62f).unit();
        float earNear = Smooth(.044f, .065f, std::abs(p.x)) * Smooth(ear.top + .025f, ear.top + .003f, p.y) *
                        Smooth(ear.bottom - .010f, ear.bottom, p.y) *
                        Smooth(ear.rear - .020f, ear.rear - .003f, p.z) *
                        Smooth(ear.front + .023f, ear.front + .003f, p.z);
        axis = (axis + up * (.22f * earNear) + back * (.18f * earNear)).unit();
        if (hat) axis = (s.n * .73f - up * .48f + back * .19f).unit();
        Vec inward = ProjectOnPlane(Vec(-.18f * Sign(p.x), 1, -.45f), s.n).unit();
        if (inward == Vec{}) inward = ProjectOnPlane(right, s.n).unit();
        Vec flow = ProjectOnPlane(inward, axis).unit();
        if (flow == Vec{}) flow = ProjectOnPlane(right, axis).unit();
        Vec across = Cross(axis, flow).unit();
        float height = (.0136f + .0058f * high + .0019f * group + .0046f * (r - .5f)) *
                       (.36f + .64f * fade) * (1 - .38f * earNear);
        float radius = (scene ? .0041f + .0022f * w : .0034f + .0019f * w) *
                       (.55f + .45f * fade) * (1 - .31f * earNear);
        if (hat) {
            height = (.0042f + .0023f * w) * (.57f + .43f * fade);
            radius *= .65f;
        }
        return Guide{axis, flow, across, inward, height, radius, fade, group};
    };
    auto clear = [&](Vec q, const Sample &s, float width, float t) {
        const auto &e = ears[s.p.x >= 0 ? 1 : 0];
        float engage = Smooth(0, .22f, t);
        float gate = Smooth(.043f, .062f, std::abs(q.x)) *
                     Smooth(e.top + .012f, e.top + .001f, q.y) * Smooth(e.bottom - .010f, e.bottom - .002f, q.y) *
                     Smooth(e.rear - .011f, e.rear - .002f, q.z) * Smooth(e.front + .011f, e.front + .002f, q.z) *
                     engage;
        if (s.p.y >= e.top - .004f) q.y += Max(0, e.top + .003f + width - q.y) * gate;
        else if (s.p.z < (e.rear + e.front) * .5f) q.z -= Max(0, q.z - e.rear + .003f + width) * gate;
        else q.z += Max(0, e.front + .003f + width - q.z) * gate;
        // Every short curve stays in the local outward half-space.
        // Keep the attachment while lifting both sides of the ribbon.
        q += s.n * Max(0, (.0006f + width) * engage - Dot(q - s.p, s.n));
        if (hat) q.y = Min(q.y, 1.710f - width);
        return q;
    };

    // Dense folded clumps overlap under the outer spirals. At the
    // hairline they turn into small sweeps entering the covered region.
    auto foundation = [&](const Sample &s) {
        auto g = guide(s, s.seed);
        float r = Grain(s.seed + 4), w = Grain(s.seed + 5);
        float angle = Tau * r;
        Vec flow = g.flow * std::cos(angle) + g.across * std::sin(angle);
        Vec across = Cross(g.axis, flow).unit();
        float breadth = (scene ? .0053f : .0042f) * (.26f + .74f * g.fade) *
                        (.81f + .34f * w);
        auto tint = tintAt(s, s.seed, .93f + .22f * w + .080f * g.group);
        float tile = .24f * Grain(s.seed + 41);
        for (int j = 0; j <= baseSteps; ++j) {
            float t = float(j) / baseSteps, theta = (2.8f + 1.02f * w) * t;
            Vec folded = s.p + g.axis * (g.height * (.42f * (1 - std::cos(theta)) + .06f * t)) +
                         flow * (1.18f * g.radius * std::sin(theta)) +
                         across * ((1.35f * r - .68f) * g.radius * t);
            Vec sweep = s.p + g.inward * ((.005f + .004f * w) * t) +
                        s.n * (.0028f * t + .0011f * std::sin(PI * t));
            float blend = hat ? 1.f : g.fade;
            Vec q = Lerp(sweep, folded, blend) + s.n * .00045f;
            Vec edge = Lerp(Cross(s.n, g.inward), (across + g.axis * (.18f * std::sin(theta))).unit(), blend).unit();
            if (edge == Vec{}) edge = across;
            Vec width = edge * (breadth * (.76f + .24f * std::sin(PI * t) - .51f * t * t));
            q = clear(q, s, width.length(), t);
            Ribbon(q, width, t, Shade(tint, .93f + .18f * std::sin(PI * t)), 8, tile, binding, s.n);
        }
    };
    auto coil = [&](const Sample &s) {
        int seed = s.seed + 173;
        auto g = guide(s, seed);
        float r = Grain(seed + 4), w = Grain(seed + 5);
        float start = Tau * r + .19f * g.group;
        // Tilt the small spiral planes independently and keep the pitch
        // shallow across the external layer. Ends turn back into that layer.
        Vec tilt = g.flow * std::cos(start) + g.across * std::sin(start);
        Vec axis = (g.axis + tilt * (.18f + .51f * Grain(seed + 6))).unit();
        Vec flow = ProjectOnPlane(g.flow, axis).unit(), cross = Cross(axis, flow).unit();
        Vec centre[10], radial[10];
        float breadth = (scene ? .0029f : .00235f) * (.69f + .31f * g.fade) *
                        (.84f + .31f * r);
        for (int j = 0; j <= steps; ++j) {
            float t = float(j) / steps;
            float phase = start + Tau * (1.04f + .24f * w) * t;
            radial[j] = flow * std::cos(phase) + cross * std::sin(phase);
            float radius = g.radius * Smooth(0, .21f, t) * (1 - .30f * Smooth(.79f, 1, t));
            float lift = g.height * (.17f * t + .83f * Smooth(0, .36f, t)) *
                         (1 - .48f * Smooth(.69f, 1, t));
            Vec q = s.p + g.axis * (lift + .0006f) + radial[j] * radius +
                    tilt * (g.radius * (.32f + .32f * g.group) * t);
            q += g.inward * (.0045f * (1 - g.fade) * Smooth(0, .35f, t));
            centre[j] = clear(q, s, breadth, t);
        }
        auto tint = tintAt(s, seed, .98f + .31f * w + .085f * g.group);
        float tile = (r < .62f ? .25f : .5f) + .24f * Grain(seed + 41);
        for (int j = 0; j <= steps; ++j) {
            float t = float(j) / steps;
            Vec tangent = (centre[std::min(j + 1, steps)] - centre[std::max(j - 1, 0)]).unit();
            if (tangent == Vec{}) tangent = g.flow;
            Vec edge = ProjectOnPlane(radial[j], tangent).unit();
            if (edge == Vec{}) edge = Cross(g.axis, tangent).unit();
            if (edge == Vec{}) edge = g.across;
            edge = (edge + g.axis * (.15f * std::sin(PI * t))).unit() *
                   (breadth * (.72f + .28f * Smooth(0, .28f, t)) *
                    (1 - .53f * Smooth(.66f, 1, t)));
            Vec lightNormal = (g.axis + radial[j] * .27f).unit();
            Ribbon(centre[j], edge, t, Shade(tint, .91f + .24f * std::sin(PI * t)),
                   8, tile, binding, lightNormal, true);
        }
    };
    // Apportion the complete cards through the respective root sets.
    // The long outer loops start only inside the continuous foundation.
    int index = 0;
    for (int i = 0; i < total; ++i) {
        if ((i + 1) * base / total != i * base / total) foundation(samples[i]);
        const auto &s = samples[(i + total / 2) % total];
        if (s.edge >= coilEdge) {
            if ((index + 1) * coils / eligible != index * coils / eligible) coil(s);
            ++index;
        }
    }
}
