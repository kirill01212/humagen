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
    bool shortCut = face.hair == HairStyle::Crop, swept = face.hair == HairStyle::Quiff;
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

void ScalpShell() {
    // Layer 0 undercoat: a thin hair-volume shell over the hair-bearing
    // scalp. It only hides bald-skin gaps between the sparse macro-cards;
    // at 1.0-2.4 mm it never forms the silhouette (no helmet on the quiff
    // or curls). Alpha feathers inside the hairline, dark Shade(Fibre)
    // pigment, flow-aligned tangents for the Kajiya-Kay response.
    if (hat) return;
    const auto &nodes = human.p;
    vector<int> shellMap(nodes.size(), -1);
    auto bindHead = Pair(J::Head, J::Head, 0);
    bool curls = face.hair == HairStyle::Curls, shortCut = face.hair == HairStyle::Crop;
    bool quiff = face.hair == HairStyle::Quiff, pony = face.hair == HairStyle::Ponytail;
    auto EmitShellVert = [&](int nodeIdx) -> int {
        if (shellMap[nodeIdx] >= 0) return shellMap[nodeIdx];
        Vec p = nodes[nodeIdx];
        Vec n = smooth[nodeIdx];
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
        Vec q = p + n * offset;
        auto tint = Shade(Fibre, curls ? .66f + .16f * crown : .58f + .14f * crown);
        tint.a = Smooth(.005f, .024f, line);
        float u = std::atan2(p.x, p.z) * (3.2f / Tau) + 0.5f;
        float v = (p.y - 1.56f) * 4.5f;
        int idx = vertices.size();
        vertices.push_back(q);
        weights.push_back(bindHead);
        colors.push_back(Pixel(tint));
        detail.push_back(Attr(u - std::floor(u), Clamp01(v - std::floor(v)), 8.35f, 0.f));
        anatomy.push_back(Attr(n.x, n.y, n.z, 1.5f));
        shellTangents.push_back({idx, flow});
        shellMap[nodeIdx] = idx;
        return idx;
    };
    for (auto [a, b, c] : panels) {
        Vec mid = (nodes[a] + nodes[b] + nodes[c]) / 3.f;
        if (Hairline(mid) < .003f) continue;
        if (mid.y < 1.686f && std::abs(mid.x) > .067f && mid.z > -.022f) continue;
        int ia = EmitShellVert(a), ib = EmitShellVert(b), ic = EmitShellVert(c);
        triangles.push_back(ia);
        triangles.push_back(ib);
        triangles.push_back(ic);
    }
}

void PlanRoots() {
    roots.reserve(2048);
    const auto &nodes = human.p;
    const auto &quad = Data.quads;
    float density = hat ? 57000 : face.hair == HairStyle::Curls ? 208000 : 305000;
    EachPanel([&](int i, int j, int k) {
        Panel f{quad[i], quad[j], quad[k]};
        auto a = nodes[f.a], b = nodes[f.b], c = nodes[f.c];
        float lip;
        auto mid = (a + b + c) / 3;
        if (hat && mid.y > 1.73f) return;
        bool side = TempleFade(mid) > .03f;
        float line = Hairline(mid);
        bool scalp = line > -.018f || side;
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
    });
}

void BuildLocks() {
    if (!groomed) return;
    shellTangents.clear();
    ScalpShell();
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
    for (auto [f, count, scalp] : roots) {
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
            auto n = (smooth[f.a] * w + smooth[f.b] * u + smooth[f.c] * v).unit();
            if (scalp)
                Scalp(p, n, seed, hat);
            else {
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
