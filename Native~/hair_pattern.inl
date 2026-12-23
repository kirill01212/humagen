// Registration surface for Crop, Quiff, Curls and Ponytail.
//
// The 1.3.0 pattern is procedural. A change of even one ULP in a
// sample can change the triangle diagonal, seed, or number of layers.
// Keep the historical HM08 calibration independent of the live face.
// The frame of the temples is measured from the original eye and lip
// centres. The nape also depends on the fitted collar below the crest.
// Derived from Humagen 1.3.0, human.hpp, planes.inl and
// skin.inl. Positions here are local scratch data, never rendered.
struct HairPattern {
    const Source &Data;
    const Throat &throat;
    const FaceSpec &face;
    vector<Vec> p, normal;
    vector<Panel> panels;

    static float Lobe(float d, float width) { return Human::Lobe(d, width); }

    HairPattern(const Source &data, const Throat &t, const FaceSpec &spec)
        : Data(data), throat(t), face(spec) {}

    void Prepare() {
        p.resize(Data.male.size());
        const auto &f = face;
        float axes[32];
        std::memcpy(axes, &f.jaw, 28 * sizeof(float));
        axes[28] = f.age;
        axes[29] = f.square;
        axes[30] = f.rectangular;
        axes[31] = f.diamond;
        float sex = f.sex, bmi = f.bmi, mass = (bmi - 24) / (bmi < 24 ? 7 : 12);
        // Blend relative to the corresponding HM08 neutral in source
        // units. Keep the rig and the size of the body fixed.
        for (int j = 0; j < Data.ids.size(); j++) {
            int i = Data.ids[j];
            Vec a = Data.male[i], b = Data.female[i];
            auto Weighted = [&](int axis, int slot) {
                const auto &x = Data.bases[axis];
                const auto &y = Data.bases[axis + 1];
                int k = slot * 3;
                return Vec(x[k] * f.african + y[k] * f.eastAsian, x[k + 1] * f.african + y[k + 1] * f.eastAsian,
                           x[k + 2] * f.african + y[k + 2] * f.eastAsian) *
                       .0001f;
            };
            // The internal returns meet on a submillimetre arc.
            // Carry the cheek displacement through the commissure as
            // one translation to preserve the gaps between its six rows.
            auto local = (a - Vec(0, 9.3003f, .51f)) * .101f;
            float corner = Lobe(std::abs(local.x) - .022f, .015f) * Lobe(local.y + .182f, .016f) *
                           Lobe(local.z - .095f, .021f);
            auto Delta = [&](int axis) {
                auto outer = Weighted(axis, j);
                if (corner <= 0) return outer;
                int anchorIndex =
                    std::lower_bound(Data.ids.begin(), Data.ids.end(), a.x < 0 ? 430 : 7190) - Data.ids.begin();
                auto anchor = Weighted(axis, anchorIndex);
                return Lerp(outer, anchor, corner);
            };
            a = (a + Delta(0) - Vec(0, 9.3003f, .51f)) * .101f;
            b = (b + Delta(2) - Vec(0, 7.8643f, .42f)) * .107f;
            p[i] = Lerp(a, b, sex) + up * 1.78f;
        }
        for (int k = 0; k < 2; k++) {
            float w = (k == 0 ? 1 - sex : sex) * std::abs(mass) * .61f * .00001f;
            if (w == 0) continue;
            const auto &delta = Data.macro[4 * k + (mass > 0 ? 3 : 2)];
            for (int i : Data.ids) {
                int j = 3 * i;
                p[i] += Vec(delta[j], delta[j + 1], delta[j + 2]) * w;
            }
        }
        for (int k = 0; k < 32; k++) {
            float value = axes[k];
            // Continuous compression at the ends. Keep the slope positive
            // even at +/-1, unlike a clamp on the original morph target.
            float scale = .90f;
            switch (k) {
            case 1:
                scale = .36f;
                break;
            case 12:
            case 15:
            case 25:
                scale = .41f;
                break;
            case 13:
            case 14:
            case 16:
            case 26:
            case 27:
                scale = .68f;
                break;
            case 19:
            case 20:
            case 21:
            case 29:
            case 30:
            case 31:
                scale = .58f;
                break;
            }
            float u = std::abs(value);
            // HM08's lip-volume decrease collapses the vermilion to a line
            // well before -1. Ease the thin end; keep the full range positive.
            if (k == 8 && value < 0) u *= .55f;
            auto Weight = [scale](float t) { return t * scale / (scale + (1 - scale) * t) * .0000104f; };
            float w = Weight(u);
            if (w == 0) continue;
            // At the small end of the ear target the back of the helix
            // can pass through the concha. Keep the full height excursion
            // and ease the contraction across the folded cartilage only.
            float radial = w;
            if (k == 9 && value < -.5f) {
                float excess = u - .5f;
                radial = Weight(.5f + excess / (1 + 6 * excess));
            }
            const auto &delta = Data.feature[k < Human::Paired ? 2 * k + (value > 0 ? 1 : 0) : Human::Paired + k];
            for (int i = 0; i < delta.size(); i += 4)
                p[delta[i]] += Vec(delta[i + 1] * radial, delta[i + 2] * w, delta[i + 3] * radial);
        }
        // HM08's female maxweight target has zero head support. Carry
        // the bilateral cheek and jaw pads independently of head-fat,
        // so a BMI change remains visible even on a pure female base.
        for (int i : Data.ids) {
            auto &v = p[i];
            float x = std::abs(v.x);
            float cheek = Lobe(x - .049f, .027f) * Lobe(v.y - 1.619f, .045f) * Lobe(v.z - .062f, .047f);
            float jaw = Lobe(x - .046f, .027f) * Lobe(v.y - 1.585f, .026f) * Lobe(v.z - .043f, .043f);
            float fullness = mass * (.63f + .37f * sex);
            v.x += Sign(v.x) * fullness * (.00235f * cheek + .00185f * jaw);
            v.y -= fullness * (.00061f * cheek + .00121f * jaw);
            v.z += fullness * (.0012f * cheek + .00058f * jaw);
        }
        Sculpt(f, sex);
        Mandible(f, sex);
        FairContour();
        AlarFold();
        LipContact();
        Helix(f);
        FrameLandmarks(f);
        for (int k : Data.ids) {
            float low = Smooth(1.603f, 1.548f, p[k].y);
            p[k].y += .0055f * low * Smooth(.018f, .065f, p[k].z);
        }
        // The lower margin wraps below the occiput, so its triangle
        // normals depend on the transition across the neck boundary.
        Relax(4, [](Vec q) {
            float x = std::abs(q.x);
            if (x < .030f || q.y > 1.615f || q.y < 1.55f || q.z < .006f || q.z > .075f) return 0.f;
            float t = Smooth(.030f, .051f, x) * Smooth(.006f, .027f, q.z) * Smooth(.075f, .048f, q.z) *
                      Smooth(1.615f, 1.595f, q.y) * Smooth(1.550f, 1.575f, q.y);
            return .63f * t;
        });
        Collar();
        Relax(5, [](Vec v) { return Smooth(1.58f, 1.563f, v.y) * Smooth(.038f, .067f, v.z) * .63f; });
        Planes();
    }
    // The head is built in metres. Keep the sparse cheek and chin
    // transitions continuous without drawing the dense lip or eyelid
    // loops into the surrounding skin.
    static float ContourWeight(Vec q) {
        float x = std::abs(q.x);
        float cheek = Smooth(.025f, .046f, x) * Smooth(1.663f, 1.643f, q.y);
        float chin = Smooth(1.592f, 1.576f, q.y);
        float face = Smooth(.003f, .032f, q.z);
        float jaw = Smooth(1.54f, 1.555f, q.y);
        float brow = Smooth(1.675f, 1.690f, q.y) * Smooth(1.726f, 1.697f, q.y);
        float rear = Smooth(-.057f, -.021f, q.z) * Smooth(1.620f, 1.600f, q.y);
        return Max(face * Max(jaw * Max(cheek, chin), .46f * brow), .82f * rear * cheek * jaw);
    }

