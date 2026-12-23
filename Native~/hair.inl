// Follow the neutral HM08 crown used by the cap pattern, before
// emitting triangles and attaching hair. Keep the brow free and limit
// displacement to 13 mm even if the fitted cap is a different size.
void CapSeat() {
    if (groomed && face.hair < HairStyle::BuzzCut) {
        // Record anatomical scalp normals before CapSeat indents the crown
        // above y = 1.695 m, so transferred classic 00-03 locks under the cap
        // keep the true head slope instead of tilting outward off the tuck step.
        unseatedNormal.assign(human.p.size(), Vec{});
        const auto &quad = Data.quads;
        EachPanel([&](int i, int j, int k) {
            int a = quad[i], b = quad[j], c = quad[k];
            Vec fn = Cross(human.p[b] - human.p[a], human.p[c] - human.p[a]);
            unseatedNormal[a] += fn;
            unseatedNormal[b] += fn;
            unseatedNormal[c] += fn;
        });
        for (int k : Data.ids) unseatedNormal[k] = unseatedNormal[k] / Max(1e-15f, unseatedNormal[k].length());
    }
    for (int i : Data.ids) {
        Vec &p = human.p[i];
        if (p.y <= 1.695f) continue;
        Vec a = (Data.male[i] - Vec(0, 9.3003f, .51f)) * .101f;
        Vec b = (Data.female[i] - Vec(0, 7.8643f, .42f)) * .107f;
        Vec rest = Lerp(a, b, face.sex) + up * 1.78f;
        Vec n = (rest - Vec(0, 1.675f, -.009f)).unit();
        float excess = Dot(p - rest, n);
        float front = Smooth(.034f, .064f, p.z);
        float mask = Smooth(1.695f + .008f * front, 1.708f + .009f * front, Min(rest.y, p.y));
        // The rear panel narrows sharply above the occiput.
        float clearance = .0050f + .001f * Smooth(.020f, -.040f, rest.z)
                          + .0015f * Smooth(1.730f, 1.77f, rest.y) - .0035f * front;
        float tuck = Max(0, excess + clearance);
        if (tuck > .009f) tuck = .009f + .004f * std::tanh((tuck - .009f) / .004f);
        p -= n * (mask * tuck);
    }
}

// UV3 carries the centreline tangent on every card, including the
// lashes, brows and beard. Use both edges so twist cannot bias the
// direction of the highlight. Normals stay in the rest frame of the head.
void GroomCoordinates() {

    const auto &points = vertices;
    shape.resize(vertices.size());
    auto centre = [&](int i) { return (points[i] + points[i + 1]) * .5f; };
    for (int i = 0; i < anatomy.size(); i++) {
        auto uv = detail[i];
        // The shared ring belongs to the torso chart. Its
        // template height can coincide with the next head
        // ring even though their fitted positions differ.
        // Project both rings from the same bind-space frame.
        if (uv.z == 5 && anatomy[i].y > 1.49f && anatomy[i].y < 1.61f) {
            auto p = anatomy[i];
            auto q = points[i];
            float arc = .048f * std::atan2(std::abs(q.x), q.z + .004f);
            float along = q.y + .80f * Max(0, q.z - .043f);
            shape[i] = Vec(arc - p.x, along - p.y, Smooth(1.588f, 1.569f, p.y));
        }
        // Ribbon always appends left/right pairs in root-to-tip order.
        // The scalp shell (8.35) is a triangle soup with per-vertex
        // tangents stored separately below.
        if (uv.z < 7 || uv.z == 8.35f || uv.x != 0) continue;
        Vec prev = centre(uv.y == 0 ? i : i - 2);
        Vec next = centre(uv.y == 1 ? i : i + 2);
        shape[i] = shape[i + 1] = (next - prev).unit();
    }
    for (auto &[idx, tan] : shellTangents) shape[idx] = tan;
}

float Hairline(Vec p) {
    float x = std::abs(p.x), z = p.z;
    // On the front the lowest possible line is 1.677 minus 3.27 mm
    // of wave. Below the 18 mm follicle search band no consumer needs
    // the exact distance (most lid and mouth panels end up here).
    if (z >= .036f && p.y < 1.655f) return -.019f;
    bool shortCut = face.hair == HairStyle::Crop || face.hair == HairStyle::BuzzCut || face.hair == HairStyle::Receding;
    bool swept = face.hair == HairStyle::Quiff || face.hair == HairStyle::SidePart;
    float peak = shortCut ? .014f : swept ? .011f : .007f;
    float brow = (shortCut ? 1.736f
                  : swept  ? 1.738f
                           : 1.723f) +
                 peak * Bell(x - .046f, .019f) - .037f * Smooth(.044f, .067f, x);
    // Continue the sideburn behind the temple. A narrow notch
    // sampled by the widely spaced skull vertices makes a tooth.
    float side = 1.688f - .011f * Bell(z - .031f, .023f) - .078f * Smooth(-.013f, -.079f, z);
    float line = Lerp(side, brow, Smooth(.036f, .079f, z));
    line += .0023f * std::sin(p.x * 81 + z * 72) + .00097f * std::sin(p.x * 371 - z * 163);
    if (face.hair == HairStyle::Ponytail) {
        line -= .012f * Smooth(-.021f, -.074f, z);
        line += .014f * Smooth(.045f, .065f, x) * Smooth(-.072f, -.024f, z);
    }
    // A shallow widow's peak and asymmetric notches at the temples.
    line += Smooth(.045f, .084f, z) * (.0038f * Bell(p.x + .025f, .012f) -
            .0029f * Bell(p.x - .004f, .008f) + .0013f * std::sin(214 * p.x + face.seed % 17));
    // Do not include the pinna in the hair-bearing surface.
    line += .025f * Smooth(.059f, .069f, x) * Smooth(1.699f, 1.677f, p.y) * Smooth(-.035f, -.015f, z);
    return p.y - line;
}

// The clipped temple follows the ridge above the pinna. Keep
// the hairline tint and the short shafts on the same surface.
float TempleFade(Vec p) {
    if (face.hair != HairStyle::Ponytail) return 0;
    float x = std::abs(p.x);
    float baseY = 1.651f + .027f * Bell(p.z, .023f) + .015f * Smooth(.036f, .065f, p.z);
    return Smooth(.044f, .061f, x) * Smooth(.082f, .069f, x) * Smooth(-.076f, -.041f, p.z) *
           Smooth(.067f, .037f, p.z) * Smooth(baseY, baseY + .023f, p.y) * Smooth(1.718f, 1.699f, p.y);
}

// Coverage is evaluated on the bone and the soft return under
// the jaw. The moustache tapers along the actual cupid's bow.
float Whiskers(Vec p, float &lip) {
    lip = 0;
    if (face.beard == BeardStyle::Shaved || p.z < -.006f || p.y > human.p[455].y + .084f) return 0;
    float x = std::abs(p.x);
    float mouth = human.p[455].y;
    float wing = Smooth(.006f, .030f, x);
    float line = mouth + .0074f - .0115f * wing;
    lip = Bell(p.y - line, .0056f + .0021f * wing) * Smooth(.036f, .020f, x) * Smooth(.074f, .096f, p.z) *
          Smooth(.119f, .114f, p.z);
    lip *= 1 - .19f * Bell(p.x, .0032f);
    lip *= .26f + .74f * Smooth(mouth - .003f - .006f * wing, mouth + .0035f - .007f * wing, p.y);
    if (face.beard == BeardStyle::Moustache) return lip;
    float edge = mouth - .012f + .048f * Smooth(.020f, .066f, x) + .0029f * std::sin(p.z * 105 + 46 * p.x);
    // The lower sideburn blends into a slant across the cheek,
    // then wraps forward to the underside of the mandible.
    float rear = Smooth(.074f, .026f, p.z);
    edge -= .010f * Bell(p.z - .064f, .022f);
    edge += .030f * Smooth(.054f, .016f, p.z) * Smooth(.042f, .056f, x);
    float start = Smooth(edge + .012f, edge - .016f, p.y);
    float height = p.y - mouth;
    float turn = Smooth(.030f, -.048f, height);
    float border = .006f + .024f * turn * turn + .0035f * Bell(height + .006f, .012f) +
                   .0026f * std::sin(p.y * 181 + p.x * 60);
    float jaw = Smooth(border - .008f, border + .025f, p.z);
    jaw *= 1 - .35f * rear * Smooth(.043f, .015f, p.z);
    float floor = .014f * rear + .009f * Smooth(.094f, .053f, p.z);
    float under = Smooth(1.534f + floor, 1.556f + floor, p.y);
    float part = Bell(p.y - mouth + .008f, .012f) * Bell(x, .024f);
    float lowerLip = Bell(p.y - mouth + .016f, .0067f) * Bell(x, .0103f);
    float chin = Max(start * (1 - part), .77f * lowerLip) * jaw * under;
    return Max(chin, lip);
}

// A lock has continuous UVs from root to tip. The second edge
// follows the same skin binding, also on the deforming throat.
void Ribbon(Vec centre, Vec width, float t, Color tint, float kind, float seed, Binding w, Vec skinNormal,
            bool loose = false) {
    int v = vertices.size();
    vertices.push_back(centre - width);
    vertices.push_back(centre + width);
    weights.push_back(w);
    weights.push_back(w);

    Pixel pigment(tint);
    colors.push_back(pigment);
    colors.push_back(pigment);
    detail.push_back(Attr(0, t, kind, seed));
    detail.push_back(Attr(1, t, kind, seed));
    auto guide = Attr(skinNormal.x, skinNormal.y, skinNormal.z, (loose ? -1 : 1) * (1 + t));
    anatomy.push_back(guide);
    anatomy.push_back(guide);
    if (kind == Lash || kind == Brow || kind == Bristle) strands.push_back({v, width});
    if (t == 0) return;
    triangles.push_back(v - 2);
    triangles.push_back(v);
    triangles.push_back(v - 1);
    triangles.push_back(v - 1);
    triangles.push_back(v);
    triangles.push_back(v + 1);
}

