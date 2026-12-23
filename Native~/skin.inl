// Split concave quads along their inner diagonal. For a nearly
// planar quad keep the larger of the two smallest projected areas.
static bool SecondDiagonal(Vec a, Vec b, Vec c, Vec e) {
    auto axis = Cross(c - a, e - b);
    float ac = Dot(Cross(b - a, c - a), axis);
    float be = Dot(Cross(b - a, e - a), axis);
    float half = .5f * axis.length2();
    return std::abs(be - half) < std::abs(ac - half);
}

// Sample follicles against a consistent collar. JoinNeck replaces
// this temporary surface after the shape controls move the jaw.
void FitThroat() {
    auto &p = human.p;
    for (int i : Data.ids)
        nodeWeight[i] = Pair(J::Head, J::Head, 0);
    for (int j = 0; j < 52; j++) {
        int k = Border[(j + 26) % 52];
        float a = Tau * j / 52, s = std::sin(a);
        float x = .0605f * std::cos(a);
        float tendon = .0028f * Bell(std::abs(x) - .037f, .013f) * Smooth(.14f, .54f, s);
        p[k] = Vec(x, 1.555f - .003f * s, .063f * s + .0005f + tendon);
        nodeWeight[k] = Pair(J::Neck, J::Head, 0);
    }
    for (int pass = 0; pass < 18; pass++)
        for (int i = 0; i < throat.points.size(); i++) {
            Vec sum = Vec{};
            for (int k : throat.neighbours[throat.points[i]])
                sum += p[k];
            p[throat.points[i]] = sum / throat.neighbours[throat.points[i]].size();
        }
    for (int k : throat.points) {
        float t = throat.coordinate[k];
        float lift = 4 * t * (1 - t) * Smooth(.012f, .056f, p[k].z);
        p[k] += Vec(0, .0056f, -.0022f) * lift;
        nodeWeight[k] = Pair(J::Neck, J::Head, Smooth(0, 1, t));
    }
}

// The only free nodes are the HM08 rows between the body and the
// mandibular / occipital crest. A harmonic solve respects the irregular
// valence at the angle of the jaw. The submental shelf returns towards
// the hyoid rather than running down to the neck as a straight chamfer.
void JoinNeck(const Vec *neck, const Binding *binding) {
    auto &p = human.p;
    auto &t = throat;
    vector<float> follow(p.size());
    for (int k : Throat::crest) follow[k] = 1;
    for (int j = 0; j < 52; j++) {
        int k = Border[(j + 26) % 52];
        p[k] = neck[j];
        nodeWeight[k] = binding[j];
        follow[k] = binding[j].boneIndex0 == int(J::Head) ? binding[j].weight0 : binding[j].weight1;
    }
    for (int pass = 0; pass < 48; ++pass) {
        for (int k : t.points) {
            Vec sum;
            float weight = 0;
            for (int n : t.neighbours[k]) {
                sum += p[n];
                weight += follow[n];
            }
            float inv = 1.f / t.neighbours[k].size();
            p[k] = sum * inv;
            follow[k] = weight * inv;
        }
    }
    // Match the soft fold to the width and reach of the edited jaw.
    float shelfWidth = Clamp((p[7695].x - p[1001].x) * .34f, .029f, .040f);
    float shelfFront = Clamp(p[780].z * .82f, .052f, .072f);
    for (int k : t.points) {
        float u = t.coordinate[k], bell = 4 * u * (1 - u);
        float front = Smooth(.005f, .054f, p[k].z);
        float lean = 1 - .56f * Smooth(24, 36, face.bmi);
        p[k].y += bell * front * (.0022f + .0021f * lean);
        p[k].z -= bell * (front * .0036f * lean + Smooth(-.025f, -.062f, p[k].z) * .0005f);
        // Round the insertion below the mastoid. Ease into the rigid
        // occiput with zero weight slope, so twisting does not pull a
        // corner out of the last fixed row behind the ear.
        float rear = Smooth(.007f, -.036f, p[k].z);
        float pad = Smooth(.004f, .021f, std::abs(p[k].x)) * rear * bell * u;
        float side = Smooth(.025f, .043f, std::abs(p[k].x)) * Bell(p[k].z - .004f, .033f);
        p[k].x += Sign(p[k].x) * (.0024f * pad + .0021f * side * bell);
        p[k].z -= .0016f * pad;
        if (face.submentalFullness != 0) {
            // Spread the movement over both sides of the underside.
            // The projected edge can lie well off centre on a broad chin.
            float shelf = bell * Smooth(.013f, .80f * shelfFront, p[k].z) *
                          Bell(p[k].x, 1.30f * shelfWidth);
            p[k] += Vec(0, -.0068f, .0040f) * (shelf * face.submentalFullness);
        }
        nodeWeight[k] = Pair(J::Neck, J::Head, Lerp(follow[k], 1.f, rear * u * u));
    }
}