    void FairContour() {
        struct Active {
            int node;
            float weight;
            Vec step;
        };
        vector<Active> active(Data.contours.size());
        int count = 0;
        for (int i : Data.contours) {
            float f = ContourWeight(p[i]);
            if (f > .01f) active[count++] = {i, f * .61f, Vec{}};
        }
        for (int pass = 0; pass < 3; pass++) {
            for (int a = 0; a < count; a++) {
                int i = active[a].node;
                auto centre = p[i];
                Vec sum = Vec{};
                float total = 0;
                for (int j : Data.neighbours[i]) {
                    auto d = p[j] - centre;
                    float w = 1 / Max(.001f, d.length());
                    sum += w * d;
                    total += w;
                }
                active[a].step = sum * (active[a].weight / total);
            }
            for (int a = 0; a < count; a++)
                p[active[a].node] += active[a].step;
        }
    }

    // Carry the width of the rising branch along the lower border.
    // Measure in millimetres relative to the chin after the length and
    // projection morphs. Leave the cheek and the throat anchors alone.
    void Mandible(const FaceSpec &f, float sex) {
        float width = Smooth(-.21f, .20f, f.jaw);
        float baseY = 1000 * p[780].y;
        for (int i : Data.contours) {
            auto v = p[i] * 1000;
            float x = std::abs(v.x), z = v.z;
            if (x < 14 || z < -20 || v.y > baseY + 76) continue;
            float h = v.y - baseY - .69f * (x - 19);
            float body = Smooth(14, 37, x) * Smooth(14, 44, z) * Smooth(89, 68, z) * Lobe(h - 7, 20);
            float rear = Smooth(33, 51, x) * Lobe(z - 7 - 5 * sex, 18) * Lobe(h - 11, 24);
            v.x += Sign(v.x) * ((.34f + 3.65f * width) * body - 1.68f * width * rear);
            v.y += 1.25f * width * rear - (.35f + 1.8f * width) * body;
            p[i] = v * .001f;
        }
    }
    // The HM08 alar base doubles back at the end of the nostril.
    // Fair the cheek-side fold only, keeping the inner opening intact.
    void AlarFold() {
        auto Round = [&](int k, int a, int b, int c, int d, float amount) {
            p[k] = Lerp(p[k], (p[a] + p[b] + p[c] + p[d]) * .25f, amount);
        };
        for (int pass = 0; pass < 2; pass++) {
            Round(288, 337, 358, 5051, 5136, .72f);
            Round(7057, 7099, 7119, 11669, 11750, .72f);
            Round(358, 286, 288, 318, 5137, .65f);
            Round(7119, 7055, 7057, 7080, 11751, .65f);
            Round(286, 320, 326, 333, 358, .61f);
            Round(7055, 7082, 7088, 7095, 7119, .61f);
            Round(5051, 284, 288, 5056, 5139, .62f);
            Round(11669, 7053, 7057, 11673, 11753, .62f);
            Round(5056, 337, 340, 5051, 5055, .46f);
            Round(11673, 7099, 7102, 11669, 11672, .46f);
        }
        // Roll the outer wing away from the vestibule, following the
        // actual nasal width. The interior retains its occluded depth.
        auto left = p[288];
        auto right = p[7057];
        for (int i : Data.contours) {
            auto v = p[i];
            auto d = (v - (v.x < 0 ? left : right)) * 1000;
            if (std::abs(d.x) > 14 || std::abs(d.y) > 15 || std::abs(d.z) > 24) continue;
            float rim = Lobe(d.x, 5.6f) * Lobe(d.y - 1.8f, 6) * Lobe(d.z - 8, 7);
            float crease = Lobe(d.x, 5.4f) * Lobe(d.y - 4, 7) * Lobe(d.z, 4);
            p[i].x += Sign(v.x) * .00078f * rim;
            p[i].z += .00062f * rim - .00054f * crease;
        }
    }