void Comb(Vec p, Vec n, Vec direction, float length, float width, float lift, float bend, float seed,
          Color tint, int steps, float kind, Binding binding) {
    auto across = Cross(n, direction).unit();
    if (across == Vec{}) return;
    // Variant B macro-cards (the sole hair system). The seed is detail.w
    // and selects the atlas row: 0 dense base, 1 sculpted bundles,
    // 2 separated curls/texture, 3 flyaways. Layer widths and segment
    // caps are per row and per profile; Scene cards are wider, fewer.
    int row = std::clamp(int(seed * 4.f), 0, 3);
    if (kind == 8) {
        static const float kMul[2][4] = {{2.0f, 1.25f, 1.10f, 1.15f}, {2.7f, 1.75f, 1.50f, 1.35f}};
        width *= kMul[scene ? 1 : 0][row];
        bool quiffFront = face.hair == HairStyle::Quiff && p.z > .028f && p.y > 1.69f;
        int cap = row == 1 && quiffFront ? 5 : 4;
        steps = std::min(steps, cap);
    } else {
        // Beard / temple-fade cards (kinds 9, 9.4): inner base Row 0,
        // outer texture Row 2, feather edges Row 3.
        static const float kMul[2][4] = {{1.45f, 1.20f, 1.05f, 1.00f}, {2.0f, 1.75f, 1.50f, 1.40f}};
        width *= kMul[scene ? 1 : 0][row];
        steps = std::min(steps, 3);
    }
    float fall = kind == 8 ? length * length * (4.2f + seed * 1.7f) : 0;
    // Only the crown holds its lift; the sides stay combed flat to the tail.
    if (face.hair == HairStyle::Ponytail)
        fall *= 1 - .55f * Smooth(1.700f, 1.748f, p.y) * Smooth(.064f, .036f, std::abs(p.x)) * Smooth(-.064f, -.022f, p.z);
    for (int i = 0; i <= steps; i++) {
        float t = (float)i / steps;
        // A tangent that continues straight above the crown
        // clears the skull by several mm over a 30 mm lock.
        auto pos =
            p + direction * (length * t) + n * (lift * t * (2 - t) - fall * t * t) + across * (bend * t * t);
        // Twist the cross section and separate high guard hairs
        // from the denser, darker layer next to the skin.
        float twist = (seed - .5f) * (.32f + 1.24f * t);
        float crest = 4 * t * (1 - t);
        pos += across * (crest * width * (seed - .51f) * .81f);
        if (kind == 8 && !hat) {
            // Ease tips down into the next tuft instead of leaving all
            // the cut ends standing at the same angle to the scalp.
            float sweep = Smooth(.011f, .037f, length);
            pos += n * (lift * sweep * (.34f * crest - .78f * t * t));
            if (face.hair == HairStyle::Quiff) {
                float front = Smooth(.029f, .078f, p.z);
                pos += length * front * (right * (.24f * t * t) + back * (.23f * t * t));
            }
        }
        // Narrow the visible cross section continuously. A broad flat
        // terminal edge catches the entire environmental highlight.
        auto edge = (across + n * twist) * (width * (1 - .78f * t * t));
        // Only the roots merge with the scalp. A strand bends
        // onto the dark hair underneath towards its free end.
        auto pigment = kind == 8 ? Lerp(tint, Fibre, t * .43f) : tint;
        pigment.a = tint.a;
        pigment = Shade(pigment, .80f + .32f * t + .16f * crest);
        Ribbon(pos, edge, t, pigment, kind, seed, binding, n);
    }
}

void Curl(Vec root, Vec n, Vec flow, float scale, float r, float w, Color tint, Binding binding) {
    auto axis = Cross(n, flow).unit();
    if (axis == Vec{}) return;
    float radius = scale * (.00231f + .00434f * r) * 1.14f;
    // Moderately narrow spiral cards (not flat wide paddles): Row 2
    // rings below, wider and coarser in Scene, thinner and finer in
    // Portrait. Vary radius/height/angle for air gaps between curls.
    float width = Min(.00114f * scale, .18f * radius) * (scene ? 2.10f + .30f * w : 1.55f + .30f * w);
    // Return the tip into the neighbouring curl. Its outside
    // edge is the middle of the coil, not a row of loose ends.
    float arc = 3.27f + 2.37f * Grain((int)(r * 7654 + w * 221));
    float stretch = .77f + .71f * Grain((int)(r * 12007));
    int steps = std::clamp((int)std::ceil(arc * std::sqrt(radius / .00069f)), 10, 17);
    if (scene) steps = std::clamp(steps / 2, 4, 5);
    else steps = std::clamp(steps - 6, 6, 7);
    for (int i = 0; i <= steps; i++) {
        float t = (float)i / steps, theta = t * arc;
        float x = std::sin(theta), y = std::cos(theta);
        float drift = (r - .5f) * 1.06f;
        // Stretch one half of the bend, then tuck the end
        // back between the neighbouring clumps.
        x *= 1 + .13f * (w - .5f) * y;
        y += .14f * t * t;
        auto p = root + radius * (flow * (x * stretch + drift * t) + n * (1 - y + .12f * t) +
                                  axis * ((1.47f + w) * t + .23f * x));
        auto radial = n * y - flow * x;
        auto core = radial * (radius * .042f * std::sin(t * PI));
        p += core;
        auto across = (axis * 1.08f + radial * (.42f + .28f * w)) * (width * (1 - .63f * t * t)) + core;
        auto pigment = Shade(tint, .86f + .64f * (1 - y) * .5f);
        // Main coil rings sample the separated-curl row (Row 2).
        Ribbon(p, across, t, pigment, 8, .5f + .24f * w, binding, n);
    }
    // External flyaway curls sample the feather row (Row 3).
    if (r > (scene ? .65f : .50f))
        Comb(root, n, (axis * .72f + flow).unit(), 2.16f * radius, .235f * radius, 1.64f * radius,
             radius * (w - .5f), .75f + .24f * r, Shade(tint, .79f), 2, 8, binding);
}