void EachPanel(auto emit) const {
    const auto &p = human.p;
    const auto &quad = Data.quads;
    for (int i : throat.panels) {
        int a = quad[i], b = quad[i + 1], c = quad[i + 2], d = quad[i + 3];

        if (SecondDiagonal(p[a], p[b], p[c], p[d])) {
            emit(i, i + 1, i + 3);
            emit(i + 1, i + 2, i + 3);
        } else {
            emit(i, i + 1, i + 2);
            emit(i, i + 2, i + 3);
        }
    }
}

// Store material charts and topology separately. Normals are
// accumulated in HM08 space before the split into UV islands.
void CutFace(const Vec *neck, const Binding *binding, const Vec *neckNormals, float registration) {
    auto &p = human.p;
    const auto &data = Data;
    before = p;
    FitThroat();
    const auto &quad = data.quads;
    // Sample on the neutral surface. Roots follow the edited skin.
    if (groomed) PlanRoots();
    Features();
    FairContours();
    PolishExpression();
    PressLips();
    if (hat) CapSeat();
    JoinNeck(neck, binding);
    // Both halves use the common dermis on the shared row. Introduce
    // the mapped facial detail continuously across the jaw.
    const float ringDepth = std::abs(registration - 1) < .002f ? 1.f : registration;
    auto skinMix = [&](int k) {
        if (throat.boundary[k]) return 0.f;
        Vec q = p[k];
        float d = q.y - 1.555f + .003f * (q.z - .0005f) / (.063f * ringDepth);
        float mask = Smooth(.001f, .035f, d + .82f * Max(0, q.z - .067f));
        return mask * Smooth(0, .85f, throat.coordinate[k]);
    };
    for (int k : data.ids) {
        float mask = skinMix(k);
        Vec root = p[k];
        if (!foreheadShift.empty()) root.x -= foreheadShift[k];
        auto c = Lerp(SkinTint, Complexion(p[k], root, skin[k].undercoat), std::sqrt(mask));
        if (groomed && !throat.boundary[k]) c = Lerp(c, Shade(Fibre, .58f), data.margin[k] / 320.f);
        // Alpha of a skin vertex is its surface moisture (LidMargins).
        c.a = SkinTint.a;
        if (face.lipTint != 0) {
            // Measure the roll from the edited contact and the corner on
            // this side. Feather into the philtrum and the chin crease.
            Vec centre = p[468], q = p[k];
            Vec corner = p[q.x < centre.x ? 379 : 7139];
            float span = std::abs(q.x - centre.x) / Max(.012f, std::abs(corner.x - centre.x));
            float seam = Lerp(centre.y, corner.y, Smooth(.35f, 1, span));
            float h = q.y - seam;
            float roll = Smooth(.96f, .64f, span) * Smooth(.073f, .094f, q.z) *
                         Smooth(-.012f, -.006f, h) * Smooth(.008f, .003f, h);
            float tint = face.lipTint * roll;
            c.r += .066f * tint;
            c.g -= .090f * tint;
            c.b -= .021f * tint;
        }
        skin[k].pigment = c;
    }
    LidMargins();
    if (groomed) LidLines();
    auto Corner = [&](int c) {
        int u = data.corners[c];
        if (map[u] != 0) return map[u] - 1;
        int k = quad[c], index = vertices.size();
        map[u] = index + 1;
        auto pt = p[k];
        auto w = nodeWeight[k];
        float mask = skinMix(k);
        float light = data.visibility[k] / 255.f;
        // The concha, scapha and the groove behind the helix are deep
        // folds of cartilage. Darken their ambient light so the curl of
        // the rim reads in relief instead of as a flat pale disc.
        float pinna = Smooth(.061f, .071f, std::abs(pt.x)) * Bell(pt.y - 1.645f, .045f) * Bell(pt.z + .004f, .03f);
        light = Lerp(light, light * light * light, .45f * pinna);
        if (pt.y > 1.636f && pt.y < 1.705f && pt.z > .054f) {
            float hollow = Bell(std::abs(pt.x) - .019f, .016f) * Bell(pt.y - 1.669f, .014f);
            light = Lerp(light, 1, .58f * hollow);
        }
        if (k >= 381 && k <= 398 || k >= 7141 && k <= 7158)
            light *= .31f;
        else if (k >= 344 && k <= 354 || k >= 7105 && k <= 7115 || k == 366 || k == 7126)
            light *= .68f;
        vertices.push_back(pt);
        weights.push_back(w);
        colors.push_back(skin[k].pigment);
        shape.emplace_back(0, 0, -skin[k].undercoat);
        sources.push_back(k);

        // The texture atlas copies the main island and rotates both small charts
        // into a strip to its right. Use texel edges in bottom-left UV space.
        float x = data.uv[2 * u] * (2048.f / 65535), y = data.uv[2 * u + 1] * (2048.f / 65535);
        if (x >= 1280)
            x -= 1280;
        else if (x < 512) {
            float old = x;
            x = 768 + (y - 1104);
            y = 336 - old;
        } else {
            float old = x;
            x = 768 + (y - 1824);
            y = 512 + 1024 - old;
        }
        detail.push_back(Attr(x / 1024, y / 1728, 5, mask));
        anatomy.push_back(Attr(pt.x, pt.y, pt.z, light));
        return index;
    };
    // Features and FairContours borrow this buffer for displacements.
    // Rebuild area normals from the final skin alone.
    for (int k : data.ids) smooth[k] = Vec{};
    auto Panel = [&](int i, int j, int k) {
        int a = quad[i], b = quad[j], c = quad[k];
        panels.push_back({a, b, c});
        auto normal = Cross(p[b] - p[a], p[c] - p[a]);
        smooth[a] += normal;
        smooth[b] += normal;
        smooth[c] += normal;
        triangles.push_back(Corner(i));
        triangles.push_back(Corner(j));
        triangles.push_back(Corner(k));
    };
    EachPanel(Panel);
    for (int k : data.ids) {
        auto sum = smooth[k];
        smooth[k] = sum / Max(1e-15f, sum.length());
    }
    // Normals are shared in source space, including both UV copies at 858.
    for (int j = 0; j < 52; j++) smooth[Border[(j + 26) % 52]] = neckNormals[j];
    // Filter the tangent field inside the low-valence collar only.
    // The prescribed boundary and all face landmarks remain fixed.
    for (int pass = 0; pass < 3; ++pass) {
        for (int k : throat.points) {
            Vec n;
            for (int adj : throat.neighbours[k]) n += smooth[adj];
            float blend = .66f * Smooth(.98f, .24f, throat.coordinate[k]);
            smooth[k] = (smooth[k] * (1 - blend) + n.unit() * blend).unit();
        }
    }
    skinCount = vertices.size();
    skinIndices = triangles.size();
}
// Seen from the front the lash roots, the margin and its shadow form one
// dark line along the upper lid. The supratarsal crease above it is a
// shaded fold, and the lower margin only darkens slightly. Darken toward
// a near-black lash pigment rather than the scalp colour (red hair still
// has brown-black lashes).
void LidLines() {
    auto lash = Lerp(Shade(Fibre, .42f), Dye(0x22170f, 0), .62f);
    for (int side = -1; side <= 1; side += 2)
        for (int j = 1; j < 28; j++) {
            if (j == 14) continue;
            bool upper = j < 14;
            int col = upper ? j : 28 - j;
            float span = Smooth(0, 2.5f, col) * Smooth(14, 11.5f, col);
            // Heavier toward the outer corner where the lashes are longest.
            float outer = Smooth(3, 11, col);
            auto Darken = [&](int row, float amount, Color to) {
                int k = Data.Lid(side, j, row);
                auto &c = skin[k].pigment;
                float a = c.a;
                c = Lerp(c, to, amount * (1 + .78f * face.lashWeight));
                c.a = a;
            };
            if (upper) {
                // The lashes themselves carry most of the line; the roots
                // and their shadow only tint the margin.
                Darken(3, (.18f + .08f * outer) * span, lash);
                Darken(4, (.12f + .06f * outer) * span, lash);
                Darken(5, .04f * span, lash);
                // Crease: a warm, slightly darker fold of thin lid skin.
                auto fold = Shade(skin[Data.Lid(side, j, 7)].pigment, .84f);
                fold.r *= 1.02f;
                Darken(7, .36f * span, fold);
                Darken(6, .14f * span, fold);
                Darken(8, .12f * span, fold);
            } else {
                Darken(4, .04f * span, lash);
            }
        }
}