    // Follow the rise from the middle of the contact line towards
    // the two corners. A straight channel between the moist inner
    // rolls would let daylight through in profile. Keep the rolls
    // separate and move both surfaces on the same smooth arc.
    void LipContact() {
        auto left = p[535];
        auto right = p[7280];
        float width = Max(.005f, (right.x - left.x) * .31f);
        for (int i : Data.contours) {
            Vec d = p[i] - (p[i].x < 0 ? left : right);
            if (std::abs(d.x) > 3 * width || std::abs(d.y) > .014f || std::abs(d.z) > .014f) continue;
            float roll = Lobe(d.x, width) * Lobe(d.y, .0054f) * Lobe(d.z, .0057f);
            p[i].y += roll * .00089f;
        }
    }

    void EarArc(int d, int prev, int k, int next, float w) {
        p[k + d] = Lerp(p[k + d], (p[prev + d] + p[next + d]) * .5f, w);
    }

    // Round the superior helix along the rim without collapsing the
    // return into the scapha. The roll and tilt vary with ear shape.
    void Helix(const FaceSpec &f) {
        // Shape the antihelix as two roots above the concha. Deform
        // both sides of the cartilage together to preserve thickness.
        auto left = p[5456];
        auto right = p[12055];
        for (int i : Data.contours) {
            auto v = p[i];
            float x = std::abs(v.x), y = v.y * 1000 - 1580, z = v.z * 1000;
            if (x < .061f || z < -27 || z > 23 || y < 29 || y > 103) continue;
            auto local = (v - (v.x < 0 ? left : right)) * 1000;
            float rim = Lobe(z + 6 - .08f * (y - 70), 6) * Lobe(y - 71, 20);
            float fork = Lobe(y - 79 - .36f * z, 4.9f) * Lobe(z - 2, 12);
            float bowl = Lobe(y - 65, 9) * Lobe(z - 2, 9);
            float tragus = Lobe(local.z + .62f, 5.9f) * Lobe(local.y + .4f, 5.1f);
            float notch = Lobe(local.z + 1, 4) * Lobe(local.y + 7, 3.7f);
            float opposite = Lobe(local.z + 6.3f, 4.7f) * Lobe(local.y + 6, 4.3f);
            float lobe = Lobe(local.y + 18, 9) * Lobe(local.z + 11, 11);
            float falloff = Smooth(.062f, .075f, x);
            // The scapha is a narrow trough between the rolled helix and
            // the antihelix; it is what makes the rim read as a tube.
            float scapha = Lobe(z + 1.8f - .08f * (y - 70), 2.8f) * Lobe(y - 76, 16) * (1 - fork);
            float roll = .00228f * rim + .00150f * fork - .00175f * bowl + .00397f * tragus + .00071f * notch +
                         .00129f * opposite - .00140f * scapha;
            p[i].x += Sign(v.x) * falloff * (roll + (.00073f + .00061f * f.ears) * lobe);
            p[i].y += falloff * (.00135f * notch - lobe * (.00086f + .00138f * f.ears + .00118f * f.age));
            p[i].z += falloff * (.00102f * opposite - .00283f * tragus - .00059f * notch);
        }
        for (int side = -1; side <= 1; side += 2) {
            int d = side < 0 ? 0 : 6599;
            EarArc(d, 5416, 5413, 5415, .42f);
            EarArc(d, 5422, 5416, 5413, .26f);
            EarArc(d, 5413, 5415, 5425, .31f);
            EarArc(d, 5438, 5435, 5437, .39f);
            EarArc(d, 5444, 5438, 5435, .28f);
            EarArc(d, 5435, 5437, 5447, .26f);
            float lift = .00062f + .00043f * f.ears;
            p[5435 + d] += Vec(side * .00074f, lift, 0);
            p[5438 + d] += Vec(side * .00056f, .57f * lift, -.00027f);
            p[5437 + d] += Vec(side * .00037f, .36f * lift, .00044f);
        }
    }

