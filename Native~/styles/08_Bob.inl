// Original procedural Humagen grooming: parted, layered jaw-length bob.
void StyleBob() {
    const auto &nodes = human.p;
    const int salt = face.hairRGB ^ (face.seed * 493);
    const auto binding = Pair(J::Head, J::Head, 0);
    struct Root {
        Vec p, n;
        int seed;
        float edge;
    };
    vector<Root> samples;
    auto gather = [&](Panel f, int count, int offset) {
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71 + offset;
        for (int j = 0; j < count; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) {
                u = 1 - u;
                v = 1 - v;
            }
            float w = 1 - u - v;
            Vec p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            Vec n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            float edge = Hairline(p) + .004f * (Grain(seed + 2) - .5f);
            if (edge < -.003f || (hat && p.y > 1.713f + .15f * p.z)) continue;
            if (p.y < 1.685f && std::abs(p.x) > .067f && p.z > -.038f && p.z < .028f) continue;
            samples.push_back({p, n, seed, edge});
        }
    };
    for (auto [f, count, scalp] : roots)
        if (scalp) gather(f, count, 0);
    // The cap lowers the native follicle density dramatically. Add a
    // second, staggered set of surface roots inside and below its band,
    // so individual strips never have to stand in for a whole temple.
    if (hat) {
        for (auto f : panels) {
            Vec a = nodes[f.a], b = nodes[f.b], c = nodes[f.c];
            Vec mid = (a + b + c) / 3.f;
            if (Hairline(mid) < -.006f || mid.y > 1.719f + .15f * mid.z) continue;
            float area = .5f * Cross(b - a, c - a).length();
            int count = int(area * (scene ? 16000.f : 28000.f) + Grain(f.a * 43 + f.b + 701));
            gather(f, count, 1000003);
        }
    }
    if (samples.empty()) return;

    // Directional scalp envelope in HM08 space. Sample the fitted triangle
    // surface, including the flattened/rounded changes of the skull.
    float top = 1.76f, rx = .060f, front = .078f, rear = -.078f;
    for (int k : Data.ids) {
        Vec p = nodes[k];
        if (p.y > 1.694f) {
            top = Max(top, p.y);
            rx = Max(rx, std::abs(p.x));
            front = Max(front, p.z);
            rear = Min(rear, p.z);
        }
    }
    Vec centre(0, 1.677f, (front + rear) * .5f);
    float ry = top - centre.y, rz = (front - rear) * .5f;
    constexpr int latitudes = 19, azimuths = 48;
    constexpr float lastPolar = 1.65f;
    float surface[latitudes][azimuths];
    auto ray = [&](float polar, float phi) {
        return Vec(rx * std::sin(polar) * std::sin(phi), ry * std::cos(polar),
                   rz * std::sin(polar) * std::cos(phi));
    };
    struct Triangle {
        Vec a, ab, ac;
    };
    // Each polar ray stays in its scaled vertical meridian. Keep the
    // source triangle order and allow a 0.05 mm projection tolerance.
    vector<Triangle> skull[azimuths];
    Vec longitude[azimuths], meridian[azimuths];
    for (int j = 0; j < azimuths; ++j) {
        Vec d = ray(PI * .5f, Tau * j / azimuths);
        longitude[j] = Vec(d.x, 0, d.z).unit();
        meridian[j] = Vec(longitude[j].z, 0, -longitude[j].x);
    }
    constexpr float margin = .00005f;
    for (auto [a, b, c] : panels) {
        Vec p = nodes[a], q = nodes[b], r = nodes[c];
        if (Max(p.y, Max(q.y, r.y)) < 1.663f) continue;
        Vec u = p - centre, v = q - centre, w = r - centre;
        Triangle triangle{u, q - p, r - p};
        for (int j = 0; j < azimuths; ++j) {
            Vec n = meridian[j];
            float x = Dot(u, n), y = Dot(v, n), z = Dot(w, n);
            if (Min(x, Min(y, z)) > margin || Max(x, Max(y, z)) < -margin) continue;
            Vec d = longitude[j];
            if (Max(Dot(u, d), Max(Dot(v, d), Dot(w, d))) >= -margin)
                skull[j].push_back(triangle);
        }
    }
    for (int i = 0; i < latitudes; ++i) {
        float theta = lastPolar * i / (latitudes - 1);
        for (int j = 0; j < azimuths; ++j) {
            Vec d = ray(theta, Tau * j / azimuths);
            float radius = 0;
            for (const auto &f : skull[j]) {
                Vec h = Cross(d, f.ac);
                float det = Dot(f.ab, h);
                if (std::abs(det) < 1e-12f) continue;
                Vec origin = f.a * -1;
                float u = Dot(origin, h) / det;
                if (u < 0 || u > 1) continue;
                Vec q = Cross(origin, f.ab);
                float v = Dot(d, q) / det;
                if (v < 0 || u + v > 1) continue;
                radius = Max(radius, Dot(f.ac, q) / det);
            }
            surface[i][j] = radius > 0 ? radius : 1;
        }
    }
    // Smooth the sampled radial field before following it. A single
    // coarse triangle or ear silhouette must not make a sharp crest.
    float fitted[latitudes][azimuths];
    for (int i = 0; i < latitudes; ++i)
        for (int j = 0; j < azimuths; ++j)
            fitted[i][j] = Max(surface[i][j], .60f * surface[i][j] + .10f *
                (surface[std::max(0, i - 1)][j] + surface[std::min(latitudes - 1, i + 1)][j] +
                 surface[i][(j + azimuths - 1) % azimuths] + surface[i][(j + 1) % azimuths]));
    auto scalpPoint = [&](float theta, float phi) {
        float a = Clamp(theta / lastPolar * (latitudes - 1), 0, latitudes - 1);
        float b = phi / Tau * azimuths;
        b -= std::floor(b / azimuths) * azimuths;
        int i = std::min(int(a), latitudes - 2), j = int(b) % azimuths;
        float h0 = Lerp(fitted[i][j], fitted[i][(j + 1) % azimuths], b - std::floor(b));
        float h1 = Lerp(fitted[i + 1][j], fitted[i + 1][(j + 1) % azimuths], b - std::floor(b));
        return centre + ray(theta, phi) * Lerp(h0, h1, a - i);
    };
    // Horizontal sections of the fitted skin include the pinnae, jaw
    // and nape. Dilate the support by a smooth neighbourhood in height
    // and azimuth, so a helix does not pull a single card out from the cut.
    constexpr int heights = 24;
    constexpr float floorY = 1.548f, spacing = .0085f;
    float sections[heights][azimuths]{};
    Vec radialRays[azimuths];
    for (int j = 0; j < azimuths; ++j)
        radialRays[j] = Vec(std::sin(Tau * j / azimuths), 0, std::cos(Tau * j / azimuths));
    for (auto [a, b, c] : panels) {
        Vec p[] = {nodes[a], nodes[b], nodes[c]};
        float lo = Min(p[0].y, Min(p[1].y, p[2].y));
        float hi = Max(p[0].y, Max(p[1].y, p[2].y));
        if (hi < floorY || lo > floorY + spacing * (heights - 1)) continue;
        int first = std::max(0, int(std::ceil((lo - floorY) / spacing)));
        int last = std::min(heights - 1, int((hi - floorY) / spacing));
        for (int i = first; i <= last; ++i) {
            float y = floorY + i * spacing;
            Vec segment[2];
            int count = 0;
            for (int k = 0; k < 3; ++k) {
                Vec u = p[k], v = p[(k + 1) % 3];
                if ((u.y < y) == (v.y < y)) continue;
                if (count < 2) segment[count++] = Lerp(u, v, (y - u.y) / (v.y - u.y));
            }
            if (count != 2) continue;
            Vec start = segment[0] - Vec(0, y, centre.z), delta = segment[1] - segment[0];
            for (int j = 0; j < azimuths; ++j) {
                Vec d = radialRays[j];
                float denom = Cross(d, delta).y;
                if (std::abs(denom) < 1e-9f) continue;
                float t = Cross(start, d).y / denom;
                if (t < 0 || t > 1) continue;
                sections[i][j] = Max(sections[i][j], Cross(start, delta).y / denom);
            }
        }
    }
    float support[heights][azimuths];
    for (int i = 0; i < heights; ++i)
        for (int j = 0; j < azimuths; ++j) {
            float outer = sections[i][j];
            for (int dy = -3; dy <= 3; ++dy)
                for (int da = -3; da <= 3; ++da) {
                    float sample = sections[std::clamp(i + dy, 0, heights - 1)]
                                           [(j + da + azimuths) % azimuths];
                    outer = Max(outer, sample - .0014f * dy * dy - .0011f * da * da);
                }
            support[i][j] = outer;
        }
    auto clearance = [&](float y, float angle, float margin) {
        float a = Clamp((y - floorY) / spacing, 0, heights - 1);
        float b = angle / Tau * azimuths;
        b -= std::floor(b / azimuths) * azimuths;
        int i = std::min(int(a), heights - 2), j = int(b) % azimuths;
        float u = b - std::floor(b);
        auto sample = [&](const float (&field)[heights][azimuths]) {
            return Lerp(Lerp(field[i][j], field[i][(j + 1) % azimuths], u),
                        Lerp(field[i + 1][j], field[i + 1][(j + 1) % azimuths], u), a - i);
        };
        float earZone = Smooth(.66f, .96f, std::abs(std::sin(angle))) *
                        Smooth(1.744f, 1.697f, y) * Smooth(1.599f, 1.630f, y);
        return Lerp(sample(sections), sample(support), .30f + .70f * earZone) + margin +
               .0045f * earZone;
    };
    auto clearRadius = [&](float y, float angle, float radius, float release, float margin) {
        if (release <= 0) return radius;
        float deficit = clearance(y, angle, margin) - radius;
        float blend = .004f;
        float t = Clamp01((deficit + blend) / (2 * blend));
        float push = Max(0, deficit - blend) + blend * t * t;
        return radius + push * release;
    };
    auto clearEar = [&](Vec q, float release, float margin) {
        if (release <= 0) return q;
        Vec horizontal(q.x, 0, q.z - centre.z);
        float radius = horizontal.length();
        if (radius < .001f) return q;
        float clear = clearRadius(q.y, std::atan2(horizontal.x, horizontal.z), radius, release, margin);
        q += horizontal * ((clear - radius) / radius);
        return q;
    };

    // Short overlapping comb layers cover the part and the hairline.
    // Longer ribbons form the rounded cut, interleaved over the same
    // whole-head distribution instead of making an opaque outer sheet.
    const int available = int(samples.size());
    const int longSteps = scene ? 7 : 8, shortSteps = 4;
    int longCards = std::min(scene ? 700 : 1250, available * 2);
    int shortCards = std::min(scene ? 800 : 1600, available * 2);
    float chin = nodes[5214].y;
    // Ease the lowest tips above a raised life-jacket collar. Preserve
    // differences in length instead of clipping to a single horizontal cut.
    auto collar = [](float y) {
        constexpr float start = 1.564f, span = .013f;
        return y >= start ? y : start - span * (1 - std::exp((y - start) / span));
    };

    // The long guides fan out around the ear. Nest a comb of inner
    // lock cores inside that bend with even angular spacing, independent
    // of how many scalp samples land over the helix on this particular head.
    const int innerCards = scene ? 40 : 52, innerSteps = scene ? 6 : 7;
    for (int side : {-1, 1}) {
        for (int i = 0; i < innerCards; ++i) {
            int seed = salt + side * 3967 + 103 * i;
            float r = Grain(seed), w = Grain(seed + 7);
            float lane = (i + .32f + .36f * r) / innerCards;
            float angle = side * Lerp(1.24f, 2.19f, lane);
            float rootY = (hat ? 1.694f : 1.703f) + .008f * (r - .5f);
            float tipY = collar(chin + .004f + .012f * w + .008f * lane);
            float arch = Max(clearance(1.662f, angle, .002f), clearance(1.635f, angle, .002f));
            auto tint = Shade(Fibre, .79f + .17f * Grain(seed + 3));
            for (int j = 0; j <= innerSteps; ++j) {
                float t = float(j) / innerSteps;
                float y = Lerp(rootY, tipY, t);
                float phi = angle + side * (.025f + .013f * (r - .5f)) * Smooth(0, 1, t);
                // The first descending segment spans the helix on wide ears.
                // Reserve a little extra room for the inner edge at that bend.
                float radius = clearance(y, phi, .002f + .001f * w + .0035f * Smooth(1.620f, 1.654f, y));
                float roll = Smooth(rootY, 1.659f, y);
                radius = Max(radius, Lerp(radius, arch - .005f * Smooth(1.625f, tipY, y), roll));
                Vec axis(std::sin(phi), 0, std::cos(phi));
                Vec q = Vec(0, y, centre.z) + axis * radius;
                float width = (scene ? .0035f : .0027f) * (.15f + .85f * Smooth(0, .18f, t)) *
                              (1 - .92f * Smooth(.70f, 1, t));
                Vec across(axis.z, 0, -axis.x);
                Ribbon(q, across * width, t * (.48f + .52f * t), tint, 8.125f,
                       .005f + .235f * Grain(seed + 4), binding, axis, true);
            }
        }
    }

    for (int index = 0; index < available; ++index) {
        auto [p, n, rootSeed, edge] = samples[index];
        int longs = (index + 1) * longCards / available - index * longCards / available;
        int shorts = (index + 1) * shortCards / available - index * shortCards / available;
        for (int layer = 0; layer < longs + shorts; ++layer) {
            bool longCard = layer < longs;
            int steps = longCard ? longSteps : shortSteps;
            int seed = rootSeed + (longCard ? layer : 487 + layer) * 971;
            float r = Grain(seed + 5), w = Grain(seed + 17), a = Grain(seed + 23);
            float group = std::sin(92 * p.x + 68 * p.z + .6f * std::sin(140 * p.z));
            Vec local = p - centre;
            Vec direction = Vec(local.x / rx, local.y / ry, local.z / rz).unit();
            float phi = std::atan2(direction.x, direction.z);
            float theta = std::atan2(std::sqrt(direction.x * direction.x + direction.z * direction.z), direction.y);
            float side = Sign(p.x);
            float frontLock = Smooth(1.63f, .45f, std::abs(phi));
            float turn = side * Lerp(1.21f, 1.48f, Smooth(.004f, .055f, std::abs(p.x)));
            float phiEnd = Lerp(phi, turn, frontLock) + .055f * (r - .5f) + .018f * group;
            side = Sign(std::sin(phiEnd));
            float thetaEnd = Min(lastPolar, Max(1.48f, theta + .12f * Smooth(1.05f, 1.40f, theta)));
            Vec goal(std::sin(thetaEnd) * std::sin(phiEnd), std::cos(thetaEnd),
                     std::sin(thetaEnd) * std::cos(phiEnd));
            float nearFront = Smooth(1.10f, .70f, std::abs(phi));
            float nearBack = Smooth(1.90f, 2.50f, std::abs(phi));
            float wrap = Lerp(Lerp(1.22f, 1.55f, nearBack), 1.59f, nearFront);
            bool overScalp = theta < wrap && (goal - direction).length() > .09f;
            float crown = Smooth(1.69f, top, p.y);
            float part = Smooth(.001f, .017f, std::abs(p.x));
            float volume = (.006f + .007f * crown + .005f * w) * Lerp(.72f, 1, part);
            volume *= .92f + .12f * group;
            if (hat) volume *= .32f;
            Vec startOnShell = scalpPoint(Min(theta, lastPolar), phi);
            float rootOffset = Dot(p - startOnShell, (p - centre).unit());
            float frontRise = (hat ? .065f : .15f) * frontLock *
                              Smooth(.058f, .090f, p.z) * Smooth(1.774f, 1.725f, p.y);
            auto upper = [&](float s) {
                float polar = Max(.001f, Lerp(theta, thetaEnd, s) - frontRise * std::sin(PI * s));
                float angle = Lerp(phi, phiEnd, s + s * s * (1 - s)) + .012f * group * std::sin(PI * s);
                Vec q = scalpPoint(polar, angle);
                float attach = Smooth(0, .18f, s);
                float baseLift = Min(volume, .005f + .0025f * nearBack);
                float lift = baseLift * attach + (volume - baseLift) * Smooth(0, .48f, s);
                q += (q - centre).unit() * (rootOffset * (1 - attach) + lift);
                float below = Smooth(1.741f, 1.711f, q.y);
                return clearEar(q, Smooth(0, .35f, s) * below, hat ? .0035f : .0085f);
            };
            Vec exit = overScalp ? upper(1) : p + n * .00045f;
            Vec horizontal(exit.x, 0, exit.z - centre.z);
            float exitRadius = horizontal.length();
            float exitAngle = std::atan2(horizontal.x, horizontal.z);
            float backLock = Smooth(1.45f, 2.85f, std::abs(phiEnd));
            // The outer corners reach the jaw; the rear edge is only
            // slightly higher. Interior layers finish at varying levels.
            float endY = chin - .008f + .021f * backLock + .010f * (w - .5f) + .003f * group;
            if (a < .21f) endY += .008f + .010f * r;
            endY = Min(collar(endY), exit.y - .020f);
            float length = exit.y - endY;
            float earFlow = Smooth(.82f, .98f, std::abs(std::sin(exitAngle))) *
                            Smooth(1.605f, 1.665f, exit.y);
            float endAngle = exitAngle + side *
                             ((overScalp ? .09f : .22f) * Smooth(.010f, .055f, exit.z) + .025f * (r - .5f));
            float descent = overScalp ? 1.f : Lerp(.82f, .40f, earFlow);
            auto lowerAngle = [&](float s) {
                float sweep = overScalp ? Smooth(0, 1, s) : s * (2 - s);
                return Lerp(exitAngle, endAngle, sweep);
            };
            // Lift each guide toward the widest section before the ends
            // turn inward. This keeps the free length straight over an ear.
            float peak = exitRadius + .0025f + .002f * w;
            for (int j = 1; j <= 5; ++j) {
                float s = j / 5.f;
                float fall = s * (descent + (1 - descent) * s);
                peak = Max(peak, clearance(exit.y - length * fall,
                           lowerAngle(s), .0085f));
            }
            float endRadius = Max(peak - (.006f + .004f * w), clearance(endY, endAngle, .006f));
            auto lower = [&](float s) {
                float angle = lowerAngle(s);
                float remain = 1 - s;
                float rise = Lerp(s + .5f * s * remain, 1 - remain * remain * remain, earFlow);
                float radius = Lerp(exitRadius, peak, rise) - (peak - endRadius) * Smooth(.53f, 1, s);
                radius += .001f * group * std::sin(PI * s);
                float fall = s * (descent + (1 - descent) * s);
                float y = exit.y - length * fall;
                float opening = overScalp ? .10f : Lerp(.24f, .17f, earFlow);
                float margin = overScalp ? .0085f : Lerp(.002f, .0085f, Smooth(0, opening, s));
                radius = clearRadius(y, angle, radius, Smooth(0, opening, s), margin);
                return Vec(radius * std::sin(angle), y, centre.z + radius * std::cos(angle));
            };

            float upperLength = overScalp ? .095f * (goal - direction).length() + .008f : 0;
            float lowerLength = (lower(1) - exit).length() + .008f;
            float pathLength = upperLength + lowerLength;
            float split = upperLength / pathLength;
            float reach = .032f + .038f * r + .012f * Smooth(.006f, .024f, edge) +
                          .012f * frontLock;
            // Re-space the ribbon vertices by the actual arclength of
            // the fitted guide. The most curved sections receive enough
            // geometry even when their vertical extent is small.
            constexpr int guideSteps = 28;
            Vec guide[guideSteps + 1];
            float distance[guideSteps + 1];
            guide[0] = p + n * .00035f;
            distance[0] = 0;
            for (int j = 1; j <= guideSteps; ++j) {
                float along = float(j) / guideSteps;
                guide[j] = along < split ? upper(along / split)
                                         : lower((along - split) / (1 - split));
                distance[j] = distance[j - 1] + (guide[j] - guide[j - 1]).length();
            }
            float extent = longCard ? distance[guideSteps] : Min(.88f * distance[guideSteps], reach);
            Vec points[9];
            points[0] = guide[0];
            int cursor = 1;
            for (int j = 1; j <= steps; ++j) {
                float t = float(j) / steps;
                float target = extent * t * (.76f + .24f * t);
                while (cursor < guideSteps && distance[cursor] < target) ++cursor;
                float u = InverseLerp(distance[cursor - 1], distance[cursor], target);
                points[j] = Lerp(guide[cursor - 1], guide[cursor], u);
            }

            int row = a < .55f ? 0 : a < .96f ? 1 : 3;
            float tile = .25f * row + .005f + .235f * Grain(seed + 37);
            float breadth = longCard ? (scene ? .0045f : .0033f) : (scene ? .0031f : .0023f);
            breadth *= .80f + .45f * r;
            if (row == 3) breadth *= .42f;
            float grey = Smooth(.40f, .84f, face.age);
            float temple = Smooth(.032f, .065f, std::abs(p.x)) * Smooth(1.747f, 1.695f, p.y);
            auto tint = Shade(Fibre, .81f + .23f * w + .15f * a + .09f * group);
            tint = Lerp(tint, SkinTint, .15f * Smooth(.006f, -.003f, edge));
            tint = Lerp(tint, Dye(0xb8a190, tint.a),
                        Grain(seed + 38) < grey * (.056f + .31f * temple) ? .22f + .24f * r : 0);
            tint.a = .78f + .22f * Smooth(-.003f, .006f, edge);

            Vec previous;
            for (int j = 0; j <= steps; ++j) {
                float t = float(j) / steps;
                Vec q = points[j];
                Vec radial = Vec(q.x, Max(0, q.y - centre.y), q.z - centre.z).unit();
                Vec axis = Lerp(n, radial, Smooth(0, .24f, t)).unit();
                Vec tangent = (points[std::min(j + 1, steps)] - points[std::max(j - 1, 0)]).unit();
                Vec across = Cross(axis, tangent).unit();
                if (across == Vec{}) across = Cross(n, tangent).unit();
                if (across == Vec{}) across = right;
                if (j && Dot(across, previous) < 0) across *= -1;
                previous = across;
                float width = breadth * (.25f + .75f * Smooth(0, .32f, t)) *
                              (1 - .88f * Smooth(longCard ? .72f : .60f, 1, t));
                Vec twist = (across + axis * (.18f * (r - .5f) + .12f * group * std::sin(PI * t))).unit();
                // Quicker root fade in the fine atlas and a longer visible
                // cut edge, with fully tapered tips on every ribbon.
                float uvT = j == steps ? 1.f : t + .115f * std::sin(Tau * t);
                Ribbon(q, twist * width, uvT, Shade(tint, .91f + .18f * t), 8.f, tile, binding, axis);
            }
        }
    }
}