void Scalp(Vec p, Vec n, int seed, bool hat) {
    float r = Grain(seed + 2), w = Grain(seed + 3), a = Grain(seed + 4);
    auto type = face.hair;
    bool curls = type == HairStyle::Curls, shortCut = type == HairStyle::Crop;
    float edge = Hairline(p) + .0078f * (r - .52f) + .0017f * std::sin(281 * p.x + 159 * p.z);
    if (edge < .0005f && type == HairStyle::Ponytail) {
        float clipped = TempleFade(p);
        if (clipped > .08f && a < clipped && std::abs(n.x) > .48f) {
            auto part = ProjectOnPlane(Vec(0, .72f + .76f * w, -1.22f + .83f * r), n).unit();
            auto baseTint = Lerp(SkinTint, Fibre, .31f + .32f * w);
            Comb(p, n, part, .0051f + .0041f * r, .000107f + .000097f * w, .00089f, .00069f * (a - .5f), r,
                 baseTint, 3, 9.4f, Pair(J::Head, J::Head, 0));
        }
        return;
    }
    if (edge < -.0007f || hat && p.y > 1.708f) return;
    if (p.y < 1.686f && std::abs(p.x) > .067f && p.z > -.022f) return;
    float fade = Smooth(-.003f, .014f, edge);
    float crown = Smooth(1.677f, 1.764f, p.y);
    float fringe = Smooth(.013f, .083f, p.z) * Smooth(1.684f, 1.737f, p.y);
    float wave = std::sin(115 * p.x + 68 * p.z);
    // Neighbours share the long wave but have different bends at the
    // tip. A single periodic wave produces evenly spaced comb marks.
    float parting = std::sin(271 * p.x - 198 * p.z + 137 * p.y + wave);
    float group = .59f * std::sin(375 * p.x + 152 * p.z + 114 * p.y + .77f * wave) +
                  .41f * std::sin(121 * p.x + 251 * p.z - 2.8f * parting);
    float side = Sign(p.x);
    auto flow = Vec(-.27f + .32f * wave + .59f * (r - .50f), -1 + crown, -.69f);
    float shade = (.93f + .35f * a) * (.91f + .18f * w + .11f * group);
    float length = .017f + .017f * crown, width = .0037f, lift = .0037f + .003f * crown;
    if (shortCut) {
        length *= .52f + .33f * crown;
        flow += Vec(-1.22f, 1.13f, -.45f) * fringe;
        width = .00171f;
        lift *= .91f + .55f * fringe;
        shade += Smooth(1.712f, 1.675f, p.y) * .61f;
    } else if (type == HairStyle::Quiff) {
        // Lie along the part until the hair has cleared the
        // front row. Vary the elevation within each section.
        length *= 1 + .14f * fringe;
        float part = Smooth(-.047f, -.034f, p.x + .007f * wave);
        flow += Vec(3.68f * part - 1.24f, .78f, -1.41f) * fringe;
        width = .00166f;
        lift *= .82f + .32f * crown + .95f * fringe;
        shade *= .63f;
    } else if (type == HairStyle::Ponytail) {
        flow = Vec(-p.x, 1.683f - p.y, -.111f - p.z) + Vec(.013f * wave, .006f * wave, 0);
        flow.y += .097f * Smooth(1.710f, 1.682f, p.y) * Smooth(-.006f, .019f, p.z);
        // Hair drawn back into a tail still stands a few millimetres off
        // the scalp and gathers into combed clumps with shallow partings.
        float top = Smooth(1.700f, 1.748f, p.y) * Smooth(.064f, .036f, std::abs(p.x)) * Smooth(-.064f, -.022f, p.z);
        lift = .0051f + .0021f * wave + (.0016f + .0028f * group) * top;
        length = .041f + .009f * top;
        width = .00127f;
        shade *= .80f + .36f * (.5f + .5f * group) + .08f * parting;
    } else {
        flow += Vec(std::cos(18 * r), std::sin(23 * a), std::sin(18 * r)) * 1.75f;
        shade *= .98f;
        length = .009f + .0065f * w;
        lift = .0028f + .0028f * r;
        width = .00148f;
    }
    if (hat) {
        flow = Vec(.13f * side, -1, -.33f);
        lift = .0023f;
        length = .012f;
        width = .0021f;
    }
    flow = ProjectOnPlane(flow, n).unit();
    flow = (flow + Cross(n, flow) * (.23f * group + .073f * parting)).unit();
    if (flow == Vec{}) return;
    // Mix short transitional hairs into the colour of their
    // roots. Long locks retain the full local hair pigment.
    auto tint = Lerp(Shade(Fibre, shade), SkinTint, .23f * Smooth(.008f, -.003f, edge));
    // Alpha holds coverage on attached locks. Fade over eight mm
    // measured at the follicle, independent of the lock direction.
    float grey = Smooth(.40f, .84f, face.age);
    float templeGrey = Smooth(.032f, .062f, std::abs(p.x)) * Smooth(1.747f, 1.696f, p.y);
    float silver = grey * (.056f + .31f * templeGrey);
    tint = Lerp(tint, Dye(0xb8a190, tint.a), Grain(seed + 38) < silver ? .21f + .18f * r : 0);
    tint.a = .34f + .66f * Smooth(-.003f, .009f, edge);
    auto templeSkin = SkinTint;
    templeSkin.a = tint.a;
    auto bindHead = Pair(J::Head, J::Head, 0);
    // At the temple a long card can disappear behind the skull
    // and emerge as a detached tip above the ear. Follow the
    // receding hairline, including strands rooted on the crown.
    bool temple = p.y < 1.713f && p.z > -.018f && std::abs(p.x) > .042f;
    // Root small sprays of short hairs directly on the border.
    // They run into the longer locks with different slopes and
    // individual tapers. Keep the pinna and the forehead clear.
    if (!hat && edge < .006f && p.y > 1.587f) {
        float up = Smooth(.032f, .069f, p.z);
        float nape = Smooth(-.027f, -.062f, p.z);
        auto cut = ProjectOnPlane(Vec(-.46f * up, 1 - 1.96f * nape, -.43f), n).unit();
        cut = (cut + flow * (.19f + .16f * r)).unit();
        auto across = Cross(n, cut);
        for (int j = 0; j < (edge > .0025f ? 1 : 2); j++) {
            float spread = Grain(seed + 7 + j) - .5f;
            auto dir = (cut + across * (spread * .55f + .17f * wave)).unit();
            auto origin = p + across * ((j - .5f) * .00061f) + n * .00023f;
            // Hair drawn back into a tail lies flat over the margin:
            // longer, low fine hairs instead of a row of short spikes.
            bool sleek = face.hair == HairStyle::Ponytail;
            float reach = (.0056f + .0051f * Grain(seed + 11 + j)) * (sleek ? 2.3f : 1);
            float rise = (.00129f + .00046f * w) * (sleek ? .30f : 1);
            Comb(origin, n, dir, reach, .000073f + .000078f * a, rise, .0028f * spread, Grain(seed + 14 + j), tint,
                 sleek ? 5 : 3, 8, bindHead);
        }
        if (edge < .0014f + .0026f * Grain(seed + 29)) return;
    }
    if (edge < 0 || temple && p.y < 1.686f) return;
    if (curls && !hat && w > .24f && edge > .007f && (!temple || p.y > 1.698f)) {
        float volume = .97f + .13f * wave + .19f * std::sin(191 * p.y + 165 * p.z);
        // A curl rooted on the fringe may loop forward onto bare
        // skin. Roll the first half-turn back towards the part.
        float fringeCurl = fringe * Smooth(.026f, .004f, edge);
        flow = (flow + ProjectOnPlane(up, n) * (1.8f * fringeCurl)).unit();
        Curl(p, n, flow, (.29f + .76f * fade) * volume, r, w, tint, bindHead);
        return;
    }
    float size = (.63f + .54f * w) * (.39f + .66f * fade);
    bool fine = a < .29f || edge < .003f || temple && edge < .010f;
    if (temple && edge < .008f && p.y < 1.690f) return;
    if (temple) {
        auto back = ProjectOnPlane(wlface::back, n);
        flow = Lerp(flow, back, .72f * Smooth(1.702f, 1.670f, p.y)).unit();
        tint = Lerp(tint, templeSkin, .24f * Smooth(.010f, .001f, edge));
    }
    if (edge < .010f && !hat) {
        // The first row rises away from the brow before joining
        // the part. Keep the tips over the hair-bearing surface.
        auto inward = ProjectOnPlane(up, n).unit();
        flow = (flow + inward * (1.62f * Smooth(.011f, .001f, edge))).unit();
    }
    if (temple) {
        size *= .29f + .71f * Smooth(1.686f, 1.713f, p.y);
        if (flow.y < 0) size = Min(size, (p.y - 1.684f) / (-flow.y * length));
        tint = Lerp(tint, templeSkin, .56f * Smooth(1.697f, 1.685f, p.y));
        fine |= p.y < 1.698f;
    }
    float h = lift * size * (.63f + .53f * r) * (fine ? 1.16f : 1);
    // Keep fine hairs continuous with the raised mass and comb
    // away from the temple instead of crossing bare skin.
    float border = 1 - Smooth(.001f, .009f, edge);
    length *= 1 - .21f * border;
    h *= (1 - .65f * border) * (.99f + .29f * group);
    if (curls && !hat) h *= 1.23f;
    length *= .95f - .13f * fringe;
    if (hat && p.y + flow.y * length * size + n.y * h > 1.712f) return;
    // Variant B macro-cards: three density layers over one root, carved
    // from different atlas rows (detail.w selects the tile). Layer 0 is
    // the dense base, layer 1 the sculpted mid bundles (curls smooth
    // cards on Row 2), layer 2 the raised flyaway feathers (Row 3).
    float span = length * size;
    int steps = std::clamp(int(span * 274) + 3, 4, 14);
    float bow = ((r - .53f) * .41f + .092f * parting) * span;
    float breadth = width * (fine ? .13f : .48f) * (.75f + .48f * r);
    float r0 = Grain(seed + 41) * .24f;
    float r1 = (curls ? .5f : .25f) + Grain(seed + 42) * .24f;
    float r3 = .75f + Grain(seed + 43) * .24f;
    Comb(p, n, flow, span, breadth, h, bow, r0, tint, steps, 8, bindHead);
    if (!hat && Grain(seed + 50) < (scene ? .48f : .72f)) {
        auto across = Cross(n, flow);
        auto dir2 = (flow + across * (.26f * (Grain(seed + 52) - .5f) + .10f * group)).unit();
        Comb(p, n, dir2, span * (.88f + .10f * Grain(seed + 53)), breadth * .80f,
             h * (1.12f + .18f * Grain(seed + 54)) + .0003f,
             bow * (1.15f + .20f * Grain(seed + 55)), r1, Shade(tint, 1.06f), steps, 8, bindHead);
    }
    if (!hat && Grain(seed + 56) < .12f + .45f * Max(fringe, Max(crown, border))) {
        auto across = Cross(n, flow);
        auto dir3 = (flow + across * (.45f * (Grain(seed + 57) - .5f))).unit();
        Comb(p, n, dir3, span * (.80f + .20f * Grain(seed + 58)), breadth * .55f,
             h * (1.15f + .15f * Grain(seed + 59)), bow * 1.30f,
             r3, Shade(tint, 1.10f), 3, 8, bindHead);
    }
}

void Beard(Vec p, Vec n, int seed, float head) {
    float lip;
    float mask = Whiskers(p, lip);
    float r = Grain(seed + 2), w = Grain(seed + 3), a = Grain(seed + 4);
    if (mask < .065f || mask < Grain(seed + 7) || n.z < -.52f || p.z < .001f || std::abs(p.x) > .070f ||
        p.z > .117f || head < .105f || lip > .08f && n.y < -.48f)
        return;
    bool stubble = face.beard == BeardStyle::Stubble;
    float side = Sign(p.x);
    float jaw = Smooth(.024f, .051f, std::abs(p.x));
    float curl =
        .36f * std::sin(173 * p.x + 62 * p.y + 43 * p.z) + .24f * std::sin(275 * p.z - 112 * p.x + 237 * p.y);
    float turn = Smooth(.015f, .069f, p.z) * (1 - Smooth(1.583f, 1.636f, p.y));
    float follow = jaw * (.19f + .68f * turn);
    auto down = Vec(side * (lip * .93f - .86f * follow) + curl + (r - .5f) * .58f, -1,
                    -.22f + .32f * jaw + .86f * follow);
    auto dir = ProjectOnPlane(down, n).unit();
    float shade = .55f + .51f * a;
    float tufts = .55f + .22f * std::sin(207 * p.x + 100 * p.z + 45 * p.y) +
                  .23f * std::sin(293 * p.z - 97 * p.y + 121 * p.x);
    if (stubble && a > .54f + .42f * tufts) return;
    bool fine = stubble || r < .38f || mask < .37f || lip > .2f && w < .42f;
    bool dense = mask > .53f && lip < .1f && !stubble;
    if (dense && Grain(seed + 27) < .31f) return;
    float length = stubble ? .00279f : Lerp(.0133f - .0037f * jaw, .0072f, lip);
    length *= Lerp(.33f, 1, mask) * (.61f + .45f * w + .32f * tufts);
    if (lip > .05f && dir.y < 0) {
        // Limit the downward reach at the vermilion. The ends
        // can still fan out past the corners of the mouth.
        float gap = p.y - human.p[455].y + .00075f + .0051f * Smooth(.012f, .025f, std::abs(p.x));
        if (gap < .0007f) return;
        length = Min(length, gap / (-dir.y + .065f));
    }
    float width = (stubble ? .000145f
                   : fine  ? .00031f
                           : .0006f - .00017f * lip) *
                  (.66f + .53f * a + .17f * tufts);
    if (!stubble && lip > .22f) width *= 1.17f;
    if (dense) width *= 1.07f;
    auto binding = Pair(J::Neck, J::Head, head);
    if (stubble) {
        // A few days of growth: straight stubs a millimetre or two long
        // that all lean the same way along the jaw. They thin out quickly
        // towards the cheek, where single hairs stand apart.
        if (Grain(seed + 31) > .52f * (.30f + .70f * Smooth(.18f, .72f, mask))) return;
        auto lean = ProjectOnPlane(Vec(side * (lip * .93f - .86f * follow) + .60f * curl + (r - .5f) * .52f, -1,
                                       -.22f + .32f * jaw + .86f * follow),
                                   n)
                        .unit();
        auto across = Cross(n, lean).unit();
        if (across == Vec{}) return;
        float reach = (.00078f + .00082f * w) * (.72f + .28f * mask);
        float half = (.000070f + .000036f * a) * (scene ? 1.8f : 1.f);
        auto stub = Lerp(Shade(Fibre, .84f + .55f * a), SkinTint, .36f + .18f * (1 - mask));
        for (int i = 0; i <= 2; i++) {
            float t = .5f * i;
            Ribbon(p + lean * (reach * t) + n * (reach * .36f * t), across * (half * (1 - .42f * t * t)), t, stub,
                   Bristle, r, binding, n);
        }
        return;
    }
    auto colour = Lerp(Shade(Fibre, shade), SkinTint, .44f * Smooth(.80f, .08f, mask));
    // Unresolved fibres take on the value of the underlying
    // skin, especially across the thin edges of the moustache.
    if (stubble)
        colour = Lerp(colour, SkinTint, .23f + .23f * (1 - mask));
    else {
        colour = Lerp(colour, SkinTint, .052f + .061f * lip);
        float grey = Smooth(.38f, .86f, face.age) * (.14f + .21f * tufts) * (1 - .69f * lip);
        if (Grain(seed + 39) < grey) colour = Lerp(colour, Dye(0xb6a698, colour.a), .23f + .21f * r);
    }
    // Variant B beard: inner base cards (Row 0) carry the bulk, outer
    // textured bundles (Row 2) carry the fibre texture, and feather
    // edges (Row 3) break the lip/cheek outline. Widths widen in Comb.
    float b0 = Grain(seed + 61) * .24f;
    float b2 = .5f + Grain(seed + 62) * .24f;
    float b3 = .75f + Grain(seed + 63) * .24f;
    Comb(p, n, dir, length, width, length * (stubble ? .11f : .106f + .217f * a), (w - .5f) * length * .54f, b0,
         colour, stubble ? 2 : 3, stubble ? 9.4f : 9, binding);
    if (dense && p.y < 1.584f && head > .52f && w > .52f) {
        // Split the outer tufts along the changing jaw tangent.
        auto guard = (dir + Cross(n, dir) * (.88f * r - .41f)).unit();
        Comb(p, n, guard, length * (1.13f + .24f * r), .00027f + .00019f * w, length * (.20f + .21f * a),
             (.53f - r) * length * .31f, b2, Shade(colour, 1.08f), 2, 9, binding);
    } else if (!stubble && mask > .30f && Grain(seed + 64) < .55f) {
        auto guard = (dir + Cross(n, dir) * (.50f * (Grain(seed + 65) - .5f))).unit();
        Comb(p, n, guard, length * (1.02f + .20f * Grain(seed + 66)), width * .80f,
             length * (.15f + .15f * a), (Grain(seed + 67) - .5f) * length * .30f,
             b2, Shade(colour, 1.05f), 2, 9, binding);
    }
    if (!stubble && (lip > .05f || mask < .50f) && Grain(seed + 68) < .50f) {
        auto feather = (dir + Cross(n, dir) * (.70f * (Grain(seed + 69) - .5f))).unit();
        Comb(p, n, feather, length * .85f, width * .55f, length * (.12f + .12f * a),
             (Grain(seed + 70) - .5f) * length * .30f, b3, Shade(colour, 1.10f), 2, 9, binding);
    }
    // A short, darker undercoat bridges the shafts to the
    // pigmented roots. Keep the fine edge and the lip clear.
    if (!stubble && mask > .41f && a > .78f) {
        auto cross = Cross(n, dir);
        auto lay = (dir + (.53f - r) * cross * .78f).unit();
        Comb(p, n, lay, length * (.41f + .26f * a), width * 1.1f, length * .079f, (.45f - w) * length * .35f,
             b0, Shade(colour, .74f), 1, 9, binding);
    }
}