    void RoundEars(const FaceSpec &f) {
        for (int side = -1; side <= 1; side += 2) {
            int d = side < 0 ? 0 : 6599;
            EarArc(d, 5416, 5413, 5415, .37f);
            EarArc(d, 5438, 5435, 5437, .29f);
            // Round the tragus in section. Bring the shoulders of each
            // longitudinal row towards its crest before easing the point.
            // Carry the return inside the concha along with the outer lip.
            int inner = side < 0 ? 0 : 6597;
            auto Round = [&](int top, int tip, int bottom, float pull) {
                Vec apex = p[tip];
                p[tip] = Lerp(apex, (p[top] + p[bottom]) * .5f, .38f);
                p[top] = Lerp(p[top], apex, pull);
                // The intertragic notch folds back under this row. Keep
                // its depth clear of the opposing wall on small ears.
                Vec delta = (apex - p[bottom]) * (.84f * pull);
                delta.z *= .18f;
                p[bottom] += delta;
            };
            Round(5455 + d, 5434 + d, 5443 + d, .32f);
            Round(5477 + d, 5456 + d, 5465 + d, .60f);
            Round(5610 + inner, 5616 + inner, 5673 + inner, .64f);
            Round(5499 + d, 5478 + d, 5487 + d, .31f);

            // Raise the attachment, leaving a free, rounded lower lobe.
            float rise = .0027f + .00046f * f.ears;
            for (int i : {5761, 5768, 5752}) p[i + inner].y += rise;
            for (int i : {5731, 5732, 5743}) p[i + inner].y += .33f * rise;
            EarArc(d, 5420, 5428, 5429, .32f);
            EarArc(d, 5450, 5451, 5454, .32f);
        }
    }

    // Work in local millimetres. Individual asymmetry is tied to the
    // face parameters, independent of hair, clothing and animation.
    void Sculpt(const FaceSpec &f, float sex) {
        // Roll the mental pad onto its undersurface. Long chins have
        // more slope through the last two rings than short ones.
        float rise = Clamp((p[732].y - p[780].y) * 640, 0, 3.3f);
        float baseY = p[780].y * 1000, baseZ = p[780].z * 1000;
        float bias = std::sin(3.4f + 7 * f.eyeSpacing + 4 * f.mouthWidth + 2 * f.age);
        float taper = Smooth(-.22f, .19f, f.jaw);
        float shortChin = Smooth(.18f, -.07f, f.chin);
        float trim = .24f + .76f * taper;
        for (int i : Data.ids) {
            auto v = p[i] * 1000;
            float x = std::abs(v.x), y = v.y - 1580, z = v.z, s = Sign(v.x);
            // Give the masseter a long falloff up the cheek. Its bulk
            // sits above the angle, tapering into the mandibular body.
            float width = Smooth(-.18f, .3f, f.jaw);
            float masseter = Lobe(x - 57, 22) * Lobe(y - 12, 39) * Lobe(z - 25, 34);
            float gonion = Lobe(x - 55, 23) * Lobe(y + 6, 26) * Lobe(z - 26, 33);
            v.x += s * ((.5f + 1.45f * width + .72f * sex) * masseter - (.13f + 1.25f * width) * gonion);
            v.y += gonion * (.12f + .42f * width);
            v.z -= (1.6f + 2.65f * width + 1.15f * sex) * gonion;
            // The posterior border of the masseter descends in front of
            // the ear. Leave a trough before the neck muscle behind it.
            float rear = z + .36f * y;
            float branch = Smooth(37, 53, x) * Lobe(y - 6, 34) * (1 - .18f * sex);
            float hollowEar = Lobe(rear - 11, 17);
            float roll = Lobe(rear - 26 - 4 * sex, 17);
            v.x += s * branch * (1.28f * roll - 3.23f * hollowEar);
            v.y += branch * (4.63f * Lobe(rear - 3, 25) - .83f * roll);
            // Round the mastoid into the neck behind the jaw. A wide
            // ledge here clears the cheek silhouette as the head turns.
            float mastoid = Smooth(13, 46, x) * Lobe(y - 4, 25) * Lobe(z + 24, 43);
            v.x -= s * (5.9f + 4.6f * width) * mastoid;
            v.z += 4.7f * mastoid;
            // Keep the rear insertion prominent and sweep the body
            // inwards from that corner to the sides of the chin.
            float side = Smooth(17, 52, x);
            float lower = Smooth(59, 14, y) * Smooth(-54, -19, y);
            float ramus = Smooth(-27, 20, z);
            float body = Smooth(12, 50, z);
            float angle = Lobe(z - 30 - 5 * sex, 26) * Lobe(y + 4 - 10 * sex, 21);
            float slope = Smooth(42, 8, y) * Smooth(-45, -17, y);
            float oral = Smooth(64, 91, z) * Smooth(-8, 12, y);
            v.x -= s * trim * side * (lower * (5.9f * ramus + 1.38f * body) * (1 - oral) - 1.52f * angle);
            v.y += trim * side * slope * (4.05f * ramus - .55f * angle);
            float point = Lobe(x, 49) * Smooth(50, 84, z) * Smooth(13, -15, y);
            v.y -= (.6f + 2.68f * shortChin) * point;
            v.z += point * (.74f + 1.25f * sex * shortChin);
            v.z -= trim * side * (1.75f + 2.6f * sex) * angle;
            p[i] = v * .001f;
            if (z < 24 || y > 142) continue;
            v.y += rise * Lobe(x, 37) * Lobe(v.y - baseY, 14) * Lobe(z - baseZ + .15f * x, 10);
            float front = Smooth(.042f, .084f, p[i].z);
            // Rotate the nasal lobule over the sill on the more
            // upturned base, leaving the columella and airways open.
            float wing = Lobe(x - 12, 9) * Lobe(y - 46, 10) * Smooth(101, 111, z);
            float lobule = Lobe(x, 24) * Lobe(y - 49, 23) * Smooth(98, 118, z);
            float ala = Lobe(x - 16, 7) * Lobe(y - 49, 8) * Smooth(95, 105, z);
            float baseRoll = Lobe(x - 9, 13) * Lobe(y - 46, 16) * Smooth(107, 121, z);
            v.y += (1.34f - 1.74f * sex) * wing - 3.18f * sex * lobule;
            v.y += (2.18f - .62f * sex) * baseRoll - .6f * Lobe(x, 6) * Lobe(y - 42, 8) * Smooth(101, 114, z);
            v.x += s * ((.67f - .73f * sex) * wing + .76f * ala);
            v.z += 1.05f * ala + .48f * lobule;
            float orbit = Lobe(x - 33, 27) * Lobe(y - 88, 17) * front;
            float ridge = 103 + .24f * (x - 22) + 3.4f * f.brows;
            float brow = Lobe(x - 28, 34) * Lobe(y - ridge, 15) * front;
            // The glabella and the cheeks break the planar transition
            // between the sockets, nose, and oral mound.
            float bridge = Lobe(x - 14, 15) * Lobe(y - 103, 15) * front;
            float furrow = x - 23 + .43f * (y - 35) - 1.8f * f.noseWidth;
            float fold = Lobe(furrow, 5.4f) * Lobe(y - 35, 19) * front;
            float pad = Lobe(furrow - 7, 9) * Lobe(y - 37, 24) * front;
            float cheek = Smooth(33, 73, z);
            float malar = Lobe(x - 48, 31) * Lobe(y - 57 - .28f * (x - 46), 22) * cheek;
            float hollow = Lobe(x - 51, 26) * Lobe(y - 29 - .34f * (x - 46), 24) * cheek;
            float chin = Lobe(x, 26) * Lobe(y + 10, 17) * front;
            float jaw = Lobe(y + 7 - 9 * sex + .37f * (z - 51), 16) * Lobe(x - 46, 28) * Smooth(24, 47, z);
            float lip = Lobe(x, 27) * Lobe(y - 23, 8) * front;
            float corner = Lobe(x - 23, 16) * Lobe(y - 19, 14) * front;
            v.z += (-2.6f + .71f * sex) * orbit + (3.44f + 4 * f.browDepth) * brow + 3.05f * malar -
                   2.07f * hollow;
            v.z += (1.45f + 3 * f.browDepth) * bridge + (1.52f + .66f * f.age) * pad -
                   (1.12f + 1.23f * f.age) * fold;
            v.y -= (2.35f - 3.2f * f.brows) * bridge - .77f * malar;
            v.x -= s * (1.65f - 1.5f * f.brows) * bridge;
            v.z += Lobe(x - 33, 23) * Lobe(y - 75, 11) * front * (.92f + 1.4f * f.eyeBag);
            v.x += s * (1.64f * malar - 1.74f * hollow + 1.6f * jaw) + bias * (.8f * chin + .5f * jaw);
            v.y += s * bias *
                   (.86f * brow + .52f * corner + .48f * jaw + .42f * Lobe(y - 46, 13) * Lobe(x, 20) * front);
            v.z += 1.34f * chin - 1.1f * lip - 1.43f * front * Lobe(x, 18) * Lobe(y - 2, 5.5f);
            p[i] = v * .001f;
        }
    }