// Between the lash roots and the globe the lower margin is a moist,
// hairless slope of paler, pinker skin about a millimetre high (lid rows
// 2-3, continuing into the conjunctiva on rows 0-1). Seen from the front
// it is what gives the lid a visible thickness. Alpha carries the moisture
// to the shader; every other skin vertex keeps the constant of SkinTint.
void LidMargins() {
    for (int side = -1; side <= 1; side += 2)
        for (int j = 15; j < 28; j++) {
            int col = 28 - j;
            float span = Smooth(0, 2.5f, col) * Smooth(14, 11.5f, col);
            auto Moisten = [&](int row, float amount, float wet) {
                auto &c = skin[Data.Lid(side, j, row)].pigment;
                Color rim{Min(1.f, c.r * 1.00f + .012f), c.g * .91f + .005f, c.b * .92f + .008f, c.a};
                c = Lerp(c, rim, amount * span);
                c.a = SkinTint.a - (7 / 255.f) * wet * span;
            };
            Moisten(0, .55f, .45f);
            Moisten(1, .50f, .45f);
            Moisten(2, .25f, .28f);
            Moisten(3, .05f, .08f);
        }
}

// The skin tone follows the edited surface p. The undercoat is sampled at
// root, where the same node lies without the forehead widening.
Color Complexion(Vec p, Vec root, float &undercoat) {
    float x = std::abs(p.x), y = p.y - 1.58f;
    float front = Smooth(.03f, .08f, p.z);
    // Follow the individual orbits and alar base. Both can move
    // several millimetres with length, age and eye tilt.
    int sideId = p.x < 0 ? -1 : 1;
    Vec socket = (human.p[Data.Lid(sideId, 7, 3)] + human.p[Data.Lid(sideId, 21, 3)]) * .5f;
    auto wing = human.p[sideId < 0 ? 288 : 7057];
    float dx = x - std::abs(socket.x), dy = p.y - socket.y;
    float eye = Bell(dx, .020f) * Bell(dy, .010f) * front;
    float lower = Bell(dx + .004f, .017f) * Bell(dy + .009f, .006f) * front;
    float cheek = Bell(dx - .008f, .022f) * Bell(dy + .023f - .27f * dx, .016f) * front;
    float ear = Smooth(.054f, .073f, x) * Bell(y - .073f, .038f) * Bell(p.z, .024f);
    float tip = Bell(x, .012f) * Bell(p.y - wing.y - .006f, .017f) * Smooth(.099f, .117f, p.z);
    float nose = .45f * tip + .35f * Bell(x - std::abs(wing.x), .007f) * Bell(p.y - wing.y, .009f) *
                            Smooth(.088f, .105f, p.z);
    // Capillary zones: cheeks, nose and the thin ear cartilage are
    // visibly redder than the forehead and the jaw.
    float darkCheek = .72f + .28f * Smooth(.48f, .78f, SkinTint.r);
    float flush = (.038f - .008f * face.sex) * darkCheek * cheek + .065f * ear + .012f * nose;
    // No artificial sun/blush patches: skin stays even.
    float moustache = 0;
    float beard = groomed && face.beard != BeardStyle::Shaved ? Whiskers(p, moustache) : 0;
    // Short, subcutaneous whiskers absorb more long-wave light
    // than the exposed fibres. The blue-grey shadow fades with the
    // same follicle field as the beard, including around the lips.
    float tint = face.beard == BeardStyle::Stubble ? .28f : .89f;
    float coverage = Smooth(.035f, .95f, beard) * (1 - .21f * moustache);
    float shadow = .58f * coverage * (1 - face.sex) * (1 - .65f * Fibre.r);
    auto c = Lerp(SkinTint, Shade(Fibre, .72f), tint * coverage);
    c.r *= 1 + flush * .26f - .036f * eye - .008f * lower - .235f * shadow;
    c.g *= 1 - flush * .22f - .044f * eye - .010f * lower - .079f * shadow;
    c.b *= 1 - flush * .12f - .036f * eye - .008f * lower + .098f * shadow;
    // Broader cheek planes catch more fill on the protected base.
    // Keep their value below the highlight without tinting the neck.
    c = Shade(c, 1 - (.065f + .016f * face.sex) * cheek);
    float bridge = Bell(x, .014f) * Bell(p.y - wing.y - .014f, .023f) * Smooth(.085f, .106f, p.z);
    c.r *= 1 - .028f * bridge;
    c.b *= 1 + .012f * bridge + .008f * cheek;
    undercoat = 0;
    if (!groomed) return c;
    p = root;
    float temple = Smooth(.041f, .064f, std::abs(p.x)) * Smooth(-.032f, .014f, p.z);
    // Use the same signed distance for the down, its tint, and the
    // first row of locks. Leave some visible skin between those roots.
    float line = Hairline(p), sideburn = TempleFade(p);
    undercoat = Max(Smooth(-.003f, .010f, line), .47f * sideburn);
    // Scalp shows through a thinning margin: tint it in two steps, a
    // light veil over the first 8 mm and full density only well inside.
    float roots = .40f * Smooth(-.0025f - .003f * temple, .007f + .004f * temple, line) +
                  .60f * Smooth(.008f + .004f * temple, .024f + .006f * temple, line);
    c = Lerp(c, Shade(Fibre, 1.18f), .43f * sideburn);
    float rootShade = .74f + .041f * std::sin(307 * p.x + 141 * p.z + 247 * p.y);
    c = Lerp(c, Shade(Fibre, rootShade), roots);
    c.a = .24f;
    return c;
}