struct LipWall {
    Vec lo, hi;
    LipWall(Vec a, Vec b, Vec c) : lo(Min(a, Min(b, c))), hi(Max(a, Max(b, c))) {}
    bool Overlaps(Vec a, Vec b) const {
        return a.x <= hi.x && b.x >= lo.x && a.y <= hi.y && b.y >= lo.y && a.z <= hi.z && b.z >= lo.z;
    }
};
// Most roots miss the lips. Restrict the unchanged intersection
// check to patches in the same 4 mm columns as the finished tuft.
struct LipColumns {
    std::array<vector<LipWall>, 16> bins;
    static int Column(float x) { return std::clamp(int(x * 250 + 8), 0, 15); }
    void Add(LipWall wall) {
        for (int j = Column(wall.lo.x); j <= Column(wall.hi.x); j++)
            bins[j].push_back(wall);
    }
    bool Overlaps(Vec lo, Vec hi) const {
        for (int j = Column(lo.x); j <= Column(hi.x); j++)
            for (const auto &wall : bins[j])
                if (wall.Overlaps(lo, hi)) return true;
        return false;
    }
};
void TrimWhisker(int first, int index, const LipColumns &wall) {
    int n = vertices.size() - first;
    if (n == 0 || vertices[first].z < .059f || std::abs(vertices[first].x) > .051f) return;
    auto lo = vertices[first];
    auto hi = lo;
    for (int i = first + 1; i < vertices.size(); i++) {
        lo = Min(lo, vertices[i]);
        hi = Max(hi, vertices[i]);
    }
    if (!wall.Overlaps(lo, hi)) return;
    vertices.resize(first);
    weights.resize(first);
    detail.resize(first);
    anatomy.resize(first);
    colors.erase(colors.begin() + first, colors.end());
    triangles.resize(index);
    while (!strands.empty() && strands.back().first >= first)
        strands.pop_back();
}
struct RootPatch {
    Panel panel;
    int count;
    bool scalp;
};
vector<RootPatch> roots;

#include "hair_pattern.inl"

// Shortest rotation carrying one surface normal to another. Rotate
// the entire tuft together to retain its width, curl, and lift.
static Vec TurnLock(Vec v, Vec from, Vec to) {
    Vec axis = Cross(from, to);
    float d = 1 + Dot(from, to);
    if (d < .00001f) {
        Vec tangent = Cross(from, std::abs(from.x) < .8f ? right : up).unit();
        return tangent * (2 * Dot(tangent, v)) - v;
    }
    Vec step = Cross(axis, v);
    return v + step + Cross(axis, step) / d;
}

void ScalpShell(const HairPattern &pattern) {
    // Layer 0 undercoat: a thin hair-volume shell over the hair-bearing
    // scalp. It only hides bald-skin gaps between the sparse macro-cards;
    // at 1.0-2.4 mm it never forms the silhouette (no helmet on the quiff
    // or curls). Alpha feathers inside the hairline, dark Shade(Fibre)
    // pigment, flow-aligned tangents for the Kajiya-Kay response.
    if (hat) return;
    const bool fitted = !pattern.p.empty();
    const auto &nodes = fitted ? pattern.p : human.p;
    const auto &guides = fitted ? pattern.normal : smooth;
    vector<int> shellMap(nodes.size(), -1);
    vector<float> flipLift;
    if (fitted) {
        const auto &quad = Data.quads;
        for (size_t idx = 0; idx < pattern.panels.size(); ++idx) {
            auto [a, b, c] = pattern.panels[idx];
            Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
            if (Hairline(mid) < .003f) continue;
            if (mid.y < 1.686f && std::abs(mid.x) > .067f && mid.z > -.022f) continue;
            size_t pair = idx & ~size_t(1);
            if (panels[pair].c == pattern.panels[pair].c) continue;
            int k = throat.panels[pair / 2];
            int qa = quad[k], qb = quad[k + 1], qc = quad[k + 2], qd = quad[k + 3];
            bool oldAC = pattern.panels[pair].c == qc;
            int s0 = oldAC ? qa : qb, s1 = oldAC ? qc : qd;
            int o0 = oldAC ? qb : qa, o1 = oldAC ? qd : qc;
            Vec skinMid = (human.p[o0] + human.p[o1]) * .5f;
            Vec shellMid = (human.p[s0] + human.p[s1]) * .5f;
            Vec gMid = (smooth[s0] + smooth[s1]).unit();
            float sag = Dot(skinMid - shellMid, gMid);
            if (sag > 0) {
                if (flipLift.empty()) flipLift.assign(nodes.size(), 0.f);
                float need = sag + .00025f;
                flipLift[s0] = Max(flipLift[s0], need);
                flipLift[s1] = Max(flipLift[s1], need);
            }
        }
    }
    auto bindHead = Pair(J::Head, J::Head, 0);
    bool curls = face.hair == HairStyle::Curls, shortCut = face.hair == HairStyle::Crop;
    bool quiff = face.hair == HairStyle::Quiff, pony = face.hair == HairStyle::Ponytail;
    auto EmitShellVert = [&](int nodeIdx) -> int {
        if (shellMap[nodeIdx] >= 0) return shellMap[nodeIdx];
        Vec p = nodes[nodeIdx];
        Vec n = guides[nodeIdx];
        float line = Hairline(p);
        float crown = Smooth(1.677f, 1.764f, p.y);
        float fringe = Smooth(.013f, .083f, p.z) * Smooth(1.684f, 1.737f, p.y);
        float wave = std::sin(115 * p.x + 68 * p.z);
        float thick = .0012f + .0008f * crown;
        if (quiff) thick = .0010f + .0008f * crown + .0006f * fringe * Smooth(.005f, .028f, line);
        else if (pony) thick = .0010f + .0008f * crown;
        else if (shortCut) thick = .0011f + .0008f * crown + .0005f * fringe;
        else if (curls) thick = .0014f + .0010f * crown;
        float offset = .00012f + thick * Smooth(.002f, .020f, line);
        if (!flipLift.empty() && flipLift[nodeIdx] > 0) offset = Max(offset, flipLift[nodeIdx]);
        Vec flow = Vec(-.27f + .32f * wave, -1 + crown, -.69f);
        if (shortCut) flow += Vec(-1.22f, 1.13f, -.45f) * fringe;
        else if (quiff) {
            float part = Smooth(-.047f, -.034f, p.x + .007f * wave);
            flow += Vec(3.68f * part - 1.24f, .78f, -1.41f) * fringe;
        } else if (pony) {
            flow = Vec(-p.x, 1.683f - p.y, -.111f - p.z) + Vec(.013f * wave, .006f * wave, 0);
            flow.y += .097f * Smooth(1.710f, 1.682f, p.y) * Smooth(-.006f, .019f, p.z);
        }
        flow = ProjectOnPlane(flow, n).unit();
        if (flow == Vec{}) flow = Vec(0, 1, 0);
        Vec guide = smooth[nodeIdx];
        Vec q = human.p[nodeIdx] + guide * offset;
        if (fitted) flow = TurnLock(flow, n, guide);
        auto tint = Shade(Fibre, curls ? .66f + .16f * crown : .58f + .14f * crown);
        tint.a = Smooth(.005f, .024f, line);
        float u = std::atan2(p.x, p.z) * (3.2f / Tau) + 0.5f;
        float v = (p.y - 1.56f) * 4.5f;
        int idx = vertices.size();
        vertices.push_back(q);
        weights.push_back(bindHead);
        colors.push_back(Pixel(tint));
        detail.push_back(Attr(u - std::floor(u), Clamp01(v - std::floor(v)), 8.35f, 0.f));
        anatomy.push_back(Attr(guide.x, guide.y, guide.z, 1.5f));
        shellTangents.push_back({idx, flow});
        shellMap[nodeIdx] = idx;
        return idx;
    };
    for (auto [a, b, c] : fitted ? pattern.panels : panels) {
        Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
        if (Hairline(mid) < .003f) continue;
        if (mid.y < 1.686f && std::abs(mid.x) > .067f && mid.z > -.022f) continue;
        int ia = EmitShellVert(a), ib = EmitShellVert(b), ic = EmitShellVert(c);
        triangles.push_back(ia);
        triangles.push_back(ib);
        triangles.push_back(ic);
    }
}