    // The scalp frame only observes the centre column of the left
    // eyelids and two points on the mouth. Preserve the order of float
    // operations used to position those landmarks in the old pattern.
    void FrameLandmarks(const FaceSpec &f) {
        float bias = .00026f * std::sin(f.mouthWidth * 7 + f.eyeTilt * 2);
        float arching = Smooth(-.25f, .50f, f.brows);
        float deep = Smooth(.02f, .47f, f.eyeSpacing) * Smooth(.32f, -.18f, f.brows);
        float lift = Clamp(.00345f - .00098f * arching - .00135f * deep + .00016f * f.eyeTilt, .0018f, .0039f);
        float rest = Smooth(-.19f, .34f, f.brows) * (.00131f + .00064f * f.eyeSize);
        float overhang = .00071f + .00041f * f.age + .00015f * f.eyeSize - bias;
        overhang = Lerp(.00060f + .00034f * f.age, overhang, 1);
        float lower = Lerp(.00014f, .00038f + .00056f * f.eyeBag, 1);
        float inner = Lobe(4, 5), outer = Lobe(-2, 4.5f);
        float lid = Clamp(.52f + 1.13f * f.eyeTilt - .71f * f.brows + .27f * f.eyeSize, 0, 1);
        float fold = Clamp01(.38f - f.lidFold + .27f * f.eyeBag);
        float peak = Lobe(7 - 6.3f + 2.8f * f.eyeTilt, 6);
        float awake = lift - .00026f * fold + .00051f * outer +
                      .00096f * f.brows * (outer - inner) - (.00019f + .00117f * deep) * inner;
        float settle = .00054f + .00024f * f.age - .00042f * f.eyeSize;
        settle -= .00071f * Smooth(.29f, .64f, f.eyeBag);
        overhang += .00156f * lid - .00096f * fold * inner - .00072f * peak + .00072f * (f.eyeBag - f.brows) * outer;
        overhang += outer * (.00075f + .00086f * f.eyeSize) - .00032f * inner;
        lower += .00055f * inner - .00031f * outer;
        lower -= .00057f - .00062f * f.eyeSize - .00077f * f.eyeBag;
        float wrap = Lobe(7 - 9.85f, 5.2f);
        float &top = p[Data.Lid(-1, 7, 3)].y, &bottom = p[Data.Lid(-1, 21, 3)].y;
        top -= overhang + .00089f * wrap;
        top += awake - rest - settle;
        bottom += lower + .00081f * wrap;
        top += Max(0, .0027f - (top - bottom) * .5f);

        float mid = .5f * (p[468].y + p[494].y);
        auto tip = p[Human::Mouth[1][12]];
        for (int k : {468, 494}) {
            auto &q = p[k];
            float t = std::abs(q.x / tip.x);
            float centre = Lerp(mid, tip.y, Smooth(.45f, 1, t));
            centre += .00074f * Lobe(std::abs(q.x) - .011f, .0068f);
            float gap = .00082f * (1 - .44f * Smooth(.65f, 1, t));
            q.y = k == 468 ? Max(q.y, centre + gap) : Min(q.y, centre - gap);
        }
    }

