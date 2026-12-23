// Original procedural swept-back recession, generated from fitted HM08 scalp and HairLocks.
void StyleReceding() {
    struct Sample {
        Vec p, n;
        int seed;
        float edge, volume;
    };
    vector<Sample> samples;
    const auto &nodes = human.p;
    const int salt = face.hairRGB ^ (face.seed * 493);
    const int rounds = scene || hat ? 3 : 2;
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
            if (edge < .0005f || n == Vec{}) continue;
            if (hat && p.y > 1.708f) continue;
            if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) continue;

            // Recess the raised hair at both front corners; the central
            // wedge and the hair behind the temples retain their coverage.
            // The shared undercoat is feathered by short transitional roots.
            float front = Smooth(.010f, .055f, p.z);
            float notch = Bell(std::abs(p.x) - .046f, .019f) * front;
            float wedge = Smooth(.024f, .006f, std::abs(p.x)) * front;
            float volume = Smooth(-.007f * wedge, .016f - .012f * wedge, edge - .037f * notch);
            // Keep a finer layer of short roots across the recessed corner.
            // Their length and coverage fade with volume, so thinning does
            // not leave large isolated patches between individual cards.
            if (Grain(seed + 7) > .56f + .44f * volume) continue;
            samples.push_back({p, n, seed, edge, volume});
        }
    }

    constexpr int steps = 4;
    int shellVertices = int(shellTangents.size()), shellTriangles = 0;
    int firstShell = int(vertices.size()) - shellVertices;
    for (int i = int(triangles.size()) - 3; i >= 0 && triangles[i] >= firstShell; i -= 3)
        shellTriangles++;
    // Keep the whole scalp within budget, thinning uniformly through the
    // accepted stream instead of cutting off the back of the scalp.
    int cards = std::min({int(samples.size()), scene ? 1950 : 3450,
        ((scene ? 18000 : 35000) - shellTriangles) / (2 * steps),
        ((scene ? 22500 : 44000) - shellVertices) / (2 * (steps + 1))});
    const auto binding = Pair(J::Head, J::Head, 0);
    for (int i = 0; i < cards; i++) {
        const auto &[p, n, seed, edge, volume] = samples[(size_t(2 * i + 1) * samples.size()) / (2 * cards)];
        float r = Grain(seed + 3), a = Grain(seed + 4), w = Grain(seed + 5);
        float fade = Smooth(.0005f, .014f, edge);
        float crown = Smooth(1.685f, 1.761f, p.y);
        float front = Smooth(.010f, .055f, p.z);
        float wedge = front * Smooth(.024f, .006f, std::abs(p.x));
        float temple = Smooth(.039f, .066f, std::abs(p.x)) * Smooth(1.734f, 1.686f, p.y);
        // Longest at the central front, progressively shorter on the sides.
        float length = Lerp(.0048f, .012f + .010f * crown + .014f * wedge, volume);
        length *= (.84f + .32f * r) * (1 - .49f * temple) * (.66f + .34f * fade);
        float lift = Lerp(.00165f, .0036f + .0020f * crown + .0054f * wedge, volume);
        lift *= (.88f + .24f * w) * (1 - .43f * temple) * (.68f + .32f * fade);
        float shell = hat ? 0 : (.00012f + (.0012f + .0008f * crown) * Smooth(.002f, .020f, edge)) * (1 - volume);
        float width = (scene ? .0026f : .0019f) * (.85f + .30f * a) * (.66f + .34f * volume);

        // The central wedge sweeps back into the crown. On either side the
        // flow fans slightly towards the temples and then down the nape.
        float wave = std::sin(96 * p.x + 42 * p.z);
        Vec flow = Vec(.09f + Sign(p.x) * (.24f * (1 - wedge) - .24f * wedge) + .07f * wave,
                       -.75f + .8f * crown + 1.28f * front, -1.28f);
        if (hat) {
            flow = Vec(.13f * Sign(p.x), -1, -.33f);
            length = Min(length, .009f);
            lift = Min(lift, .0021f);
        } else {
            flow += up * (.62f * (1 - fade));
        }
        flow = ProjectOnPlane(flow, n).unit();
        if (flow == Vec{}) flow = ProjectOnPlane(right, n).unit();
        flow = (flow + Cross(n, flow) * ((r - .5f) * .32f)).unit();
        Vec across = Cross(n, flow).unit();

        float row = volume < .80f || fade < .72f || a < .70f ? 0 : a < .98f ? .25f : .75f;
        float tile = row + .004f + .238f * Grain(seed + 41);
        if (row > 0) width *= .84f;
        // The tapered corners retain the hair's own pigment. Mixing skin
        // colour into isolated short cards produces copper-coloured strokes
        // above the darker undercoat on dark hair.
        auto tint = Shade(Fibre, Lerp(.97f + .09f * (w - .5f), .92f + .24f * w, volume));
        float silver = Smooth(.40f, .84f, face.age) * (.075f + .33f * temple);
        float grey = Grain(seed + 38) < silver ? .21f + .18f * r : 0.f;
        // Fine transitional roots carry the local mean greying; the full
        // locks retain individual greys as before.
        grey = Lerp(.27f * silver, grey, Smooth(.25f, .84f, volume) * fade);
        tint = Lerp(tint, Dye(0xb8a190, tint.a), grey);
        tint.a = fade * (.46f + .54f * volume);
        for (int k = 0; k <= steps; k++) {
            float t = float(k) / steps, crest = 4 * t * (1 - t);
            // A low arch lifts the wedge from the front, then lays its tips
            // back into the next layer. Short margin cards follow the skin.
            float height = shell * Smooth(0, .23f, t) + lift * (1.86f * t - 1.22f * t * t) - 2.2f * length * length * t * t;
            Vec centre = p + flow * (length * t) + n * height
                         + across * (length * (.08f * wave + .12f * (a - .5f)) * t * t);
            Vec half = (across + n * ((w - .5f) * (.18f + .78f * t))) * (width * (1 - .63f * t * t));
            if (hat) centre.y = Min(centre.y, 1.712f - std::abs(half.y));
            float shade = Lerp(.94f + .12f * t, .83f + .24f * t + .17f * crest, volume);
            Ribbon(centre, half, t, Shade(tint, shade), 8, tile, binding, n);
        }
    }
}