// Keep positions and the source quad for each old scalp patch until the final join.
vector<Vec> patternNodes, unseatedNormal;
vector<int> patternQuads;

void PlanRoots() {
    roots.reserve(2048);
    const auto &quad = Data.quads;
    float density = hat ? 57000 : face.hair == HairStyle::Curls ? 208000 : 305000;
    auto plan = [&](Panel f, const vector<Vec> &nodes, bool allowScalp, bool allowBeard) {
        auto a = nodes[f.a], b = nodes[f.b], c = nodes[f.c];
        float lip;
        auto mid = (a + b + c) / 3;
        if (hat && mid.y > 1.73f) return;
        bool side = TempleFade(mid) > .03f;
        float line = Hairline(mid);
        bool scalp = line > -.018f || side;
        if (scalp ? !allowScalp : !allowBeard) return;
        if (!scalp && Whiskers(mid, lip) <= .008f) return;
        float area = .5f * Cross(b - a, c - a).length();
        bool moustache = mid.z > .082f && mid.y > 1.595f && mid.y < 1.621f;
        float follicles = scalp ? density : moustache ? 1520000 : 669000;
        if (!scalp && face.beard == BeardStyle::Stubble) follicles *= 1.83f;
        // Variant B cards root on a sparse lattice: overlapping macro-cards
        // (widened inside Comb/Curl) replace the dense strand roots.
        // Portrait roots are denser and thinner, Scene fewer and wider.
        if (scalp) {
            if (scene)
                follicles *= face.hair == HairStyle::Crop ? .072f
                    : face.hair == HairStyle::Curls ? .095f
                    : face.hair == HairStyle::Ponytail ? .043f : .047f;
            else
                follicles *= face.hair == HairStyle::Curls ? .180f
                    : face.hair == HairStyle::Ponytail ? .095f : .100f;
        }
        else if (face.beard == BeardStyle::Stubble) follicles *= scene ? .22f : .32f;
        else follicles *= scene ? .044f : .095f;
        // Extra roots along the hairline, the quiff crest and the clipped
        // temple so the card silhouette stays broken, not a smooth cap.
        if (!hat && scalp && (std::abs(line) < .012f ||
                (mid.z > .028f && mid.y > 1.70f && face.hair == HairStyle::Quiff)))
            follicles *= 1.80f;
        int count = (int)(area * follicles + Grain(f.a * 43 + f.b));
        if (count) roots.push_back({f, count, scalp});
    };
    if (face.hair >= HairStyle::BuzzCut) {
        EachPanel([&](int i, int j, int k) {
            plan({quad[i], quad[j], quad[k]}, human.p, true, true);
        });
        return;
    }

    // The two surfaces can choose different diagonals. Match their
    // two triangles per HM08 quad in source order. Facial hair still
    // uses the current neutral surface and the live mouth clearance.
    HairPattern pattern(Data, throat, face);
    pattern.Prepare();
    int index = 0;
    auto scalp = [&](Panel panel) {
        auto count = roots.size();
        plan(panel, pattern.p, true, false);
        if (count != roots.size()) patternQuads.push_back(index & ~1);
        ++index;
    };
    if (face.beard == BeardStyle::Shaved) {
        pattern.ForPanels([&](int i, int j, int k) {
            scalp({quad[i], quad[j], quad[k]});
        });
    } else {
        pattern.panels.reserve(2 * throat.panels.size());
        pattern.ForPanels([&](int i, int j, int k) {
            pattern.panels.push_back({quad[i], quad[j], quad[k]});
        });
        EachPanel([&](int i, int j, int k) {
            scalp(pattern.panels[index]);
            plan({quad[i], quad[j], quad[k]}, human.p, false, true);
        });
    }
    patternNodes = std::move(pattern.p);
}

// The skin can split a non-planar quad across the opposite diagonal.
// Carry the sample through unit-square coordinates, transferring equal
// weights from the old diagonal to the new one. Preserve the original
// interpolation exactly where the finished surface has the same split.
void RebindRoot(int pair, const HairPattern &pattern, Panel f, float w, float u, float v, Vec &p, Vec &n,
                const vector<Vec> &guideNormals) const {
    if (panels[pair].c == pattern.panels[pair].c) return;
    const auto &quad = Data.quads;
    int k = throat.panels[pair / 2];
    int a = quad[k], b = quad[k + 1], c = quad[k + 2], d = quad[k + 3];
    auto weight = [&](int i) { return f.a == i ? w : f.b == i ? u : f.c == i ? v : 0.f; };
    bool ac = panels[pair].c == c;
    float t = ac ? Min(weight(b), weight(d)) : -Min(weight(a), weight(c));
    if (t == 0) return;
    auto offset = [&](const vector<Vec> &x) { return ((x[a] - x[b]) + (x[c] - x[d])) * t; };
    p += offset(human.p);
    n = (guideNormals[f.a] * w + guideNormals[f.b] * u + guideNormals[f.c] * v + offset(guideNormals)).unit();
}

// Spatial index of the real post-CapSeat skin/ear surface paired with the
// neutral HM08 crown ceiling used by CapSeat(), so transferred classic 00-03
// locks under a cap drape smoothly over the ear/nape without piercing the cap.
struct CapSkinGrid {
    static constexpr int PhiBins = 36, YBins = 22, BinCount = PhiBins * YBins;
    static constexpr float YMin = 1.54f, YStep = .01f;
    struct Tri {
        Vec a, b, c, n;
    };
    struct BinSpan {
        uint8_t y0, y1, b0, span;
    };
    struct FlatGrid {
        int offsets[BinCount + 1]{};
        vector<int> indices;
    };
    vector<Tri> tris, capTris;
    FlatGrid bins, capBins;