    void Planes() {
        const auto &f = face;
        float lean = Smooth(34, 18, f.bmi);
        float square = Smooth(.03f, .42f, f.square);
        float longFace = Smooth(.05f, .26f, f.rectangular);
        float taper = Smooth(-.18f, .18f, -f.jaw + f.diamond);
        float mature = Smooth(.08f, .79f, f.age);
        float sex = f.sex;
        vector<Vec> delta(p.size());
        auto Target = [&](int axis, float amount) {
            int index = axis < Human::Paired ? 2 * axis + (amount > 0) : Human::Paired + axis;
            const auto &target = Data.feature[index];
            for (size_t j = 0; j < target.size(); j += 4) {
                auto step = Vec(target[j + 1], target[j + 2], target[j + 3]);
                delta[target[j]] += step * (.0104f * std::abs(amount));
            }
        };
        // Axes follow FaceSpec.Axes. These are offsets from the fitted
        // shape, not a second application of its neutral targets.
        Target(0, .48f * f.jaw);
        Target(1, .115f + .52f * f.chin);
        Target(3, .15f + .24f * f.nose);
        Target(5, .79f * f.eyeSpacing);
        Target(7, -.26f + .54f * f.brows);
        Target(14, .048f + .11f * f.projection);
        // Buccal hollow, cheek volume and height, temple.
        Target(17, -.23f * mature + .31f * f.cheekHollow);
        Target(18, -.31f - .12f * lean + .35f * f.cheekVolume);
        Target(19, .27f + .37f * f.cheekHeight);
        Target(20, -.16f - .12f * mature + .37f * f.temple);
        // Oral width, corners and supraorbital depth.
        Target(23, .26f + .48f * f.mouthWidth);
        Target(24, .18f + .39f * f.corners);
        Target(25, .054f + .16f * f.browDepth);
        // Unpaired targets for age and head shape.
        Target(28, .35f * mature);
        Target(29, .21f * square);
        Target(31, .43f * f.diamond);

        float bias = 2 * Grain(f.seed ^ 0x61ae) - 1;
        float rake = 2 * Grain(f.seed ^ 0x5b27) - 1;
        float lipY = (p[468].y + p[494].y) * 500;
        Vec wing = p[288] * 1000, mouth = p[379] * 1000;
        Vec eye = (p[Data.Lid(-1, 7, 3)] + p[Data.Lid(-1, 21, 3)]) * 500;
        // An earlier tuning narrowed and lengthened every face. Keep only a
        // modest temporal narrowing so the length and width stay adult.
        float breadth = 2.6f + 1.0f * longFace + .9f * sex + .9f * taper - 1.3f * square;
        float lift = .9f + .55f * sex + 1.35f * longFace - .45f * taper * sex;
        float drop = .55f + .62f * longFace + .18f * sex;
        for (int k : Data.ids) {
            if (throat.coordinate[k] < 1) continue;
            auto q = p[k] * 1000;
            float x = std::abs(q.x), s = Sign(q.x), y = q.y - lipY, z = q.z;
            float front = Smooth(34, 84, z);
            float side = Smooth(13, 44, z);
            float orbitalY = q.y - eye.y, eyeX = x + eye.x;
            float alar = Smooth(12, 5, std::abs(x - 20)) * Smooth(16, 8, std::abs(y - 20)) * front;
            Vec d = delta[k] * (1 - alar);
            // Translate the entire socket and lateral canthus, leaving the
            // dental arch below. The ear follows the side wall of the skull.
            float upper = Smooth(-30, 17, y);
            float rise = Smooth(11, eye.y - lipY - 5, y) * Smooth(140, 84, y);
            float skull = Smooth(20, 68, x) * Smooth(183, 91, y);
            float wall = 1 - .62f * front * Bell(orbitalY, 22);
            float faceSide = Smooth(8, 32, z);
            d.y += (lift * rise - drop * Smooth(40, 14, y)) * Smooth(-38, 71, z);
            d.y += 1.8f * rise * Smooth(49, 74, x) * (1 - front);

            // The zygomatic ridge sweeps back towards the ear. Recess the
            // soft cheek beneath it, retaining the masseter behind the hollow.
            float arch = Bell(x - 48, 19) * Bell(orbitalY + 17 - .28f * eyeX, 12) * side;
            float hollow = Bell(x - 48, 18) * Bell(y - 14 - .52f * (x - 46), 20) * side;
            float plane = (2.12f + .60f * lean + .83f * sex - 2.1f * f.fullness) * hollow;
            float temple = Bell(orbitalY - 12, 20) * Bell(z - 53, 30) * Smooth(47, 66, x);
            float angle = Bell(y + 12 + .32f * (z - 38), 18) * Bell(z - 36, 26) * Smooth(34, 52, x);
            float corner = (2.65f * square - .85f * taper - (.90f + 1.1f * lean) * sex) * angle;
            d.x += s * ((1.52f + 2.6f * f.diamond) * arch - plane + corner - (1.31f + 1.1f * mature) * temple);
            d.z += (2.17f + f.cheekbones) * arch - .86f * plane - .39f * corner;
            d.y += 1.62f * arch - .34f * corner;

            // Wrap the brow over the orbit. Tilt both lids as one around
            // the pupil so the two blink curves still share their endpoints.
            float brow = Bell(eyeX + 4, 23) * Bell(orbitalY - 14 - .12f * eyeX, 7) * front;
            float orbit = Bell(eyeX, 20) * Bell(orbitalY, 12) * front;
            float sulcus = Bell(orbitalY + 11 + .17f * eyeX, 5.1f) * Bell(eyeX + 4, 15) * front;
            d.z += (1.15f - .83f * sex + f.browDepth) * brow - (1.06f + .75f * mature) * orbit;
            // Blend the glabella into the radix instead of leaving a
            // projecting shelf between the forehead and the nasal bone.
            d.z -= (4.54f + .82f * sex) * Bell(x, 23) * Bell(orbitalY - 17, 16) * front;
            d.z -= (.36f + 1.48f * f.eyeBag) * sulcus;
            d.z += (.76f - .71f * mature) * Bell(eyeX - 1, 15) * Bell(orbitalY + 14, 8) * front;
            float tilt = (.014f + .147f * f.eyeTilt) * eyeX;
            float open = (.14f * f.eyeSize + .048f * mature) * orbitalY;
            d.y += (1.12f * s * bias - 1.12f) * brow + (.68f * s * bias + tilt + open) * orbit;
            d.x += s * orbit * (.13f * f.eyeSize * eyeX + 1.67f * f.eyeSpacing + .86f * longFace);

            // Carry the sill and the nasal lining together. The radix,
            // convex bridge, tip and alae vary independently of face width.
            float nasalY = q.y - wing.y;
            float nose = Bell(x, 15) * Bell(nasalY - 12, 23) * Smooth(94, 116, z);
            float dorsum = Bell(x, 10) * Bell(nasalY - 24, 14) * Smooth(89, 107, z);
            float tip = Bell(x, 14) * Bell(nasalY - 3, 11) * Smooth(101, 122, z);
            float sill = Bell(x - 14, 9) * Bell(nasalY - 2, 11) * Smooth(85, 103, z);
            d.x += .98f * rake * nose + s * (2.74f * f.noseWidth * sill + .19f * f.noseWidth * x * dorsum);
            d.z += (2.56f * f.nose + .67f * mature) * dorsum - (1.13f + .38f * sex + 3.78f * f.nose) * tip;
            d.z += 1.95f * Bell(x, 12) * Bell(orbitalY + 1, 12) * front;
            d.y -= (.8f + 1.6f * sex + .73f * f.nose) * nose + .83f * tip;
            // Let the lateral cartilages of long noses round into the
            // columella rather than pulling the septum down to a point.
            float dome = Bell(nasalY + 4, 8) * Smooth(103, 118, z);
            d.y += (.37f + 1.73f * longFace) * Bell(x, 6) * dome;
            d.x += s * (1.37f * longFace - .58f * f.noseWidth) * Bell(x - 8, 5) * dome;
            float t = InverseLerp(wing.y + 3, mouth.y - 7, q.y);
            float foldX = Lerp(-wing.x, -mouth.x + 2, t * (1.65f - .65f * t));
            float fold = Bell(y - 15, 19) * Smooth(76, 97, z);
            float valley = (.46f + 1.43f * mature + s * .32f * rake) * fold;
            d.z += valley * (.81f * Bell(x - foldX - 6, 6.7f) - Bell(x - foldX, 4.3f));

            // Relax the orbicularis around its line of contact. A common
            // smooth field moves the six inner rings with the vermilion.
            float lips = Bell(y, 12) * Smooth(69, 94, z);
            float philtrum = Bell(y - 11, 6.1f) * Smooth(94, 107, z);
            float span = x / Max(15, -mouth.x);
            float centre = Bell(x, 22);
            float ends = Smooth(.38f, .94f, span) * Smooth(1.52f, .99f, span);
            d.x += (.78f * bias + s * (1.25f * sex + .86f * f.mouthWidth) * Smooth(0, 21, x)) * lips;
            d.y += (.38f + .36f * sex) * Bell(x - 7, 5.3f) * lips - .23f * centre * lips;
            // Neutral corners sit level with the contact line; a female mouth
            // drawn down at the ends reads as sulking.
            d.y += (.8f * s * rake + 2.48f - .52f * sex + .84f * f.corners) * lips * ends;
            // Keep the vermilion height of an adult mouth; thin lips stay thinner.
            d.y -= (-.03f - .16f * f.lips) * y * lips * centre;
            d.z -= (1.05f + .25f * sex - 1.3f * f.lips + .8f * Min(f.lips, 0)) * lips * centre;
            // Even a thin adult mouth shows 5-8 mm of vermilion. Stretch the
            // red lip away from the contact line and roll it slightly out.
            float vermilion = Bell(y, 6.5f) * Smooth(84, 97, z) * centre;
            d.y += (.30f + .06f * f.lips) * y * vermilion;
            d.z += (.45f - .20f * f.lips) * vermilion * Smooth(1, 4, std::abs(y));
            d.z += (.78f * Bell(x - 5.2f, 2.7f) - .62f * Bell(x, 3.9f)) * philtrum;
            d.z -= 1.44f * Bell(y + 14, 5.8f) * Bell(x, 18) * front;
            // A narrower mental pad and a firmer lower border. Taper
            // displacement before the fixed turn onto the submental surface.
            float chin = Bell(x, 22) * Bell(y + 31, 13) * front;
            float lower = Smooth(18, -14, y) * Smooth(43, 77, z);
            float returnFade = Smooth(1552, 1576, q.y + .32f * Max(0, z - 62));
            d.x += 1.26f * rake * chin - s * (1.51f + 1.29f * taper + 1.96f * sex) * Smooth(7, 37, x) * lower;
            d.z += (.15f + 2.35f * f.projection - 1.36f * sex) * chin;
            d.y -= (.36f + .12f * sex + .64f * longFace) * chin;
            d.y += (1.79f - 1.71f * square) * lower * Smooth(20, 46, x);
            d *= faceSide * returnFade;
            d.x -= s * breadth * skull * upper * Lerp(1, wall * returnFade, faceSide);
            p[k] += .001f * d;
        }
        Relax(4, [&](Vec v) {
            auto q = v * 1000;
            float x = std::abs(q.x);
            if (q.y > lipY + 27 || q.z < 12 || x < 11 || q.z > 92) return 0.f;
            float edge = Smooth(12, 33, q.z) * Smooth(92, 72, q.z) * Smooth(11, 35, x);
            return edge * Smooth(lipY + 27, lipY - 11, q.y) * .54f;
        }, true);
    }

