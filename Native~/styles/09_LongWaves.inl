// Original procedural Humagen grooming: layered, shoulder-clearing S-waves.
void StyleLongWaves() {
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
    float top = 1.76f, rx = .060f, front = .078f, rear = -.078f, ear = .074f, cheek = .060f;
    for (int k : Data.ids) {
        Vec p = nodes[k];
        if (p.y > 1.694f) {
            top = Max(top, p.y);
            rx = Max(rx, std::abs(p.x));
            front = Max(front, p.z);
            rear = Min(rear, p.z);
        }
        if (p.y > 1.602f && p.y < 1.701f && p.z > -.043f && p.z < .032f)
            ear = Max(ear, std::abs(p.x));
        if (p.y > 1.583f && p.y < 1.697f && p.z > .034f)
            cheek = Max(cheek, std::abs(p.x));
    }
    Vec centre(0, 1.677f, (front + rear) * .5f);
    float ry = top - centre.y, rz = (front - rear) * .5f;
    constexpr int latitudes = 15, azimuths = 36;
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
            fitted[i][j] = .60f * surface[i][j] + .10f *
                (surface[std::max(0, i - 1)][j] + surface[std::min(latitudes - 1, i + 1)][j] +
                 surface[i][(j + azimuths - 1) % azimuths] + surface[i][(j + 1) % azimuths]);
    auto scalpPoint = [&](float theta, float phi) {
        float a = Clamp(theta / lastPolar * (latitudes - 1), 0, latitudes - 1);
        float b = phi / Tau * azimuths;
        b -= std::floor(b / azimuths) * azimuths;
        int i = std::min(int(a), latitudes - 2), j = int(b) % azimuths;
        float h0 = Lerp(fitted[i][j], fitted[i][(j + 1) % azimuths], b - std::floor(b));
        float h1 = Lerp(fitted[i + 1][j], fitted[i + 1][(j + 1) % azimuths], b - std::floor(b));
        return centre + ray(theta, phi) * Lerp(h0, h1, a - i);
    };
    auto clearEar = [&](Vec q, float side, float release) {
        if (std::abs(q.x) > .010f) side = Sign(q.x);
        // Swept-back locks can reach a low earlobe before clearing
        // the back of the head, including on uncovered heads.
        float lower = Smooth(1.578f, 1.603f, q.y);
        float mask = Smooth(.068f, .034f, std::abs(q.z + .004f)) *
                     Smooth(1.736f, 1.695f, q.y) * lower;
        q.x += side * Max(0, ear + .010f - side * q.x) * mask * release;
        float cheekMask = Smooth(.023f, .039f, q.z) * Smooth(1.715f, 1.690f, q.y);
        q.x += side * Max(0, cheek + .008f - side * q.x) * cheekMask * release;
        return q;
    };

    // The completed neck seam gives a body-relative width and height in
    // the same chart as the hair. Fit a conservative, smooth rear profile
    // for the collar/shoulder region from the procedural garment envelopes.
    // Coefficients are continuous in seam shape, including head-size changes.
    float neckHalf = 0, neckRear = 0, neckLevel = 0;
    for (int k : Border) {
        Vec q = nodes[k];
        neckHalf = Max(neckHalf, std::abs(q.x));
        neckRear = Max(neckRear, -q.z);
        neckLevel += q.y / 52.f;
    }
    float broad = Clamp((neckHalf - .043f) / .0053f, 0, 1.35f);
    float low = Smooth(1.549f, 1.542f, neckLevel);
    float high = Smooth(1.5518f, 1.5548f, neckLevel);
    // Metres at 10 mm intervals from y=1.58 down to 1.38. The
    // width and seam-height terms account for the changing shoulder
    // depth in the head chart, rather than a hairstyle-specific body ID.
    constexpr float profile[21][4] = {
        {.07655f, .01044f, -.00399f, .00122f},
        {.07655f, .01044f, -.00399f, .00122f},
        {.07655f, .01044f, -.00399f, .00122f},
        {.07655f, .01044f, -.00399f, .00122f},
        {.07750f, .02763f, -.02057f, .00733f},
        {.08994f, .04456f, -.02849f, .00258f},
        {.10835f, .04346f, -.03543f, -.00189f},
        {.12723f, .03823f, -.03627f, -.00542f},
        {.14396f, .03169f, -.02867f, -.00419f},
        {.15520f, .03436f, -.02641f, -.00693f},
        {.16181f, .03543f, -.01889f, -.01125f},
        {.17388f, .02828f, -.01219f, -.02043f},
        {.18174f, .02636f, -.00892f, -.02751f},
        {.18211f, .03354f, -.00161f, -.02973f},
        {.18238f, .03389f, .00931f, -.02822f},
        {.18621f, .03013f, .02088f, -.02957f},
        {.18818f, .02862f, .02671f, -.03092f},
        {.18938f, .02743f, .03547f, -.03164f},
        {.19048f, .02651f, .03623f, -.03237f},
        {.19038f, .02884f, .03421f, -.03321f},
        {.19037f, .02907f, .03401f, -.03329f}
    };
    float depth[21];
    for (int j = 0; j < 21; ++j) {
        auto &c = profile[j];
        depth[j] = Max(neckRear + .020f, c[0] + broad * c[1] + low * c[2] + high * c[3]);
        if (j) depth[j] = Max(depth[j], depth[j - 1]);
    }
    auto rearDepth = [&](float y) {
        float a = Clamp((1.58f - y) * 100, 0, 20);
        int i = std::min(int(a), 19);
        float t = a - i, t2 = t * t, t3 = t2 * t;
        float m0 = .5f * (depth[i + 1] - depth[std::max(0, i - 1)]);
        float m1 = .5f * (depth[std::min(20, i + 2)] - depth[i]);
        return depth[i] * (2 * t3 - 3 * t2 + 1) + m0 * (t3 - 2 * t2 + t) +
               depth[i + 1] * (3 * t2 - 2 * t3) + m1 * (t3 - t2);
    };

    // The smooth width limit leaves room for both edges of a ribbon.
    // The safety depth is independent of the contour limit; narrowing
    // in x must never move a strand forward into a shoulder.
    float radialLimit = .218f + .028f * broad + .060f * low - .014f * high;
    auto narrow = [&](Vec q) {
        float xLimit = std::sqrt(Max(.0004f, radialLimit * radialLimit - q.z * q.z));
        float start = .85f * xLimit;
        float x = std::abs(q.x);
        if (x > start) {
            float room = xLimit - start;
            q.x = Sign(q.x) * (start + room * (1 - std::exp((start - x) / room)));
        }
        return q;
    };

    // Fill the sweep above the helix from inside. These short cores
    // turn with the longer locks and taper out before the nape.
    const int sweepCount = scene ? 34 : 52, sweepSteps = scene ? 5 : 6;
    for (int side : {-1, 1}) {
        Vec axis(side, 0, 0);
        for (int i = 0; i < sweepCount; ++i) {
            int seed = salt + side * 7573 + 71 * i;
            float lane = (i + .35f + .3f * Grain(seed)) / sweepCount;
            float start = Lerp(-.038f, .024f, lane);
            float y = 1.692f + .007f * Grain(seed + 9);
            float width = (scene ? .0036f : .0029f) * (.88f + .22f * Grain(seed + 6));
            auto tint = Shade(Fibre, .78f + .14f * Grain(seed + 7));
            for (int j = 0; j <= sweepSteps; ++j) {
                float t = float(j) / sweepSteps;
                float draw = t * (.25f + .75f * t);
                Vec q = axis * (ear + .003f + .002f * Grain(seed + 3));
                q.y = y - (.068f + .013f * lane) * t;
                q.z = start - (.048f + .009f * lane) * draw;
                Vec across = Vec(0, .16f + t, -1).unit();
                float span = width * Smooth(-.05f, .28f, t) * (1 - .92f * Smooth(.60f, 1, t));
                Ribbon(q, across * span, t, tint, 8.125f, .005f + .235f * Grain(seed + 4),
                       binding, axis, true);
            }
        }
    }

    // Long locks, jaw-length temple layers and combed outer hairs share
    // the native root order. Interior facets are emitted only inside the
    // freely hanging mass, away from the scalp and hairline.
    int available = int(samples.size()), longOrdinal = 0;
    const int longSteps = scene ? 11 : 13, frameSteps = scene ? 7 : 8, shortSteps = 4;
    int longCards = std::min(scene ? 490 : 850, available * 2);
    int shortCards = std::min(scene ? 650 : 1200, available * 2);
    int coreCards = std::min(scene ? 85 : 150, longCards);
    int coreSteps = scene ? 6 : 7;
    for (int index = 0; index < available; ++index) {
        auto [p, n, rootSeed, edge] = samples[index];
        int longs = (index + 1) * longCards / available - index * longCards / available;
        int shorts = (index + 1) * shortCards / available - index * shortCards / available;
        for (int layer = 0; layer < longs + shorts; ++layer) {
            bool longCard = layer < longs;
            bool core = false;
            if (longCard) {
                core = (longOrdinal + 1) * coreCards / longCards > longOrdinal * coreCards / longCards;
                ++longOrdinal;
            }
            int seed = rootSeed + (longCard ? layer : 487 + layer) * 971;
            float r = Grain(seed + 5), w = Grain(seed + 17), a = Grain(seed + 23);
            float group = std::sin(75 * p.x + 49 * p.z + .68f * std::sin(150 * p.z));
            Vec local = p - centre;
            Vec direction = Vec(local.x / rx, local.y / ry, local.z / rz).unit();
            float phi = std::atan2(direction.x, direction.z);
            float theta = std::atan2(std::sqrt(direction.x * direction.x + direction.z * direction.z), direction.y);
            float side = Sign(p.x + .002f * std::sin(33 * p.z));
            float frontLock = Smooth(2.05f, .40f, std::abs(phi));
            // The temples remain down and open at the centre part. Some
            // front layers stop at the jaw, while the outer layers flow
            // past the ear and meet the length at the back of the neck.
            bool frame = p.z > -.018f && frontLock > .30f &&
                         (!longCard || a < .45f + .18f * Smooth(1.75f, 1.68f, p.y));
            int steps = longCard ? (frame ? frameSteps : longSteps) : shortSteps;
            float turn = side * Lerp(frame ? 1.12f : 1.49f, frame ? 1.52f : 1.80f,
                                     Smooth(.004f, .056f, std::abs(p.x)));
            float phiEnd = Lerp(phi, turn, frontLock) + .09f * (r - .5f) + .035f * group;
            side = Sign(std::sin(phiEnd));
            float thetaEnd = Max(theta, 1.46f + .07f * w);
            Vec goal(std::sin(thetaEnd) * std::sin(phiEnd), std::cos(thetaEnd),
                     std::sin(thetaEnd) * std::cos(phiEnd));
            bool overScalp = theta < lastPolar && (goal - direction).length() > .16f;
            float crown = Smooth(1.69f, top, p.y);
            float part = Smooth(.001f, .017f, std::abs(p.x));
            float volume = (.0045f + .012f * crown + .006f * w) * Lerp(.62f, 1.f, part);
            volume *= .92f + .11f * group;
            if (hat) volume *= .25f;
            Vec startOnShell = scalpPoint(Min(theta, lastPolar), phi);
            auto upper = [&](float s) {
                Vec d = (Lerp(direction, goal, s) + up * (.085f * frontLock * std::sin(PI * s))).unit();
                float polar = std::atan2(std::sqrt(d.x * d.x + d.z * d.z), d.y);
                float angle = std::atan2(d.x, d.z) + .030f * std::sin(5 * s + group) * std::sin(PI * s);
                Vec q = scalpPoint(polar, angle);
                float rise = Smooth(0, .34f, s);
                q += (p - startOnShell) * (1 - Smooth(0, .50f, s)) +
                     (q - centre).unit() * ((volume + .002f * std::sin(7 * s + group)) * rise);
                return clearEar(q, side, Smooth(0, .46f, s));
            };
            Vec exit = overScalp ? upper(1) : p + n * .00045f;
            Vec flow = overScalp ? (exit - upper(.90f)).unit()
                                 : (ProjectOnPlane(up * -1 + back * .15f, n).unit() + n * .24f).unit();
            float vertical = Max(.48f, -flow.y);
            Vec slope(Clamp(flow.x / vertical, -.75f, .75f), 0, Clamp(flow.z / vertical, -.80f, .35f));

            // Retain a gentle vertical fall for the side layers; the
            // rear length settles near the neck before following the
            // measured shoulder setback. Its side-to-side waves are
            // phased continuously across the width and not one shared kink.
            float endY = 1.402f + .019f * r + .013f * std::abs(std::sin(phiEnd)) + .0035f * group;
            if (a < .17f) endY += .010f + .014f * w;
            if (frame)
                endY = Min(exit.y - .025f, nodes[5214].y + .005f + .021f * r);
            float spread = std::sin(phiEnd) * (.078f + .019f * frontLock + .012f * w) +
                           .008f * (r - .5f);
            float napeZ = rear - .003f - .009f * w;
            float startSweep = Smooth(1.673f, 1.564f, exit.y);
            float startSpread = Smooth(1.655f, 1.500f, exit.y);
            float phase = 1.24f * std::sin(phiEnd) + .65f * std::cos(phiEnd) +
                          .62f * group + .75f * (r - .5f) + 12 * (p.y - 1.69f);
            float amplitude = .011f + .007f * w + .003f * frontLock;
            // Keep fibres from the same wave together, with a little
            // depth variation inside each lock and a full range of layers.
            float outer = .58f * w + .42f * (.5f + .5f * group);
            auto lower = [&](float s) {
                Vec q = exit;
                q.y = Lerp(exit.y, endY, s);
                float drop = exit.y - q.y;
                float release = Smooth(0, .050f, drop);
                float cycle = (1.688f - q.y) * 40.f + phase;
                float continuation = drop * (1 - Smooth(0, .049f, drop));
                if (frame) {
                    float xEnd = side * (Max(cheek + .009f, std::abs(exit.x)) - .005f);
                    q.x = Lerp(exit.x, xEnd, Smooth(0, 1, s)) +
                          .007f * std::sin(cycle) * release;
                    q.z = exit.z - (.018f + .012f * w) * Smooth(0, 1, s) +
                          .0045f * std::sin(cycle + .8f) * release;
                } else {
                    float spreadT = Clamp01((Smooth(1.655f, 1.500f, q.y) - startSpread) /
                                           Max(.001f, 1 - startSpread));
                    q.x = Lerp(exit.x, spread, spreadT);
                    q.x *= 1 - .11f * Smooth(1.48f, 1.404f, q.y);
                    q.x += amplitude * (.48f + .52f * std::abs(std::sin(phiEnd))) *
                           std::sin(cycle) * release;
                    float sweep = Clamp01((Smooth(1.673f, 1.564f, q.y) - startSweep) /
                                         Max(.001f, 1 - startSweep));
                    float nearZ = Lerp(exit.z, napeZ, sweep) +
                                  (.007f + .004f * w) * std::sin(cycle + .92f) * release;
                    float layerDepth = (.002f + .009f * w) * (1 - .30f * low) *
                                       (1 - .52f * Smooth(.030f, .100f, std::abs(q.x)));
                    float waveDepth = (.004f + .004f * w) * (1 - .40f * low) *
                                      (.5f + .5f * std::sin(cycle + .92f));
                    float behind = rearDepth(q.y - .005f) + layerDepth + waveDepth;
                    q.z = Lerp(nearZ, -behind, Smooth(1.608f, 1.552f, q.y));

                    // Rear depth describes the *inner* face of the hair.
                    // Fan the outer locks back before reaching the collar,
                    // then ease into the radial limit towards the tips.
                    float loft = (.046f + .013f * std::sin(cycle + 1.2f)) *
                                 release * Smooth(1.661f, 1.557f, q.y);
                    float room = Max(0, std::sqrt(Max(0, radialLimit * radialLimit - q.x * q.x)) + q.z);
                    q.z -= outer * Min(loft, room);
                }
                q += slope * continuation;
                q = clearEar(q, side, Smooth(0, .017f, drop));
                return narrow(q);
            };

            float upperLength = overScalp ? .095f * (goal - direction).length() + .008f : 0;
            float lowerLength = exit.y - endY + (frame ? .012f : .052f);
            float split = upperLength / (upperLength + lowerLength);
            float reach = (frame ? .043f : .028f) + .047f * r + .014f * Smooth(.006f, .024f, edge);
            constexpr int guideSteps = 36;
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
            auto atDistance = [&](float target, int &cursor) {
                while (cursor < guideSteps && distance[cursor] < target) ++cursor;
                float u = InverseLerp(distance[cursor - 1], distance[cursor], target);
                return Lerp(guide[cursor - 1], guide[cursor], u);
            };
            float extent = longCard ? distance[guideSteps] : Min(.92f * distance[guideSteps], reach);
            Vec points[14];
            points[0] = guide[0];
            int cursor = 1;
            for (int j = 1; j <= steps; ++j) {
                float t = float(j) / steps;
                points[j] = atDistance(extent * t * (.88f + .12f * t), cursor);
            }

            int row = a < .61f ? 0 : a < .87f ? 1 : a < .97f ? 2 : 3;
            if (longCard && row == 3) row = 1;
            float tile = .25f * row + .005f + .235f * Grain(seed + 37);
            float breadth = longCard ? (scene ? .0056f : .0042f) : (scene ? .0032f : .0024f);
            breadth *= .80f + .46f * r;
            if (row == 3) breadth *= .43f;
            float grey = Smooth(.40f, .84f, face.age);
            float temple = Smooth(.032f, .065f, std::abs(p.x)) * Smooth(1.747f, 1.695f, p.y);
            auto tint = Shade(Fibre, .81f + .22f * w + .16f * a + .08f * group);
            tint = Lerp(tint, SkinTint, .15f * Smooth(.006f, -.003f, edge));
            tint = Lerp(tint, Dye(0xb8a190, tint.a),
                        Grain(seed + 38) < grey * (.056f + .31f * temple) ? .22f + .24f * r : 0);
            tint.a = .82f + .18f * Smooth(-.003f, .006f, edge);

            Vec previous;
            for (int j = 0; j <= steps; ++j) {
                float t = float(j) / steps;
                Vec q = points[j];
                Vec radial = Vec(q.x, Max(0, q.y - centre.y), q.z - centre.z).unit();
                float angle = std::atan2(radial.x, radial.z) + 1.75f * (r - .5f);
                Vec hanging(std::sin(angle), 0, std::cos(angle));
                radial = Lerp(radial, hanging, Smooth(1.655f, 1.552f, q.y)).unit();
                Vec axis = Lerp(n, radial, Smooth(0, .24f, t)).unit();
                Vec tangent = (points[std::min(j + 1, steps)] - points[std::max(j - 1, 0)]).unit();
                Vec across = Cross(axis, tangent).unit();
                if (across == Vec{}) across = Cross(n, tangent).unit();
                if (across == Vec{}) across = right;
                if (j && Dot(across, previous) < 0) across *= -1;
                previous = across;
                float width = breadth * (.26f + .74f * Smooth(0, .30f, t)) *
                              (1 - .88f * Smooth(longCard ? .81f : .60f, 1, t));
                if (longCard && !frame) width *= 1 + .18f * Smooth(1.630f, 1.555f, q.y);
                Vec twist = (across + axis * (.28f * (r - .5f) + .20f * std::sin(phase + 6 * t))).unit();
                float uvT = j == steps ? 1.f : t + .115f * std::sin(Tau * t);
                Ribbon(q, twist * width, uvT, Shade(tint, .91f + .19f * t), 8.f, tile, binding, axis, longCard);
            }

            // Dense interior facets begin under the visible locks below
            // the neck, so no opaque rectangular root reaches the part.
            if (core && !frame) {
                int start = 1;
                while (start < guideSteps && (guide[start].y > 1.615f || guide[start].z > -.045f)) ++start;
                if (start >= guideSteps - 2) continue;
                float first = distance[start], last = Lerp(first, distance[guideSteps], .94f);
                cursor = start;
                Vec inner[8];
                for (int j = 0; j <= coreSteps; ++j) {
                    float t = float(j) / coreSteps;
                    inner[j] = atDistance(Lerp(first, last, t), cursor);
                    inner[j].x *= .965f;
                    inner[j].z += .0015f;
                }
                previous = Vec{};
                auto pigment = Shade(tint, .84f);
                for (int j = 0; j <= coreSteps; ++j) {
                    float t = float(j) / coreSteps;
                    Vec q = inner[j];
                    Vec tangent = (inner[std::min(j + 1, coreSteps)] - inner[std::max(j - 1, 0)]).unit();
                    float angle = std::atan2(q.x, q.z - centre.z) + 1.8f * (w - .5f);
                    Vec axis(std::sin(angle), 0, std::cos(angle));
                    Vec across = Cross(axis, tangent).unit();
                    if (across == Vec{}) across = right;
                    if (j && Dot(across, previous) < 0) across *= -1;
                    previous = across;
                    float width = (scene ? .0052f : .0042f) * (.13f + .87f * Smooth(0, .30f, t)) *
                                  (1 - .92f * Smooth(.68f, 1, t));
                    Ribbon(q, across * width, t, pigment, 8.125f, .005f + .235f * r, binding, axis, true);
                }
            }
        }
    }
}