    static int YBin(float y) { return std::clamp(int(std::floor((y - YMin) / YStep)), 0, YBins - 1); }
    static float Phi(Vec p) { return std::atan2(p.x, p.z + .009f); }
    static int PhiBin(float phi) {
        float u = (phi + PI) * (float(PhiBins) / Tau);
        int b = int(std::floor(u)) % PhiBins;
        return b < 0 ? b + PhiBins : b;
    }
    static BinSpan TriSpan(const Tri &t) {
        float loY = Min(t.a.y, Min(t.b.y, t.c.y)), hiY = Max(t.a.y, Max(t.b.y, t.c.y));
        int y0 = YBin(loY), y1 = YBin(hiY);
        float pa = Phi(t.a), pb = Phi(t.b), pc = Phi(t.c);
        float pLo = Min(pa, Min(pb, pc)), pHi = Max(pa, Max(pb, pc));
        if (pHi - pLo > PI) {
            if (pa < 0) pa += Tau;
            if (pb < 0) pb += Tau;
            if (pc < 0) pc += Tau;
            pLo = Min(pa, Min(pb, pc));
            pHi = Max(pa, Max(pb, pc));
        }
        int b0 = PhiBin(pLo), b1 = PhiBin(pHi);
        int span = (b1 - b0 + PhiBins) % PhiBins;
        return {uint8_t(y0), uint8_t(y1), uint8_t(b0), uint8_t(span)};
    }
    static void BuildGrid(const vector<Tri> &list, vector<BinSpan> &spans, FlatGrid &grid) {
        std::memset(grid.offsets, 0, sizeof(grid.offsets));
        grid.indices.clear();
        if (list.empty()) return;
        spans.clear();
        if (spans.capacity() < list.size()) spans.reserve(list.size());
        for (size_t id = 0; id < list.size(); ++id) {
            BinSpan sp = TriSpan(list[id]);
            spans.push_back(sp);
            for (int y = sp.y0; y <= sp.y1; ++y)
                for (int s = 0; s <= sp.span; ++s)
                    ++grid.offsets[y * PhiBins + (sp.b0 + s) % PhiBins + 1];
        }
        for (int b = 0; b < BinCount; ++b) grid.offsets[b + 1] += grid.offsets[b];
        grid.indices.resize(grid.offsets[BinCount]);
        for (int id = 0; id < int(list.size()); ++id) {
            const BinSpan &sp = spans[id];
            for (int y = sp.y0; y <= sp.y1; ++y)
                for (int s = 0; s <= sp.span; ++s) {
                    int bin = y * PhiBins + (sp.b0 + s) % PhiBins;
                    grid.indices[grid.offsets[bin]++] = id;
                }
        }
        for (int b = BinCount; b > 0; --b) grid.offsets[b] = grid.offsets[b - 1];
        grid.offsets[0] = 0;
    }
#if defined(__GNUC__) || defined(__clang__)
    __attribute__((noinline))
#endif
    void Build(const vector<Vec> &pts, const vector<Panel> &skinPanels, const Source &src, float sex) {
        tris.reserve(skinPanels.size());
        for (auto [ia, ib, ic] : skinPanels) {
            Vec a = pts[ia], b = pts[ib], c = pts[ic];
            float loY = Min(a.y, Min(b.y, c.y)), hiY = Max(a.y, Max(b.y, c.y));
            if (hiY < YMin || loY > YMin + float(YBins) * YStep) continue;
            Vec n = Cross(b - a, c - a);
            float len = n.length();
            if (len < 1e-12f) continue;
            tris.push_back({a, b, c, n / len});
        }
        vector<BinSpan> spans;
        BuildGrid(tris, spans, bins);
        {
            vector<Vec> rest(src.male.size());
            for (int i : src.ids) {
                Vec a = (src.male[i] - Vec(0, 9.3003f, .51f)) * .101f;
                Vec b = (src.female[i] - Vec(0, 7.8643f, .42f)) * .107f;
                rest[i] = Lerp(a, b, sex) + up * 1.78f;
            }
            capTris.reserve(Min(skinPanels.size(), size_t(640)));
            for (auto [ia, ib, ic] : skinPanels) {
                Vec a = rest[ia], b = rest[ib], c = rest[ic];
                float midY = (a.y + b.y + c.y) / 3.f;
                if (midY < 1.692f) continue;
                float loY = Min(a.y, Min(b.y, c.y));
                if (loY > YMin + float(YBins) * YStep) continue;
                Vec n = Cross(b - a, c - a);
                float len = n.length();
                if (len < 1e-12f) continue;
                capTris.push_back({a, b, c, n / len});
            }
        }
        BuildGrid(capTris, spans, capBins);
    }
    static bool RayTri(const Tri &t, Vec o, Vec dir, float &outS) {
        Vec ab = t.b - t.a, ac = t.c - t.a, h = Cross(dir, ac);
        float det = Dot(ab, h);
        if (std::abs(det) < 1e-12f) return false;
        Vec d = o - t.a;
        float u = Dot(d, h) / det;
        if (u < -1e-4f || u > 1.0001f) return false;
        Vec q = Cross(d, ab);
        float v = Dot(dir, q) / det;
        if (v < -1e-4f || u + v > 1.0001f) return false;
        float s = Dot(ac, q) / det;
        if (s > .01f) {
            outS = s;
            return true;
        }
        return false;
    }
    static Vec ClosestPt(const Tri &t, Vec p) {
        Vec ab = t.b - t.a, ac = t.c - t.a, ap = p - t.a;
        float d1 = Dot(ab, ap), d2 = Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return t.a;
        Vec bp = p - t.b;
        float d3 = Dot(ab, bp), d4 = Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return t.b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return t.a + ab * (d1 / (d1 - d3));
        Vec cp = p - t.c;
        float d5 = Dot(ab, cp), d6 = Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return t.c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return t.a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
            return t.b + (t.c - t.b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        float denom = 1.f / (va + vb + vc);
        return t.a + ab * (vb * denom) + ac * (vc * denom);
    }
    bool OuterRadiusIn(Vec q, const vector<Tri> &list, const FlatGrid &grid, float &rOut, Vec &nOut) const {
        Vec axis(0, q.y, -.009f);
        Vec rad = q - axis;
        float r = rad.length();
        if (r < .02f) return false;
        Vec dir = rad / r;
        int bin = YBin(q.y) * PhiBins + PhiBin(Phi(q));
        float best = -1.f;
        Vec bestN{};
        const Tri *triData = list.data();
        const int *idx = grid.indices.data();
        for (const int *p = idx + grid.offsets[bin], *e = idx + grid.offsets[bin + 1]; p != e; ++p) {
            const Tri &t = triData[*p];
            float s;
            if (RayTri(t, axis, dir, s) && s > best) {
                best = s;
                bestN = t.n;
            }
        }
        if (best < 0) return false;
        rOut = best;
        nOut = Dot(bestN, dir) >= 0 ? bestN : bestN * -1.f;
        return true;
    }
    // Smooth cap ceiling constraint matching CapSeat()'s clearance model.
    float CapCeiling(Vec q, float &rCapHard) const {
        float w = Smooth(1.6915f, 1.6955f, q.y);
        if (w <= 0) return 0;
        float rRest;
        Vec nRest;
        if (!OuterRadiusIn(q, capTris, capBins, rRest, nRest)) {
            Vec qUp(q.x, q.y + .004f, q.z);
            if (!OuterRadiusIn(qUp, capTris, capBins, rRest, nRest)) return 0;
        }
        float margin = Lerp(.0016f, .0036f, Smooth(1.6955f, 1.703f, q.y));
        rCapHard = rRest - margin;
        return w;
    }
    // Determine whether q lies inside the oriented closed head/ear mesh via
    // horizontal ray parity, returning the nearest outward surface radius so
    // locks in the air pocket behind a protruding pinna are never jumped over it.
    bool InsideSkinExit(Vec q, float clearance, float &rExit, Vec &nExit) const {
        Vec axis(0, q.y, -.009f);
        Vec rad = q - axis;
        float r = rad.length();
        if (r < .02f) return false;
        Vec dir = rad / r;
        int bin = YBin(q.y) * PhiBins + PhiBin(Phi(q));
        struct Hit {
            float s, dot;
            Vec n;
        };
        Hit hits[16];
        int count = 0;
        const Tri *triData = tris.data();
        const int *idx = bins.indices.data();
        for (const int *p = idx + bins.offsets[bin], *e = idx + bins.offsets[bin + 1]; p != e; ++p) {
            const Tri &t = triData[*p];
            float s;
            if (!RayTri(t, axis, dir, s)) continue;
            float d = Dot(t.n, dir);
            if (std::abs(d) < 1e-4f) continue;
            if (count < 16) hits[count++] = {s, d, t.n};
        }
        if (count == 0) return false;
        for (int i = 1; i < count; ++i) {
            Hit key = hits[i];
            int j = i - 1;
            while (j >= 0 && hits[j].s > key.s) {
                hits[j + 1] = hits[j];
                --j;
            }
            hits[j + 1] = key;
        }
        int wind = 0;
        float exitS = -1.f, lastS = -1.f, lastSign = 0;
        Vec exitN{};
        for (int i = count - 1; i >= 0; --i) {
            float sgn = hits[i].dot > 0 ? 1.f : -1.f;
            if (lastS > 0 && std::abs(hits[i].s - lastS) < .00005f && sgn == lastSign) continue;
            lastS = hits[i].s;
            lastSign = sgn;
            if (hits[i].s >= r - clearance) {
                if (hits[i].dot > 0) {
                    exitS = hits[i].s;
                    exitN = hits[i].n;
                }
                if (hits[i].s > r) wind += (hits[i].dot > 0 ? 1 : -1);
            }
        }
        if (wind > 0 && exitS > 0) {
            rExit = exitS;
            nExit = exitN;
            return true;
        }
        float behindS = -1.f;
        Vec behindN{};
        for (int i = 0; i < count; ++i) {
            if (hits[i].dot > 0 && hits[i].s <= r && hits[i].s > behindS) {
                behindS = hits[i].s;
                behindN = hits[i].n;
            }
        }
        if (behindS > 0) {
            rExit = behindS;
            nExit = behindN;
            return true;
        }
        return false;
    }
    Vec SeatPoint(Vec q, float clearance, float rLimitOrig, Vec &nOut) const {
        Vec axis(0, q.y, -.009f);
        Vec rad = q - axis;
        float r = rad.length();
        Vec dir = r > .02f ? rad / r : Vec(Sign(q.x), 0, 0);
        float rCapHard = 1e9f;
        float capW = CapCeiling(q, rCapHard);

        float rOuter;
        Vec nOuter;
        if (InsideSkinExit(q, clearance, rOuter, nOuter)) {
            nOut = nOuter;
            float rFree = Max(r, rOuter + clearance);
            if (capW > 0) {
                float rUnderCap;
                if (rOuter < rCapHard) {
                    float target = Min(rOuter + clearance, rOuter + (rCapHard - rOuter) * .60f);
                    rUnderCap = Clamp(r, target, rCapHard);
                } else {
                    rUnderCap = Min(r, rLimitOrig);
                    if (rUnderCap > rOuter + .00015f) rUnderCap = Max(rOuter + .00015f, rCapHard);
                }
                r = Lerp(rFree, rUnderCap, capW);
            } else {
                r = rFree;
            }
            q = axis + dir * r;
        }
        const Tri *triData = tris.data();
        const int *off = bins.offsets;
        const int *idx = bins.indices.data();
        int yb = YBin(q.y), pb = PhiBin(Phi(q));
        for (int pass = 0; pass < 2; ++pass) {
            float bestPush = 0;
            Vec pushDir{};
            for (int dy = -1; dy <= 1; ++dy) {
                int yy = yb + dy;
                if (yy < 0 || yy >= YBins) continue;
                for (int dp = -1; dp <= 1; ++dp) {
                    int pp = (pb + dp + PhiBins) % PhiBins;
                    int bin = yy * PhiBins + pp;
                    for (const int *p = idx + off[bin], *e = idx + off[bin + 1]; p != e; ++p) {
                        const Tri &t = triData[*p];
                        Vec c = ClosestPt(t, q);
                        Vec diff = q - c;
                        float d2 = diff.length2();
                        if (d2 >= clearance * clearance) continue;
                        float d = std::sqrt(d2);
                        float sd = Dot(diff, t.n);
                        if (sd >= -0.0003f) {
                            float need = clearance - sd;
                            if (need > bestPush) {
                                bestPush = need;
                                pushDir = t.n;
                            }
                        } else if (d < clearance) {
                            float need = clearance + d;
                            if (need > bestPush) {
                                bestPush = need;
                                pushDir = t.n;
                            }
                        }
                    }
                }
            }
            if (bestPush <= 0) break;
            Vec cand = q + pushDir * (bestPush * (1.f - .90f * capW));
            float cHard;
            float cW = CapCeiling(cand, cHard);
            if (cW > .10f) {
                Vec cAxis(0, cand.y, -.009f);
                float cR = (cand - cAxis).length();
                if (cR > Max(rLimitOrig, cHard)) break;
            }
            q = cand;
            nOut = pushDir;
        }
        return q;
    }
};

struct CapSkinOwner {
    CapSkinGrid *grid = nullptr;
    CapSkinOwner() = default;
    ~CapSkinOwner() { delete grid; }
    CapSkinOwner(const CapSkinOwner &) = delete;
    CapSkinOwner &operator=(const CapSkinOwner &) = delete;
};

#if defined(__GNUC__) || defined(__clang__)
__attribute__((noinline))
#endif
void SeatClassicCapLock(const CapSkinGrid &capSkin, int pair, const HairPattern &pattern, Panel f, float w,
                        float u, float v, Vec p, Vec n, size_t first) {
    Vec nRoot = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
    RebindRoot(pair, pattern, f, w, u, v, p, nRoot, smooth);
    size_t nSec = (vertices.size() - first) / 2;
    auto Rad = [](Vec pt) { return Vec(pt.x, 0, pt.z + .009f).length(); };
    Vec origC[16], origH[16];
    if (nSec <= 16) {
        for (size_t s = 0; s < nSec; ++s) {
            Vec vL = vertices[first + 2 * s], vR = vertices[first + 2 * s + 1];
            origC[s] = (vL + vR) * .5f;
            origH[s] = (vR - vL) * .5f;
        }
        for (size_t s = 0; s < nSec; ++s) {
            Vec &vL = vertices[first + 2 * s];
            Vec &vR = vertices[first + 2 * s + 1];
            float rL0 = Rad(vL), rR0 = Rad(vR);
            Vec C = origC[s];
            Vec H = origH[s];
            float halfW = H.length();
            float rC0 = Rad(C);
            Vec nLoc = s == 0 ? nRoot : n;
            if (s > 0) {
                C = capSkin.SeatPoint(C, .00045f, rC0, nLoc);
                Vec prevC = (vertices[first + 2 * (s - 1)] + vertices[first + 2 * (s - 1) + 1]) * .5f;
                Vec origStep = origC[s] - origC[s - 1];
                float origLen = origStep.length();
                if (origLen > 1e-5f) {
                    Vec step = C - prevC;
                    float prog = Dot(step, origStep) / origLen;
                    if (prog < .45f * origLen) {
                        C += origStep * ((.45f * origLen - prog) / origLen);
                        step = C - prevC;
                    }
                    float curLen = step.length();
                    if (curLen > 1.35f * origLen) {
                        Vec pulled = prevC + step * (1.35f * origLen / curLen);
                        Vec nPull = nLoc;
                        C = capSkin.SeatPoint(pulled, .00040f, Max(rC0, Rad(pulled)), nPull);
                        nLoc = nPull;
                    }
                }
            }
            Vec hFlat = ProjectOnPlane(H, nLoc);
            if (hFlat.length2() > 1e-12f && Dot(hFlat, H) > 0) H = hFlat.unit() * halfW;
            if (s > 0) {
                Vec nL = nLoc, nR = nLoc;
                Vec L2 = capSkin.SeatPoint(C - H, .00030f, rL0, nL);
                Vec R2 = capSkin.SeatPoint(C + H, .00030f, rR0, nR);
                Vec span = R2 - L2;
                float spanLen = span.length();
                if (spanLen > 1e-6f && Dot(span, H) > .65f * spanLen * halfW) {
                    C = (L2 + R2) * .5f;
                    H = (span / spanLen) * halfW;
                }
            } else {
                float ceilL, ceilR;
                Vec L1 = C - H, R1 = C + H;
                if ((capSkin.CapCeiling(L1, ceilL) > .25f && Rad(L1) > Max(rL0, ceilL)) ||
                    (capSkin.CapCeiling(R1, ceilR) > .25f && Rad(R1) > Max(rR0, ceilR))) {
                    H = origH[0];
                }
            }
            vL = C - H;
            vR = C + H;
            if (s > 0) {
                Vec a0 = origC[s - 1] - origH[s - 1], c0 = origC[s - 1] + origH[s - 1];
                Vec b0 = origC[s] - origH[s], d0 = origC[s] + origH[s];
                Vec a1 = vertices[first + 2 * (s - 1)], c1 = vertices[first + 2 * (s - 1) + 1];
                Vec nOld1 = Cross(b0 - a0, c0 - a0), nNew1 = Cross(vL - a1, c1 - a1);
                Vec nOld2 = Cross(b0 - c0, d0 - c0), nNew2 = Cross(vL - c1, vR - c1);
                if (Dot(nOld1, nNew1) <= 0 || Dot(nOld2, nNew2) <= 0) {
                    vL = C - origH[s];
                    vR = C + origH[s];
                    if (Dot(nOld1, Cross(vL - a1, c1 - a1)) <= 0 ||
                        Dot(nOld2, Cross(vL - c1, vR - c1)) <= 0) {
                        vL = origC[s] - origH[s];
                        vR = origC[s] + origH[s];
                    }
                }
            }
        }
    }
}

void BuildLocks() {
    if (!groomed) return;
    shellTangents.clear();
    HairPattern pattern(Data, throat, face);
    pattern.p = std::move(patternNodes);
    if (!pattern.p.empty()) pattern.Finish(*this);
    ScalpShell(pattern);
    switch (face.hair) {
        case HairStyle::BuzzCut: StyleBuzzCut(); break;
        case HairStyle::Receding: StyleReceding(); break;
        case HairStyle::SidePart: StyleSidePart(); break;
        case HairStyle::Pixie: StylePixie(); break;
        case HairStyle::Bob: StyleBob(); break;
        case HairStyle::LongWaves: StyleLongWaves(); break;
        case HairStyle::CurlyShag: StyleCurlyShag(); break;
        case HairStyle::TightCoils: StyleTightCoils(); break;
        case HairStyle::TopBun: StyleTopBun(); break;
        case HairStyle::TwinBraids: StyleTwinBraids(); break;
        default: break;
    }
    LipColumns wall;
    const auto &nodes = human.p;
    int salt = face.hairRGB ^ (face.seed * 493);
    if (face.beard != BeardStyle::Shaved) {
        vector<bool> lips(nodes.size());
        for (auto &row : Human::Mouth)
            for (int i : row)
                lips[i] = true;
        for (auto [a, b, c] : panels)
            if (lips[a] || lips[b] || lips[c]) wall.Add({nodes[a], nodes[b], nodes[c]});
    }
    auto HeadPart = [](Binding w) {
        return w.boneIndex0 == int(J::Head) ? w.weight0 : w.boneIndex1 == int(J::Head) ? w.weight1 : 0;
    };
    if (!unseatedNormal.empty())
        for (int k : Data.ids)
            if (human.p[k].y <= 1.65f) unseatedNormal[k] = smooth[k];
    const auto &scalpNormal = hat && !unseatedNormal.empty() ? unseatedNormal : smooth;
    const bool seatClassicCap = hat && !unseatedNormal.empty();
    CapSkinOwner capSkin;
    if (seatClassicCap) {
        capSkin.grid = new CapSkinGrid();
        capSkin.grid->Build(nodes, panels, Data, face.sex);
    }
    size_t patch = 0;
    for (auto [f, count, scalp] : roots) {
        if (scalp && pattern.p.empty()) continue;
        int pair = scalp ? patternQuads[patch++] : 0;
        int seed = salt + f.a * 7351 + f.b * 239 + f.c * 71;
        for (int j = 0; j < count; j++) {
            seed += 47;
            float u = Grain(seed), v = Grain(seed + 1);
            if (u + v > 1) {
                u = 1 - u;
                v = 1 - v;
            }
            float w = 1 - u - v;
            auto p = nodes[f.a] * w + nodes[f.b] * u + nodes[f.c] * v;
            if (scalp) {
                auto n = (scalpNormal[f.a] * w + scalpNormal[f.b] * u + scalpNormal[f.c] * v).unit();
                // Evaluate every discrete decision in pattern space,
                // including temple clipping and atlas layer selection.
                // Only then carry the ribbon into the actual scalp frame.
                RebindRoot(pair, pattern, f, w, u, v, p, n, scalpNormal);
                const auto &q = pattern.p;
                const auto &g = pattern.normal;
                Vec root = q[f.a] * w + q[f.b] * u + q[f.c] * v;
                Vec guide = (g[f.a] * w + g[f.b] * u + g[f.c] * v).unit();
                size_t first = vertices.size();
                Scalp(root, guide, seed, hat);
                for (size_t i = first; i < vertices.size(); ++i) {
                    Vec offset = vertices[i] - root;
                    vertices[i] += (p - root) + (TurnLock(offset, guide, n) - offset);
                    anatomy[i] = Attr(n.x, n.y, n.z, anatomy[i].w);
                }
                if (seatClassicCap && vertices.size() > first && detail[first].z == 8)
                    SeatClassicCapLock(*capSkin.grid, pair, pattern, f, w, u, v, p, n, first);
            } else {
                auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
                int firstVertex = vertices.size(), firstIndex = triangles.size();
                Beard(p, n, seed,
                      w * HeadPart(nodeWeight[f.a]) + u * HeadPart(nodeWeight[f.b]) +
                          v * HeadPart(nodeWeight[f.c]));
                TrimWhisker(firstVertex, firstIndex, wall);
            }
        }
    }
    if (face.hair == HairStyle::Ponytail) Ponytail();
}
static Vec TailCentre(float t, float length, float wave, float phase) {
    return Vec(.019f * t * t + .012f * std::sin(7 * t + .73f * wave) * t,
               1.692f - length * t * (.29f + .71f * Smooth(0, .81f, t)),
               -.074f - .069f * (1 - std::exp(-2.51f * t)) - .024f * t +
                   .009f * std::sin(7 * t + 1.4f * phase) * t);
}

// Cross sections of a lock follow the bend from the tie to the hanging end.
// Use the same guide for its dense centre and the separated surface fibres.
struct TailSection {
    Vec centre, across;
    float radius;
    Vec Radial(float a) const { return right * std::cos(a) + across * std::sin(a); }
};

void TailLock(int group, int count, Binding binding) {
    constexpr int steps = 10, sides = 5;
    int seed = face.hairRGB + group * 137;
    float phase = Grain(seed), wave = Grain(seed + 1);
    float azimuth = group * 2.39996f;
    float distance = std::sqrt((group + .5f) / count);
    float length = .134f + .052f * wave;
    TailSection section[steps + 1];
    for (int j = 0; j <= steps; j++) {
        float t = float(j) / steps;
        float release = Smooth(.13f, .57f, t);
        float bend = .19f + 1.24f * Smooth(.11f, .64f, t);
        auto &s = section[j];
        s.across = Vec(0, std::cos(bend), -std::sin(bend));
        float spin = azimuth + .44f * std::sin(5 * t + wave) * release;
        float spread = .0086f + release * (.018f - .008f * t);
        s.centre = TailCentre(t, length, phase, wave) + s.Radial(spin) * (distance * spread);
        s.centre += release * (right * (.004f * std::sin(10 * t + azimuth) + (phase - .5f) * .016f * t) +
                               s.across * (.004f * std::sin(8 * t + 2 * azimuth) + (wave - .5f) * .019f * t));
        s.radius = (.0038f + release * (.0026f + .0019f * phase)) * (1 - .96f * Smooth(.41f, 1, t));
    }

    // A curved strand bundle has volume even when seen edge on. Adjacent
    // faces share radial lighting directions, including across the UV seam.
    auto base = Shade(Fibre, .86f + .48f * phase);
    for (int i = 0; i < sides; i++) {
        float a = azimuth + i * Tau / sides;
        float tile = Grain(seed + 2 + i) * .5f; // inner cores: Rows 0/1
        for (int j = 0; j <= steps; j++) {
            float t = float(j) / steps;
            auto &s = section[j];
            Vec n0 = s.Radial(a + .64f * t), n1 = s.Radial(a + .64f * t + Tau / sides);
            Vec q = s.centre + (n0 + n1) * (.5f * s.radius);
            Ribbon(q, (n1 - n0) * (.5f * s.radius), t, base, 8.125f, tile, binding, n0, true);
            anatomy.back() = Attr(n1.x, n1.y, n1.z, -(1 + t));
        }
    }
    // Surface fibres stay together at the tie, fan out and finish at
    // different heights. Longer, finer hairs break the silhouette.
    for (int i = 0; i < 12; i++) {
        float r = Grain(seed + 12 + i), w = Grain(seed + 24 + i);
        float a = i * Tau / 12 + azimuth;
        float extension = .003f + .029f * w;
        float breadth = .00032f + .00112f * r;
        // Outer tail feathers sample Rows 1/3 (sculpted + flyaway).
        float flySeed = (Grain(seed + 36 + i) < .5f ? .25f : .75f) + Grain(seed + 37 + i) * .24f;
        auto tint = Shade(base, .94f + .52f * w);
        for (int j = 0; j <= steps; j++) {
            float t = float(j) / steps;
            auto &s = section[j];
            float free = Smooth(.15f, .91f, t);
            auto outward = s.Radial(a + .64f * t + free * (.81f * r - .4f));
            float fly = .001f + .008f * (1 - r) + .003f * std::sin(9 * t + a);
            auto q = s.centre + outward * (s.radius + free * fly) - up * (extension * t * free);
            auto width = s.Radial(a + 1.57f + r * 1.18f + .79f * t);
            Ribbon(q, width * (breadth * (1 - .88f * t * t)), t, tint, 8, flySeed, binding, outward, true);
        }
    }
}

void Ponytail() {
    auto binding = Pair(J::Head, J::Head, 0);
    // Only the narrow elastic is solid. Everything below is a separate lock.
    constexpr int sides = 10;
    for (int i = 0; i < sides; i++) {
        float a = (i + .5f) * (Tau / sides);
        auto tint = Shade(Fibre, .43f + .26f * Grain(i + 3));
        for (int j = 0; j <= 3; j++) {
            float t = .092f + j * .021f;
            float radius = j == 1 || j == 2 ? .0134f : .0122f;
            auto cross = Vec(0, std::cos(t * 1.54f), -std::sin(t * 1.54f));
            auto axis = right * std::cos(a) + cross * std::sin(a);
            auto edge = cross * std::cos(a) - right * std::sin(a);
            auto q = TailCentre(t, .166f, .5f, .54f);
            Ribbon(q + axis * (radius * .957f), edge * (radius * .318f), j / 3.f, tint, 8.25f, Grain(41 + i) * .25f,
                   binding, axis, true);
        }
    }
    constexpr int locks = 12;
    for (int i = 0; i < locks; i++) TailLock(i, locks, binding);
}

// A stereographic chart covers the crown and both temples without seams.
// At each sample store the distance to the fitted scalp and the pigment
// underneath the locks. This scratch data lives only during WLF_Groom.
struct ScalpChart {
    static constexpr int Scale = 48, Side = 2 * Scale + 1;
    static constexpr Vec Centre{0, 1.665f, -.012f};
    struct Sample {
        float radius = 0;
        Pixel tint{Color{}};
    };
    vector<Sample> grid = vector<Sample>(Side * Side);
    const FaceSpec &f;