    void Relax(int passes, auto strength, bool headOnly = false) {
        normal.resize(p.size());
        for (int pass = 0; pass < passes; ++pass) {
            for (int k : Data.contours) {
                if (headOnly && throat.coordinate[k] < 1) continue;
                float amount = strength(p[k]);
                if (amount == 0) continue;
                Vec sum;
                float total = 0;
                for (int j : Data.neighbours[k]) {
                    Vec step = p[j] - p[k];
                    float w = 1 / Max(.001f, step.length());
                    sum += w * step;
                    total += w;
                }
                normal[k] = sum * (amount / total);
            }
            for (int k : Data.contours) {
                p[k] += normal[k];
                normal[k] = Vec{};
            }
        }
    }

    void Collar() {
        for (int j = 0; j < 52; j++) {
            int k = Border[(j + 26) % 52];
            float a = Tau * j / 52, s = std::sin(a);
            float x = .0605f * std::cos(a);
            float tendon = .0028f * Bell(std::abs(x) - .037f, .013f) * Smooth(.14f, .54f, s);
            p[k] = Vec(x, 1.555f - .003f * s, .063f * s + .0005f + tendon);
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
        }
    }

    void Finish(const Tailor &m) {
        RoundEars(face);
        const auto &t = throat;
        for (int k : Border) p[k] = m.human.p[k];
        for (int pass = 0; pass < 48; ++pass) {
            for (int k : t.points) {
                Vec sum;
                for (int n : t.neighbours[k]) sum += p[n];
                p[k] = sum * (1.f / t.neighbours[k].size());
            }
        }
        for (int k : t.points) {
            float u = t.coordinate[k], bell = 4 * u * (1 - u);
            float front = Smooth(.005f, .054f, p[k].z);
            float lean = 1 - .56f * Smooth(24, 36, face.bmi);
            p[k].y += bell * front * (.0038f + .0023f * lean);
            p[k].z -= bell * (front * .0036f * lean + Smooth(-.025f, -.062f, p[k].z) * .0005f);
            // Round the insertion below the mastoid. Ease into the rigid
            // occiput with zero weight slope, so twisting does not pull a
            // corner out of the last fixed row behind the ear.
            float rear = Smooth(.007f, -.036f, p[k].z);
            float pad = Smooth(.004f, .021f, std::abs(p[k].x)) * rear * bell * u;
            float side = Smooth(.025f, .043f, std::abs(p[k].x)) * Bell(p[k].z - .004f, .033f);
            p[k].x += Sign(p[k].x) * (.0024f * pad + .0021f * side * bell);
            p[k].z -= .0016f * pad;
        }

        normal.resize(p.size());
        const auto &quad = Data.quads;
        auto emit = [&](int i, int j, int k) {
            int a = quad[i], b = quad[j], c = quad[k];
            panels.push_back({a, b, c});
            Vec n = Cross(p[b] - p[a], p[c] - p[a]);
            normal[a] += n;
            normal[b] += n;
            normal[c] += n;
        };
        panels.reserve(2 * throat.panels.size());
        ForPanels(emit);
        for (int k : Data.ids) normal[k] = normal[k] / Max(1.e-15f, normal[k].length());
        for (int k : Border) normal[k] = m.smooth[k];
        for (int pass = 0; pass < 3; ++pass) {
            for (int k : throat.points) {
                Vec n;
                for (int adj : throat.neighbours[k]) n += normal[adj];
                float blend = .66f * Smooth(.98f, .24f, throat.coordinate[k]);
                normal[k] = (normal[k] * (1 - blend) + n.unit() * blend).unit();
            }
        }
    }

    void ForPanels(auto emit) const {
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
};
