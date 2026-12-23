// Original procedural groom: dense short curls and a cascade of open,
// descending ringlets generated from fitted HM08 triangles and HairLocks.
void StyleCurlyShag() {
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
    Vec crown;
    float occiput = 0;
    for (int i : Data.ids) {
        Vec p = nodes[i];
        if (p.y > crown.y) crown = p;
        if (p.y > 1.63f && p.y < 1.76f) occiput = Min(occiput, p.z);
    }
    const Vec head(0, crown.y - .091f, crown.z - .010f);

    // Radial surface bounds sampled on demand from the deformed triangles.
    // The meridian bins keep the clearance queries small even in Portrait.
    struct Facet { Vec ab, bc, ca, normal; float plane; };
    constexpr int azCount = 48, elCount = 32;
    Vec longitude[azCount], meridianNormal[azCount];
    std::array<vector<int>, azCount> bins;
    for (int i = 0; i < azCount; ++i) {
        float theta = Tau * (float(i) / azCount - .5f);
        longitude[i] = Vec(std::sin(theta), 0, std::cos(theta));
        meridianNormal[i] = Vec(std::cos(theta), 0, -std::sin(theta));
    }
    vector<Facet> facets;
    for (auto [a, b, c] : panels) {
        Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
        if (mid.y < 1.575f) continue;
        Vec u = nodes[a] - head, v = nodes[b] - head, w = nodes[c] - head;
        Vec normal = Cross(v - u, w - u);
        float sign = Sign(Dot(normal, u));
        int index = int(facets.size());
        facets.push_back({Cross(u, v) * sign, Cross(v, w) * sign, Cross(w, u) * sign,
                          normal * sign, std::abs(Dot(normal, u))});
        for (int i = 0; i < azCount; ++i) {
            Vec plane = meridianNormal[i];
            float x = Dot(u, plane), y = Dot(v, plane), z = Dot(w, plane);
            if (Min(x, Min(y, z)) > 1.e-6f || Max(x, Max(y, z)) < -1.e-6f) continue;
            Vec along = longitude[i];
            if (Max(Dot(u, along), Max(Dot(v, along), Dot(w, along))) >= -1.e-6f)
                bins[i].push_back(index);
        }
    }
    float distances[elCount + 1][azCount]{};
    auto ray = [&](int el, int az) {
        float &distance = distances[el][az];
        if (distance != 0) return distance;
        float phi = PI * (float(el) / elCount - .5f);
        Vec d = longitude[az] * std::cos(phi) + up * std::sin(phi);
        float best = 0;
        for (int index : bins[az]) {
            const auto &f = facets[index];
            if (Dot(f.ab, d) < 0 || Dot(f.bc, d) < 0 || Dot(f.ca, d) < 0) continue;
            float denominator = Dot(f.normal, d);
            if (denominator > 1.e-10f) best = Max(best, f.plane / denominator);
        }
        return distance = Max(best, 1.e-6f);
    };
    auto surfaceRadius = [&](Vec d) {
        float a = (std::atan2(d.x, d.z) / Tau + .5f) * azCount;
        float e = Clamp01(std::atan2(d.y, std::sqrt(d.x * d.x + d.z * d.z)) / PI + .5f) * elCount;
        int i = int(a), j = std::min(int(e), elCount - 1);
        float u = a - i, v = e - j;
        return Lerp(Lerp(ray(j, i % azCount), ray(j, (i + 1) % azCount), u),
                    Lerp(ray(j + 1, i % azCount), ray(j + 1, (i + 1) % azCount), u), v);
    };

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
            float edge = line + .0032f * (Grain(seed + 2) - .52f) +
                         .0009f * std::sin(281 * p.x + 159 * p.z);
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
    constexpr int baseSteps = 4, sides = 2;
    const int steps = scene ? 8 : 10;
    const float outerEdge = hat ? .004f : .007f;
    int eligible = 0;
    for (const auto &s : samples)
        if (s.edge >= outerEdge) ++eligible;
    // Broad, overlapping curls fill the inner layer. Two crossed cards
    // describe each outer ringlet, leaving room for more independent locks.
    int tBudget = (scene ? 18000 : 35000) - shellT;
    int vBudget = (scene ? 22500 : 44000) - shellV;
    int cBudget = scene ? 2250 : 4000;
    int base = std::max(0, std::min({total, scene ? 980 : 1660, cBudget,
                                   tBudget / (2 * baseSteps), vBudget / (2 * (baseSteps + 1))}));
    int outer = std::max(0, std::min({eligible, (cBudget - base) / sides,
                                    (tBudget - 2 * baseSteps * base) / (2 * steps * sides),
                                    (vBudget - 2 * (baseSteps + 1) * base) / (2 * (steps + 1) * sides)}));
    auto tintAt = [&](const Sample &s, int seed, float shade) {
        auto tint = Shade(Fibre, shade);
        float temple = Smooth(.032f, .062f, std::abs(s.p.x)) * Smooth(1.747f, 1.696f, s.p.y);
        if (Grain(seed + 38) < grey * (.056f + .31f * temple))
            tint = Lerp(tint, Dye(0xb8a190, tint.a), .21f + .18f * Grain(seed + 2));
        tint = Lerp(tint, SkinTint, .25f * Smooth(.007f, -.002f, s.edge));
        tint.a = .35f + .65f * Smooth(-.001f, .009f, s.edge);
        return tint;
    };
    auto inwardAt = [&](const Sample &s) {
        float nape = Smooth(-.018f, -.063f, s.p.z);
        // Enter the covered scalp from the line at the forehead,
        // temples and nape before curling away from the skin.
        Vec inward = ProjectOnPlane(Vec(-.24f * Sign(s.p.x), 1, -.55f + .95f * nape), s.n).unit();
        if (inward == Vec{}) inward = ProjectOnPlane(right, s.n).unit();
        return inward;
    };
    auto flowAt = [&](const Sample &s, float r) {
        Vec inward = inwardAt(s);
        Vec across = Cross(s.n, inward).unit();
        float turn = Tau * r;
        Vec flow = inward * std::cos(turn) + across * std::sin(turn);
        if (hat) flow = ProjectOnPlane(Vec(.12f * Sign(s.p.x), -1, -.48f), s.n).unit();
        return flow == Vec{} ? inward : flow;
    };
    auto earNear = [&](const Sample &s) {
        const auto &e = ears[s.p.x >= 0 ? 1 : 0];
        Vec p = s.p;
        return Smooth(.043f, .063f, std::abs(p.x)) *
               Smooth(e.top + .026f, e.top + .004f, p.y) *
               Smooth(e.bottom - .012f, e.bottom, p.y) *
               Smooth(e.rear - .024f, e.rear - .004f, p.z) *
               Smooth(e.front + .023f, e.front + .004f, p.z);
    };
    auto clear = [&](Vec q, const Sample &s, float width, float t, bool descending) {
        const auto &ear = ears[s.p.x >= 0 ? 1 : 0];
        if (t > 0) {
            float engage = Smooth(0, .20f, t);
            float gate = Smooth(.043f, .060f, std::abs(q.x)) *
                         Smooth(ear.top + .012f, ear.top + .002f, q.y) *
                         Smooth(ear.bottom - .012f, ear.bottom - .002f, q.y) *
                         Smooth(ear.rear - .014f, ear.rear - .002f, q.z) *
                         Smooth(ear.front + .014f, ear.front + .002f, q.z) * engage;
            if (descending || s.p.z < ear.rear - .001f)
                q.z -= Max(0, q.z - ear.rear + .004f + width) * gate;
            else if (s.p.y >= ear.top - .004f)
                q.y += Max(0, ear.top + .003f + width - q.y) * gate;
            else
                q.z += Max(0, ear.front + .003f + width - q.z) * gate;

            // Clear the fitted skull (and the complete width of the card);
            // the first small interval remains attached at its follicle.
            Vec d = (q - head).unit();
            if (q.y > 1.578f)
                q += d * Max(0, surfaceRadius(d) + (.0012f + width) * engage - (q - head).length());
        }
        if (hat) q.y = Min(q.y, 1.710f - width);
        return q;
    };
    auto baseCurl = [&](const Sample &s) {
        Vec p = s.p, n = s.n;
        float r = Grain(s.seed + 2), w = Grain(s.seed + 3), a = Grain(s.seed + 4);
        float fade = Smooth(.001f, .012f, s.edge);
        float ear = earNear(s);
        Vec inward = inwardAt(s), flow = flowAt(s, r), across = Cross(n, flow).unit();
        float radius = (.0046f + .0052f * w) * (.62f + .38f * fade) * (1 - .40f * ear);
        float breadth = (scene ? .0047f : .0039f) * (.28f + .72f * fade) *
                        (.78f + .46f * a) * (1 - .31f * ear);
        if (hat) radius *= .44f;
        float arc = 2.55f + 1.58f * a;
        float group = std::sin(181 * p.x + 140 * p.z + 110 * p.y);
        auto tint = tintAt(s, s.seed, .94f + .25f * w + .10f * group);
        float tile = (r < .69f ? 0 : .25f) + .24f * Grain(s.seed + 41);
        for (int j = 0; j <= baseSteps; ++j) {
            float t = float(j) / baseSteps, theta = t * arc;
            Vec local = n * std::cos(theta) - flow * std::sin(theta);
            Vec curl = p + radius * (flow * (std::sin(theta) + .24f * t) +
                                      n * (1 - std::cos(theta) + .18f * t) +
                                      across * ((1.38f * a - .69f) * t));
            Vec sweep = p + inward * ((.006f + .006f * w) * t) +
                        n * (.0038f * t + .0018f * std::sin(PI * t));
            Vec q = Lerp(sweep, curl, hat ? 1.f : fade) + n * .00055f;
            Vec edge = Lerp(Cross(n, inward), (across + local * .31f).unit(), hat ? 1.f : fade).unit();
            if (edge == Vec{}) edge = across;
            Vec width = edge * (breadth * (.72f + .28f * std::sin(PI * t) - .59f * t * t));
            q = clear(q, s, width.length(), t, false);
            Ribbon(q, width, t, Shade(tint, .91f + .20f * std::sin(PI * t)), 8, tile, binding, n);
        }
    };
    auto ringlet = [&](const Sample &s) {
        int seed = s.seed + 193;
        Vec p = s.p, n = s.n;
        const auto &ear = ears[p.x >= 0 ? 1 : 0];
        float r = Grain(seed + 2), w = Grain(seed + 3), a = Grain(seed + 4);
        float fade = Smooth(.004f, .017f, s.edge);
        float behind = Smooth(ear.rear + .006f, ear.rear - .017f, p.z);
        float tier = Smooth(crown.y - .014f, crown.y - .061f, p.y);
        float hang = behind * (.34f + .66f * tier) * (1 - .94f * earNear(s));
        bool descending = !hat && Grain(seed + 21) < hang;
        Vec flow = flowAt(s, r);
        Vec drift = Cross(n, flow).unit();
        Vec outward = Vec(p.x, 0, p.z - head.z).unit();
        if (outward == Vec{}) outward = Vec(Sign(p.x), 0, -.2f).unit();
        Vec cross = Cross(up, outward);
        float shortRadius = (.0064f + .0073f * w) * (.53f + .47f * fade) *
                            (1 - .38f * earNear(s));
        float longRadius = .0055f + .0053f * r;
        float endY = Max(1.581f + .014f * w, p.y - (.043f + .049f * a));
        float drop = Max(.012f, p.y - endY);
        float rootRadius = Vec(p.x, 0, p.z - head.z).length();
        float thickness = (.0026f + .0017f * a) * (.68f + .32f * fade);
        if (hat) {
            shortRadius *= .43f;
            thickness *= .72f;
        }
        float arc = 3.62f + 2.50f * Grain(seed + 6);
        float phase = Tau * Grain(seed + 7);
        float turns = .80f + .43f * w;
        Vec centre[11], radial[11], across[11];
        float radius[11];
        for (int j = 0; j <= steps; ++j) {
            float t = float(j) / steps;
            float theta = arc * t;
            float curlScale = 1 - .22f * Smooth(.69f, 1, t);
            Vec shortQ = p + shortRadius * (flow * (std::sin(theta) * curlScale + .34f * t) +
                                             n * ((1 - std::cos(theta)) * (.68f + .34f * r) + .32f * t) +
                                             drift * ((1.76f * a - .88f) * t + .32f * std::sin(PI * t)));
            // Roots near the front start into the covered region before
            // the open curl turns, so there are no isolated forehead rings.
            shortQ += inwardAt(s) * (.008f * (1 - fade) * Smooth(0, .36f, t));
            float angle = phase + Tau * turns * t;
            float spread = .009f * Smooth(0, .30f, t) + .005f * std::sin(PI * t);
            float retreat = Max(0, rootRadius - (.052f + .009f * a)) * Smooth(.27f, 1, t);
            float rr = longRadius * (1 - .27f * Smooth(.70f, 1, t));
            Vec longQ = p + outward * (spread - retreat + rr * .76f * (std::cos(angle) - std::cos(phase))) +
                        cross * (rr * (std::sin(angle) - std::sin(phase))) -
                        up * (drop * (.55f * t + .45f * t * t));
            // Lower layers contract toward the neck as they descend.
            // Their outer limits follow the fitted occiput.
            if (descending) {
                float limit = occiput - .028f + .014f * Smooth(1.637f, 1.590f, longQ.y);
                longQ.z = Max(longQ.z, limit);
            }
            Vec q = (descending ? longQ : shortQ) + n * .00065f;
            radius[j] = thickness * (.69f + .31f * Smooth(0, .20f, t)) *
                        (1 - .83f * Smooth(.57f, 1, t));
            centre[j] = clear(q, s, radius[j], t, descending);
        }
        for (int j = 0; j <= steps; ++j) {
            Vec tangent = (centre[std::min(j + 1, steps)] - centre[std::max(j - 1, 0)]).unit();
            if (tangent == Vec{}) tangent = flow;
            Vec normal = ProjectOnPlane((centre[j] - head).unit(), tangent).unit();
            if (normal == Vec{}) normal = ProjectOnPlane(n, tangent).unit();
            if (normal == Vec{}) normal = ProjectOnPlane(right, tangent).unit();
            if (normal == Vec{}) normal = ProjectOnPlane(up, tangent).unit();
            radial[j] = normal;
            across[j] = Cross(tangent, normal).unit();
        }
        auto tint = tintAt(s, seed, .95f + .36f * w);
        for (int side = 0; side < sides; ++side) {
            float tile = (side == 0 ? .25f : .5f) + .24f * Grain(seed + side + 41);
            for (int j = 0; j <= steps; ++j) {
                float t = float(j) / steps, spin = .42f * std::sin(Tau * t + phase) + side * PI * .5f;
                Vec width = (across[j] * std::cos(spin) + radial[j] * std::sin(spin)) *
                            (radius[j] * (side == 0 ? 1.f : .83f));
                Vec normal = (radial[j] + across[j] * (.24f * std::sin(spin))).unit();
                auto pigment = Shade(tint, .89f + .26f * std::sin(PI * t) + .10f * t);
                Ribbon(centre[j], width, t, pigment, 8, tile, binding, normal, true);
            }
        }
    };
    int index = 0;
    for (int i = 0; i < total; ++i) {
        if ((i + 1) * base / total != i * base / total) baseCurl(samples[i]);
        const auto &s = samples[(i + total / 2) % total];
        if (s.edge >= outerEdge) {
            if ((index + 1) * outer / eligible != index * outer / eligible) ringlet(s);
            ++index;
        }
    }
}