    static Vec Project(Vec p) {
        float d = p.length() + p.y;
        return {p.x / d, p.z / d, 0};
    }
    static Color Pigment(const Tailor &m, int i) {
        Color c = m.colors[i];
        c.a = -m.shape[i].z;
        return c;
    }
    void Raster(const Tailor &m, int ia, int ib, int ic) {
        Vec a = m.vertices[ia] - Centre, b = m.vertices[ib] - Centre, c = m.vertices[ic] - Centre;
        if (a.y < 0 || b.y < 0 || c.y < 0) return;
        Vec p = Project(a) * Scale, q = Project(b) * Scale, r = Project(c) * Scale;
        Vec lo = Min(p, Min(q, r)), hi = Max(p, Max(q, r));
        int x0 = std::max(-Scale, int(std::ceil(lo.x))), x1 = std::min(Scale, int(std::floor(hi.x)));
        int y0 = std::max(-Scale, int(std::ceil(lo.y))), y1 = std::min(Scale, int(std::floor(hi.y)));
        if (x0 > x1 || y0 > y1) return;
        Vec u = q - p, v = r - p;
        float det = u.x * v.y - u.y * v.x;
        if (std::abs(det) < 1.e-7f) return;
        Vec n = Cross(b - a, c - a);
        float plane = Dot(n, a);
        Color ca = Pigment(m, ia), cb = Pigment(m, ib), cc = Pigment(m, ic);
        for (int y = y0; y <= y1; ++y)
            for (int x = x0; x <= x1; ++x) {
                float s = ((x - p.x) * v.y - (y - p.y) * v.x) / det;
                float t = ((y - p.y) * u.x - (x - p.x) * u.y) / det;
                if (s < -.0001f || t < -.0001f || s + t > 1.0001f) continue;
                // Intersect a ray with the triangle plane. Linear interpolation
                // of radius would round off the facets on a sloping forehead.
                float d = x * x + y * y;
                float distance = plane * (Scale * Scale + d) /
                    (2 * Scale * (n.x * x + n.z * y) + n.y * (Scale * Scale - d));
                Sample &sample = grid[(y + Scale) * Side + x + Scale];
                if (!(distance > sample.radius && distance < .20f)) continue;
                auto mix = [=](float l, float j, float k) { return l + s * (j - l) + t * (k - l); };
                sample.radius = distance;
                sample.tint = Color{mix(ca.r, cb.r, cc.r), mix(ca.g, cb.g, cc.g),
                                    mix(ca.b, cb.b, cc.b), mix(ca.a, cb.a, cc.a)};
            }
    }
    float Radius(Vec uv, Color *tint = nullptr) const {
        float x = Scale * (1 + uv.x), y = Scale * (1 + uv.y);
        if (!(x >= 0 && y >= 0 && x < Side - 1 && y < Side - 1)) return 0;
        const Sample *p = grid.data() + int(y) * Side + int(x);
        float a = p[0].radius, b = p[1].radius, c = p[Side].radius, d = p[Side + 1].radius;
        if (!a || !b || !c || !d) return 0;
        x -= int(x);
        y -= int(y);
        if (tint) *tint = Lerp(Lerp(Color(p[0].tint), Color(p[1].tint), x),
                              Lerp(Color(p[Side].tint), Color(p[Side + 1].tint), x), y);
        return (1 - y) * (a + x * (b - a)) + y * (c + x * (d - c));
    }
    float Shift(Vec uv) const {
        // Spread the bend across more locks for the widest, shortest coils.
        bool coils = f.hair == HairStyle::TightCoils;
        float temples = Smooth(.095f, coils ? .32f : .255f, std::abs(uv.x));
        return Lerp(.080f * f.hairline, .095f * f.templeRecession, temples)
             * Smooth(.035f, .34f, uv.y) * Smooth(.64f, coils ? .22f : .36f, uv.length2());
    }
    void TransferRoots(Tailor &m, int i) const {
        Vec p = m.vertices[i] - Centre;
        if (p.y <= 0 || p.z <= 0) return;
        Vec uv = Project(p), from = uv;
        if (!Shift(uv)) return;
        // Sample the undercoat through the inverse warp. Apply only the
        // difference so a tiny slider move preserves the original detail.
        for (int j = 0; j < 5; ++j) from.y = uv.y + Shift(from);
        Color a, b;
        if (!Radius(uv, &a) || !Radius(from, &b) || (!a.a && !b.a)) return;
        Color c = m.colors[i];
        m.colors[i] = Color{c.r + (b.r - a.r), c.g + (b.g - a.g), c.b + (b.b - a.b), c.a};
        m.shape[i].z = -Clamp01(-m.shape[i].z + b.a - a.a);
    }
    void Shape(Vec &point, Attr detail, float guide) const {
        Vec p = point - Centre;
        if (p.y <= 0) return;
        float r = p.length();
        Vec uv{p.x / (r + p.y), p.z / (r + p.y), 0};
        float d = uv.length2();
        if (d >= .64f) return;
        // Lift free lengths in proportion to clearance. Fixed roots and
        // the shell stay seated. A loose strip starts at the tie.
        float shift = Shift(uv);
        bool fixed = detail.z == 8.35f || (detail.y == 0 && guide >= 0);
        float lift = fixed ? 0 : f.hairVolume * Smooth(.40f, .07f, d) * Smooth(-.38f, -.08f, uv.y);
        if (!shift && !lift) return;
        float scalp = Radius(uv);
        if (!scalp) return;
        float distance = r - scalp;
        float rise = lift * (lift > 0 ? 1.35f : .55f) * Clamp(distance - .0007f, 0, .020f);
        if (f.hair == HairStyle::SidePart && lift > 0) {
            // Arch the long bank across the front without lifting the part.
            float bank = Smooth(-.19f, -.055f, uv.x) * Smooth(.28f, .11f, uv.x)
                       * Smooth(-.08f, .17f, uv.y) * Smooth(.55f, .37f, uv.y);
            rise += .011f * f.hairVolume * bank * Smooth(.00025f, .0075f, distance);
        }
        if (shift) {
            uv.y -= shift;
            scalp = Radius(uv);
            if (!scalp) return;
        }
        float q = uv.length2();
        point = Centre + Vec(2 * uv.x, 1 - q, 2 * uv.y) * ((scalp + distance + rise) / (1 + q));
    }
};

void FitLocks() {
    if (hat || !groomed || (!face.hairline && !face.templeRecession && !face.hairVolume)) return;
    ScalpChart chart{.f = face};
    for (int i = 0; i < skinIndices; i += 3)
        chart.Raster(*this, triangles[i], triangles[i + 1], triangles[i + 2]);
    if (face.hairline || face.templeRecession)
        for (int i = 0; i < skinCount; ++i) chart.TransferRoots(*this, i);
    for (size_t i = skinCount; i < vertices.size(); ++i)
        if (detail[i].z >= 8 && detail[i].z <= 8.35f)
            chart.Shape(vertices[i], detail[i], anatomy[i].w);
}
