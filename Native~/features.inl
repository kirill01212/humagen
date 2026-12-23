// Landmark-relative deformations in millimetres, on the shared HM08 nodes.
// Read all landmarks before modifying any points. Each field fades out into
// adjacent tissue, including the inside walls of the nostrils and mouth.
void Features() {
    const auto &f = face;
    std::array<float, 40> amounts;
    std::memcpy(amounts.data(), &f.faceBreadth, sizeof amounts);
    if (std::all_of(amounts.begin(), amounts.end(), [](float v) { return v == 0; })) return;

    auto &p = human.p;
    if (groomed && f.foreheadWidth > 0) foreheadShift.assign(p.size(), 0);
    auto mm = [&](int k) { return p[k] * 1000; };
    auto window = [](float v, float a, float b, float c, float d) {
        return Smooth(a, b, v) * Smooth(d, c, v);
    };
    // Smooth positive slope at both stops. Reserve more travel when the
    // neighbouring morph moves the tissue in the opposite direction.
    auto room = [](float amount, float neighbour) {
        float load = Max(0, amount * neighbour);
        return amount / std::sqrt(1 + 1.5f * load * load);
    };
    auto travel = [](float distance, float span) {
        float ratio = distance / span;
        return distance / std::sqrt(1 + ratio * ratio);
    };

    float gap[2];
    Vec pupil[2], duct[2], canthus[2], inner[2], outer[2], ear[2], lobe[2], jaw[2];
    for (int i : {0, 1}) {
        int side = 2 * i - 1;
        pupil[i] = (mm(Data.Lid(side, 7, 3)) + mm(Data.Lid(side, 21, 3))) * .5f;
        gap[i] = mm(Data.Lid(side, 7, 3)).y - mm(Data.Lid(side, 21, 3)).y;
        duct[i] = mm(Data.Lid(side, 0, 3));
        canthus[i] = mm(Data.Lid(side, 14, 3));
        inner[i] = mm(i ? 6984 : 209);
        outer[i] = mm(i ? 6987 : 212);
        ear[i] = mm(i ? 12033 : 5434);
        lobe[i] = mm(i ? 12027 : 5428);
        jaw[i] = mm(i ? 7695 : 1001);
    }
    const Vec tip = mm(297), root = mm(169), wing = mm(288), base = mm(317);
    const Vec contact = (mm(468) + mm(494)) * .5f, corner = mm(379);
    // Read the available space on the morphed head. Long nasal bones,
    // a low mouth and a short chin compete for the same vertical space.
    float height = Max(10, base.y - contact.y);
    float chinY = mm(5162).y;
    float chinHeight = contact.y - mm(780).y;
    float eyeY = .5f * (pupil[0].y + pupil[1].y);
    float middle = eyeY - base.y;
    float width = Max(45, pupil[1].x - pupil[0].x);
    // A single extra slider moves independently. For simultaneous edits, use
    // the span already present on this head to balance adjoining regions.
    auto coupled = [](float a, float b, float c) {
        float ab = a * b, ac = a * c, bc = b * c;
        float energy = ab * ab + ac * ac + bc * bc;
        return energy / (.014f + energy);
    };
    // Keep each corrective response independent of the travel it
    // corrects. Moving a control past centre must not reverse direction.
    float bridgeLoad = Max(coupled(f.noseProjection, f.bridgeWidth, f.bridgeHeight),
                           coupled(f.eyeDepth, f.noseHump, f.bridgeWidth));
    float lowerLoad = Max(coupled(f.chinTaper, f.chinPad, f.jawLineCurve),
                          coupled(f.midfaceHeight, f.jawWidth, f.jawCornerDepth));
    float sideLoad = coupled(f.faceBreadth, f.jawWidth, f.cheekProjection);
    float eyes = Max(coupled(f.eyeDepth, f.eyeWidth, f.lidHood),
                     coupled(f.eyeLevel, f.browArch, f.browAngle));
    float lips = Max(coupled(f.mouthLevel, f.lowerLipHeight, f.upperLipHeight),
                     coupled(f.philtrumDepth, f.cupidsBow, f.mouthLevel));
    float ramusLoad = coupled(f.jawCornerDepth, f.jawWidth, f.jawLineCurve);
    float length = room(f.noseLength, f.nose);

    // Share excess stretch among the orbital floor, nasal base and chin.
    // In millimetres, project the three vertical contributions towards a
    // common soft limit. Each keeps its independent component at the stops.
    float floorY = 4.1f * f.midfaceHeight;
    float socketY = 2.5f * room(f.eyeLevel, -f.brows);
    float noseY = 2.4f * length;
    float rise = floorY + socketY + noseY;
    float longFace = Smooth(.62f, .75f, middle / width);
    float limit = rise > 0 ? Lerp(5, 1.5f, longFace) : Lerp(1.8f, 5, longFace);
    // Only the contributors stretching in the same direction share
    // compression. A nose edit in isolation must not move the eye socket.
    float dir = Sign(rise);
    float load = Max(0, dir * floorY) + Max(0, dir * socketY) + Max(0, dir * noseY);
    float excess = (rise - travel(rise, limit)) / Max(.001f, load);
    float bridgeFit = bridgeLoad * travel(.94f * (middle - .66f * width), 5.2f);
    floorY -= Max(0, dir * floorY) * excess + .71f * bridgeFit;
    socketY -= Max(0, dir * socketY) * excess + .29f * bridgeFit;
    noseY -= Max(0, dir * noseY) * excess;
    float mouthY = 2.9f * f.mouthLevel - .34f * noseY - .78f * floorY;
    float shortfall = .71f * width - (chinHeight + mouthY);
    mouthY += lowerLoad * travel(.6f * Max(0, shortfall), 2.7f);
    float reserve = Max(0, mouthY + noseY + floorY) + Max(0, 1.6f * f.upperLipHeight) +
                    2.15f * std::abs(f.cupidsBow);
    float clearance = Min(1, .31f * height / Max(1, reserve));
    if (noseY > 0) noseY *= clearance;
    if (mouthY > 0) mouthY *= clearance;
    // Carry a short chin with a descending mouth, rather than folding
    // the strip below the vermilion back onto the mental pad.
    float following = Lerp(.84f, .28f, Smooth(39, 52, chinHeight));
    float chinShift = Min(0, mouthY) * following - lowerLoad * travel(Max(0, shortfall) * .60f, 3.4f);
    // Very short lower thirds can lose the chin under a full lower lip.
    // Restore a little height along the whole jaw arc, only where several
    // edits compete for the space below the mouth.
    float shortChin = Max(0, .725f * width - chinHeight);
    float chinLoad = coupled(f.chinPad, f.chinTaper, f.lowerLipHeight);
    chinShift -= chinLoad * travel(.62f * shortChin, 2.65f);
    float jawSpan = jaw[1].x - jaw[0].x;
    float jawError = jawSpan + 9.6f * f.jawWidth - 1.49f * width;
    float jawBalance = Max(ramusLoad, sideLoad) * travel(.39f * jawError, 4.f);
    float outline = eyeY - contact.y + chinHeight - 1.62f * width;
    float breadthBalance = Max(ramusLoad, sideLoad) * travel(.49f * outline - 3.1f * f.faceBreadth, 4.5f);
    float taperAmount = room(f.faceTaper, .6f * (f.faceBreadth - f.jawWidth));
    float jawAmount = room(f.jawWidth, .55f * (f.jaw - f.faceTaper));
    float browAngle = room(f.browAngle, -f.brows);
    // A high socket and a low brow can occupy the same space above
    // the upper lid. Keep the brow arc clear when both approach their
    // stops. A single edit retains its full travel.
    float browArch = room(f.browArch, f.brows);
    if (browArch < 0)
        browArch *= 1 - .52f * Smooth(.6f, 1, f.eyeLevel) * Smooth(.55f, 1, -f.browAngle);
    float mouthRadius = Max(19, std::abs(corner.x));
    float cornerDrop = Max(0, contact.y - corner.y);
    float lift = lips * (travel(cornerDrop, 3.f) + 3.2f * f.corners);
    // Preserve broad mouths even when the other lip controls are
    // active. Ease in the extra travel towards the wide end.
    float spreadLip = lips * travel(.88f * (.44f * width - mouthRadius), 2.7f) +
                      1.15f * Smooth(.5f, 1, f.mouthWidth);
    float fullness = Max(0, f.lips) * coupled(f.philtrumDepth, f.cupidsBow, f.mouthLevel);
    float vertical = Max(40, eyeY - contact.y);
    float cheekX = .68f * width;
    for (int k : Data.ids) {
        if (throat.coordinate[k] < 1 || throat.boundary[k]) continue;
        Vec q = mm(k), d;
        int i = q.x > 0;
        float s = Sign(q.x), x = std::abs(q.x), y = q.y - contact.y, z = q.z;
        float ex = s * (q.x - pupil[i].x), ey = q.y - pupil[i].y;
        float front = Smooth(35, 79, z);
        float faceSide = Smooth(4, 47, z);

        // Vary the outline primarily lateral to the orbit. Carry the
        // temple and lower cheek along the same gently turning arc.
        float wall = Smooth(21, 69, x) * Smooth(-8, 44, z);
        float breadth = wall * window(ey, -116, -64, 0, 59);
        float upper = window(ey, -56, -6, 9, 53);
        float jawBandX = window(y, -66, -27, 0, 49);
        float taper = Smooth(4, 43, z) * Smooth(24, 60, x) * (upper - jawBandX);
        float sideShift = (5.15f * f.faceBreadth + breadthBalance) * breadth + 4.4f * taperAmount * taper;
        d.x += s * sideShift;
        // Counter the change in thickness on the anterior cheek.
        d.z -= .29f * sideShift * Bell(x - cheekX, 25) * front;
        float platform = Smooth(-.11f * vertical, -.62f * vertical, ey);
        float mouthBand = Smooth(height + 9, 6, y);
        float jawBand = Smooth(-7, -chinHeight, y);
        float lowerY = Lerp(mouthY, chinShift, jawBand);
        d.y += faceSide * platform * Lerp(-floorY, lowerY, mouthBand);
        d.z += 3.6f * room(f.foreheadSlope, f.forehead) * front * window(ey, 16, 56, 61, 92);
        const float foreheadX = s * 3.85f * room(f.foreheadWidth, f.faceBreadth) * Smooth(16, 58, x) *
                                Smooth(20, 55, z) * window(ey, 7, 37, 50, 81);
        d.x += foreheadX;

        // A common orbit translation moves the lid rims, tear ducts and the
        // anchors from which the eye cap and the blink path are constructed.
        if (ey > -36 && ey < 49 && z > 43) {
            float orbit = front * window(ex, -29, -15, 14, 34) * window(ey, -32, -8, 7, 26);
            d.z += 3.1f * f.eyeDepth * orbit;
            d.y += socketY * orbit;
            float halfSpan = Max(10, std::abs(canthus[i].x - duct[i].x) * .5f);
            float widen = Max(0, .22f * width - halfSpan) * eyes;
            d.x += s * (1.85f * room(f.eyeWidth, f.eyeSize) + travel(widen, 1.35f)) *
                   orbit * Clamp(ex / halfSpan, -1, 1);
            // The fold can double back on itself. Use a continuous spatial
            // deformation rather than assuming equal spacing between rows.
            float tEye = InverseLerp(duct[i].x, canthus[i].x, q.x);
            float slope = canthus[i].y - duct[i].y;
            float offset = slope * (tEye - InverseLerp(duct[i].x, canthus[i].x, pupil[i].x));
            float aperture = ey - offset;
            float archMask = window(tEye, .02f, .43f, .62f, .98f) * orbit;
            float opening = 1.25f * room(f.lidOpening, f.eyeSize) * archMask;

            if (opening < 0) opening *= Lerp(.23f, 1, Smooth(6, 10, gap[i]));
            else opening *= Lerp(1, .42f, Smooth(10, 13, gap[i]));
            opening += eyes * travel(.65f * (9.8f - gap[i]), 1.24f) * archMask;
            d.y += opening * Clamp(aperture / 4.6f, -.74f, 1) * Smooth(13, 6, std::abs(aperture));
            float a = std::abs(inner[i].x), b = std::abs(outer[i].x);
            float t = InverseLerp(a, b, x);
            float browCurve = 4 * t * (1 - t);
            float ridge = Lerp(inner[i].y, outer[i].y, t) + 9 * browCurve;
            float brow = front * window(x, 0, a, b, b + 12) * window(q.y - ridge, -15, -4, 4, 21);
            d.y += brow * (.57f * socketY + 2.65f * browAngle * (2 * t - 1) + 2.8f * browArch * browCurve);
        }

        // The bony bridge and the mobile tip have separate centres. Use
        // tip-relative depth so the same motion works for a flat profile.
        if (x < 36 && z > 65 && q.y < root.y + 24 && y > 0) {
            float h = InverseLerp(root.y, tip.y, q.y);
            float nasal = Smooth(34, 12, x) * Smooth(67, 101, z) * Smooth(0, height, y);
            float shaft = Bell(x, 12) * Smooth(80, 104, z);
            float bridge = Bell(h - .55f, .29f) * Smooth(root.y + 11, root.y, q.y);
            float dome = Bell(q.y - tip.y, 12) * Smooth(tip.z - 27, tip.z - 6, z);
            float apex = dome * Bell(x, 13);
            float bulb = Smooth(0, .89f, h) * nasal;
            d.y -= (noseY + 1.88f * length * apex) * bulb;
            d.z += 5.1f * room(f.noseProjection, f.nose) * bulb * Smooth(tip.z - 36, tip.z, z);
            d.x += s * 2.1f * room(f.bridgeWidth, f.noseWidth) * Smooth(0, 7, x) *
                   Smooth(20, 9, x) * bridge * Smooth(75, 105, z);
            d.z += 4.4f * f.bridgeHeight * Bell(x, 14) * Smooth(71, 102, z) * Bell(q.y - root.y + 7, 16);
            d.z += 2.35f * room(f.noseHump, f.nose) * shaft * Bell(q.y - Lerp(root.y, tip.y, .60f), 10);
            d.y += 3.15f * f.tipAngle * apex;
            d.z -= .12f * (q.y - tip.y) * f.tipAngle * apex;
            d.x += s * 1.8f * f.tipWidth * dome * Smooth(0, 5, x) * Smooth(16, 7, x);
            float ala = Bell(x + wing.x, 9.2f) * Bell(q.y - wing.y, 9) * Smooth(70, 96, z);
            d.x += s * 2.28f * room(f.nostrilFlare, f.noseWidth + .25f * f.tipWidth) * ala * Smooth(0, 8, x);
            d.x += 1.85f * f.noseOffset * bulb;
        }

        // The zygoma projects anteriorly. Widen the pad at the flanks,
        // preserving its centre, and follow the fold down to the mouth.
        float crest = Bell(x - cheekX, 24) * Bell(ey + .33f * vertical - .19f * ex, 17) * faceSide;
        d.z += 4.2f * f.cheekProjection * crest * Smooth(-6, -15, ey);
        float pad = (x - cheekX + 4) / 16;
        float cheek = Smooth(13, 34, x) * Bell(y - 19, 20);
        float spread = 1.84f * pad * Bell(pad, 1.42f) * cheek * faceSide;
        d.x += s * 2.55f * room(f.cheekPadWidth, f.faceBreadth) * spread;
        // Redistribute the cheek pad over a wider/narrower footprint.
        d.z -= 1.18f * f.cheekPadWidth * Bell(pad, 1.24f) * cheek * front;
        float u = InverseLerp(wing.y, contact.y - 6, q.y);
        float foldX = Lerp(-wing.x + 1, mouthRadius + 4, u * (1.7f - .7f * u));
        float fold = Bell(y - 12, 18) * Smooth(65, 92, z) * window(y, -13, 1, 21, 37);
        d.z += 1.25f * room(f.nasolabialDepth, f.age) * fold *
               (.52f * Bell(x - foldX - 6, 6) - Bell(x - foldX, 4.8f));

        if (x < 50 && z > 53 && y > -28 && y < 32) {
            float span = x / mouthRadius;
            float oral = Smooth(53, 86, z) * Smooth(1.68f, .95f, span);
            float seal = oral * window(y, -27, -7, 4, height);
            // The outer rim follows the lip mass, avoiding a pinched
            // corner when changing both heights on a narrow mouth.
            d.y += lift * Smooth(.23f, .96f, span) * seal;
            d.x += s * spreadLip * Smooth(0, .96f, span) * seal;
            d.y += s * 1.38f * f.cornerSkew * Smooth(.22f, .96f, span) * seal;
            // Leave the contact line fixed. The two lip surfaces roll out
            // independently, with the inner returns following the outer lip.
            float lip = oral * Smooth(1, .44f, span);
            float top = lip * window(y, .6f, 6.5f, 7, height + 3);
            float bottom = lip * window(y, -19, -8, -6, -.6f);
            float high = room(f.upperLipHeight, f.lips) * top * (f.upperLipHeight > 0 ? clearance : 1);
            float low = room(f.lowerLipHeight, f.lips) * bottom;
            d.y += 1.6f * high - 1.85f * low;
            // Spread lip volume through the width and depth of the roll.
            d.y -= .19f * fullness * y * (top + bottom);
            d.z += .66f * (high + low) + .74f * fullness * (top + bottom);
            float mid = std::abs(q.x - contact.x);
            d.y += 2.15f * f.cupidsBow * clearance * top * (Bell(mid - 6.6f, 4.2f) - .90f * Bell(mid, 3.6f));
            d.z += 2.95f * f.philtrumDepth * Bell(y - height * .68f, 6.7f) *
                   Smooth(82, 99, z) * (.75f * Bell(mid - 5.7f, 3.0f) - Bell(mid, 4.1f));
        }

        // Move the crest, leaving free neck rows to the harmonic solver.
        float chin = Smooth(46, 80, z) * Bell(q.y - chinY + 4, 19);
        d.x -= s * 3.25f * room(f.chinTaper, taperAmount) * chin * Smooth(0, 19, x) * Smooth(47, 23, x);
        d.z += 4.55f * room(f.chinPad, f.projection) * Bell(x, 24) * Bell(q.y - chinY - 8, 14) * front;
        float angle = Smooth(18, 46, x) * Bell(q.y - jaw[i].y - 6, 24) * Bell(z - jaw[i].z, 29);
        d.x += s * (4.8f * jawAmount - jawBalance) * angle;
        // Let a broad ramus merge into the cheek over the full length
        // of the masseter. Avoid an abrupt notch just below the zygoma.
        float masseter = Smooth(32, 57, x) * Bell(z - 42, 25) * Bell(y - 7, 27);
        d.x += s * masseter * (2.3f * jawAmount - .48f * jawBalance);
        // Move the bend as a unit, then carry its relief along the ramus.
        // Sliding only tangentially along the jaw hides the shift in profile.
        float cornerShift = room(f.jawCornerDepth, f.jawAngle) * angle;
        d.z += 5.8f * cornerShift;
        d.y += 2.85f * cornerShift;
        d.x += s * .10f * (z - jaw[i].z) * cornerShift;
        float arc = Bell(z - 57, 24) * Smooth(6, 30, x) * Bell(q.y - chinY - 4, 20);
        d.y -= 3.15f * room(f.jawLineCurve, f.jawDrop) * arc;
        float jowl = Bell(x - 37, 15) * Bell(y + 12, 19) * Bell(z - 68, 21);
        d += Vec(1.9f * s, -2.1f, 1.3f) * (f.jowlFullness * jowl);

        if (x > 56 && z < 32) {
            float rim = Smooth(56, 74, x) * window(q.y - ear[i].y, -45, -22, 33, 55) *
                        window(z, -38, -15, 10, 32);
            float earScale = room(f.earHeight, f.ears) * rim;
            d.y += 3.55f * earScale * travel((q.y - ear[i].y - 4) / 22, 1.6f);
            // Rotate the pinna around its attachment. The second-order
            // term keeps the rim from widening as the ear turns.
            float flap = room(f.earSpread, f.ears) * rim;
            float turn = .18f * flap * Smooth(21, 1, z);
            d.x += s * turn * (12 - z - .5f * turn * (x - 63));
            d.z += turn * (x - 63 + .5f * turn * (12 - z));
            d.y -= 2.8f * room(f.earLobe, f.earHeight) * rim * Bell(q.y - lobe[i].y, 10.5f);
        }
        // Bound the combined strain while keeping independent movement
        // at the stops. The mouth and lids share the local displacement.
        smooth[k] = .001f * Vec(travel(d.x, 6.2f), travel(d.y, 6), travel(d.z, 6.5f));
        if (!foreheadShift.empty()) foreheadShift[k] = smooth[k].x - .001f * travel(d.x - foreheadX, 6.2f);
    }

    // Diffuse only the displacement here. Two simultaneous passes
    // preserve the neutral curvature and protect the dense lip and lid loops.
    vector<Vec> next;
    for (int pass = 0; pass < 2; ++pass) {
        next = smooth;
        for (int k : Data.contours) {
            Vec q = mm(k);
            float x = std::abs(q.x);
            if (x < 24 || q.z < 2 || throat.coordinate[k] < 1 || throat.boundary[k]) continue;
            float w = Smooth(24, 45, x) * Smooth(2, 27, q.z) *
                      window(q.y - contact.y, -65, -39, 29, vertical - 7);
            if (w <= 0) continue;
            Vec sum;
            float total = 0;
            for (int j : Data.neighbours[k]) {
                float weight = 1 / Max(.001f, (p[j] - p[k]).length());
                sum += weight * (smooth[j] - smooth[k]);
                total += weight;
            }
            next[k] += sum * (.72f * w / total);
        }
        smooth.swap(next);
    }
    for (int k : Data.ids) p[k] += smooth[k];

    // Use the upper tarsal rows (6..9).
    // Feather the motion into rows 5 and 10 and leave the margin free.
    if (f.lidHood != 0)
        for (int side : {-1, 1})
            for (int j = 1; j < 14; ++j) {
                float arc = Smooth(1, 5, j) * Smooth(13, 9, j);
                float hood = arc * f.lidHood * (1 - .25f * std::abs(f.lidOpening));
                // Protect a naturally low fold on a small or deep-set eye.
                float space = p[Data.Lid(side, j, 7)].y - p[Data.Lid(side, j, 4)].y;
                hood *= Smooth(.00040f, .0024f, space);
                Vec roll = hood * (hood > 0 ? Vec(0, -.00125f, .00110f) : Vec(0, -.00085f, .00080f));
                for (int r = 5; r <= 10; ++r) {
                    Vec d = roll * (r == 5 ? .45f : r == 10 ? .34f : 1.f);
                    if (hood > 0 && (r == 6 || r == 7)) {
                        float floor = p[Data.Lid(side, j, 4)].y + .00035f;
                        float cur = p[Data.Lid(side, j, r)].y + d.y;
                        if (cur < floor) d.y = floor - p[Data.Lid(side, j, r)].y;
                    }
                    p[Data.Lid(side, j, r)] += d;
                }
            }

    // Keep the inner cheek lining behind the nasal sill. It runs close
    // to the skin when a deep fold coincides with narrow nostrils.
    float narrow = Smooth(.35f, .95f, -f.noseWidth) *
                   Smooth(0, 1, std::abs(f.nostrilFlare) + std::abs(f.tipAngle));
    float groove = Smooth(0, 1, f.nasolabialDepth);
    float recess = .0019f * narrow + .0009f * groove;
    if (recess > 0)
        for (int k : {575, 576, 584, 592, 593, 601, 5347, 5348,
                      7314, 7315, 7323, 7329, 7330, 7338, 11949, 11950})
            p[k].z -= recess;

    // On very small eyes the lower tear duct can turn above the upper
    // margin. Preserve clearance through all three rows of the return.
    float small = Smooth(-.38f, -.93f, f.eyeSize) *
                  Smooth(0, 1, std::abs(f.eyeWidth) + std::abs(f.lidOpening));
    if (small > 0)
        for (int side : {-1, 1}) {
            // At the outer corner the two walls of a very small eye
            // can turn back into each other. Keep a convex bend there.
            int end = Data.Lid(side, 14, 3);
            float reach = side * (p[Data.Lid(side, 13, 3)].x - p[end].x);
            float extend = small * Max(0, reach + .00004f);
            for (int r = 0; r <= 4; ++r)
                p[Data.Lid(side, 14, r)].x += side * extend;
            for (int r = 2; r <= 4; ++r) {
                p[Data.Lid(side, 27, r)].y -= .00023f * small;
                p[Data.Lid(side, 26, r)].y -= .00015f * small;
            }
        }
}

// The HM08 head-scale-horiz pair moves the temples by about 19.6%
// of their lateral distance. Use the fitted scale only on the side
// wall. Applying it uniformly would also scale the pupil separation.
void SideWall() {
    auto &p = human.p;
    const float orbit = (p[0].y + p[6784].y) * .5f;
    const float mouth = (p[468].y + p[494].y) * .5f;
    const float height = Max(.045f, orbit - mouth);
    const float chin = p[780].y;
    const float brow = face.foreheadWidth;
    const float width = face.faceBreadth;
    const float jaw = face.jawWidth;
    vector<float> refX;
    if (brow < 0) {
        refX.resize(p.size());
        for (size_t k = 0; k < p.size(); ++k) refX[k] = std::abs(p[k].x);
    }
    for (int k : Data.ids) {
        if (throat.boundary[k] || throat.coordinate[k] < 1) continue;
        Vec &q = p[k];
        float x = std::abs(q.x);
        if (x <= .036f || q.z <= -.070f) continue;
        float y = q.y - orbit;
        float lateral = Smooth(.036f, .060f, x) * Smooth(-.070f, -.011f, q.z);
        float temple = Smooth(-.017f, .020f, y) * Smooth(.081f, .043f, y);
        float arch = Smooth(.020f, -.014f, y);
        float lower = Smooth(-.52f * height, -.99f * height, y);
        float rim = Smooth(chin - .005f, chin + .019f, q.y);
        // Support the masseter below the zygomatic arch, and carry
        // the movement to the jaw angle without moving the lip corners.
        float support = arch * rim * Lerp(.070f, .251f, lower);
        // Taper below the arch at the ear, carrying the lobe with
        // its attachment while keeping the jaw angle independent.
        float cheek = Smooth(-.003f, .028f, q.z);
        float ramus = Smooth(-.41f * height, -.95f * height, y);
        support *= Lerp(.47f, 1, Max(cheek, ramus));
        float side = width * (.175f + .09f * width * width) * arch * (1 - lower) *
                         Smooth(-.009f, .023f, q.z) +
                     jaw * (.22f + .17f * jaw * jaw) * lower * rim;
        float upper0 = temple * -.102f;
        float upper = temple * (-.102f + brow * (.28f + .40f * brow * brow));
        if (brow < 0) refX[k] = std::abs(q.x + q.x * .196f * lateral * (upper0 + support + side));
        if (!foreheadShift.empty()) {
            // Repeat the wall scale at the unwidened position.
            float still = q.x - foreheadShift[k];
            float wall = Smooth(.036f, .060f, std::abs(still)) * Smooth(-.070f, -.011f, q.z);
            float moved = q.x + q.x * .196f * lateral * (upper + support + side);
            foreheadShift[k] = moved - (still + still * .196f * wall * (upper0 + support + side));
        }
        q.x += q.x * .196f * lateral * (upper + support + side);
    }
    if (brow >= 0) return;
    // Limit excessive inward vertical concavity on the upper lateral wall
    // when foreheadWidth < 0. Symmetric passes relax meridian chord deficits
    // beyond a gentle anatomical curvature bound (2 m^-1), leaving neutral,
    // positive values, ears, below-eye geometry and convex temples intact.
    vector<int> upperNodes;
    upperNodes.reserve(700);
    for (int k : Data.ids) {
        if (throat.boundary[k] || throat.coordinate[k] < 1) continue;
        const Vec &q = p[k];
        if (std::abs(q.x) > .034f && q.z > -.072f && q.y - orbit > .014f)
            upperNodes.push_back(k);
    }
    std::sort(upperNodes.begin(), upperNodes.end(), [&](int a, int b) {
        return p[a].y != p[b].y ? p[a].y > p[b].y : a < b;
    });
    constexpr float eps = .0002f;
    constexpr float kMax = 2.f;
    constexpr float invZ2 = 1.f / (.018f * .018f);
    const int nNodes = int(upperNodes.size());
    for (int pass = 0; pass < 32; ++pass) {
        const bool rev = (pass & 1) != 0;
        for (int idx = 0; idx < nNodes; ++idx) {
            int k = upperNodes[rev ? (nNodes - 1 - idx) : idx];
            Vec &q = p[k];
            float y = q.y - orbit;
            float fade = Smooth(.014f, .030f, y) * Smooth(.034f, .052f, std::abs(q.x)) * Smooth(-.072f, -.020f, q.z);
            if (fade <= 0) continue;
            float rk = std::abs(q.x), rRefK = refX[k];
            if (rk >= rRefK) continue;
            float wA = 0, xA = 0, xAr = 0, yA = 0;
            float wB = 0, xB = 0, xBr = 0, yB = 0;
            for (int j : Data.neighbours[k]) {
                const Vec &qn = p[j];
                if (qn.x * q.x <= 0) continue;
                float dy = qn.y - q.y;
                if (std::abs(dy) <= .0015f) continue;
                float dz = qn.z - q.z;
                float w = (dy * dy / Max(1e-8f, dy * dy + dz * dz)) * std::exp(-dz * dz * invZ2);
                if (w < 1e-4f) continue;
                float rj = std::abs(qn.x), rRefJ = refX[j];
                if (dy > 0) { wA += w; xA += w * rj; xAr += w * rRefJ; yA += w * qn.y; }
                else        { wB += w; xB += w * rj; xBr += w * rRefJ; yB += w * qn.y; }
            }
            if (wA <= 1e-5f || wB <= 1e-5f) continue;
            float yyA = yA / wA, yyB = yB / wB;
            if (yyA - yyB <= .004f) continue;
            float t = Clamp01((q.y - yyB) / (yyA - yyB));
            float ch = Lerp(xB / wB, xA / wA, t);
            float chR = Lerp(xBr / wB, xAr / wA, t);
            float slack = .5f * kMax * Max(0.f, yyA - q.y) * Max(0.f, q.y - yyB);
            float allow = Max(0.f, chR - rRefK) + slack;
            float def = (ch - allow) - rk;
            if (def > 0) {
                float add = .85f * fade * (def * def / (def + eps));
                q.x = Sign(q.x) * Min(rRefK, rk + add);
            }
        }
    }
}

// Define both surfaces of the alar rim, including its hidden return.
// The wing rolls forwards and down outside the nostril. Let the cheek
// meet it along a curved groove, rather than lifting the whole base.
void AlarRim() {
    auto &p = human.p;
    for (int side : {-1, 1}) {
        const Vec wing = p[side < 0 ? 288 : 7057];
        const float spread = 1.05f + .30f * face.nostrilFlare;
        // At stronger flare the free edge turns down around the
        // lateral wall. Follow the sill, protecting a low attachment.
        const Vec sill = p[side < 0 ? 332 : 7094];
        const float descent = Smooth(.35f, .80f, face.nostrilFlare) *
                              (.0015f + .0013f * Smooth(-.002f, .003f, wing.y - sill.y));
        for (int k : Data.ids) {
            Vec &v = p[k];
            if (side * v.x <= .004f || v.z < wing.z - .012f) continue;
            float y = (v.y - wing.y) * 1000;
            if (y < -14 || y > 20) continue;
            float x = side * (v.x - wing.x) * 1000;
            if (std::abs(x) > 14) continue;
            float flank = Smooth(14, 4, std::abs(x)) * Smooth(.005f, .013f, side * v.x);
            float sweep = Smooth(-14, -2, y) * Smooth(20, 6, y);
            v.y -= descent * flank * sweep * Smooth(-.012f, -.003f, v.z - wing.z);
            float u = x + .044f * (y - 6) * (y - 6);
            float band = Smooth(-7, 0, y) * Smooth(20, 8, y) * Smooth(.004f, .010f, side * v.x) *
                         Smooth(-.012f, -.002f, v.z - wing.z) * Smooth(14, 10, std::abs(x));
            float roll = Bell(u + 1.55f, 4.4f) * Bell(y - 4.8f, 7.3f);
            float crease = Bell(u - 3.8f, 2.9f);
            float low = Bell(y - 2.3f, 4.1f);
            v += .001f * spread * band * Vec(side * 1.35f * roll, -2.2f * roll,
                                             3.15f * roll - 1.75f * crease - .85f * low * crease);
        }
    }
}

// Move the tissue between the nostrils relative to the wings.
// Include the underside and the septal walls, blending into the
// philtrum. Keep the displacement independent of the bridge angle.
void Columella() {
    float amount = face.columella;
    if (!amount) return;
    auto &p = human.p;
    const Vec base = p[317];
    const Vec tip = p[297];
    float length = Max(.008f, base.y - p[468].y);
    float drop = Min(.0038f, .22f * length) * amount;
    for (int k : Data.ids) {
        Vec &q = p[k];
        Vec d = q - base;
        if (std::abs(d.x) > .016f || d.y < -length || d.y > .026f || d.z < -.014f) continue;
        float x = std::abs(d.x - Smooth(0, .009f, d.y) * (tip.x - base.x));
        float central = Smooth(.014f, .003f, x);
        float band = Smooth(-.83f * length, 0, d.y) * Smooth(.026f, .006f, d.y);
        q.y -= drop * central * band * Smooth(-.014f, -.002f, d.z);
    }
}

// The manual proportions act on the finished silhouette. These are
// continuous spatial fields in metres, including the hidden returns of
// the eyelids and lips. Sample the landmarks before moving either side.
void Proportions() {
    if (!face.jawSquareness && !face.lowerMidfaceHeight && !face.innerEyeFold) return;
    auto &p = human.p;
    const Vec mouth = (p[468] + p[494]) * .5f;
    const Vec ducts[] = {p[Data.Lid(-1, 0, 3)], p[Data.Lid(1, 0, 3)]};
    float chin = p[780].y;
    float orbit = (ducts[0].y + ducts[1].y) * .5f;
    float jaw = Min(mouth.y - .005f, (p[1001].y + p[7695].y) * .5f);
    float span = Max(.028f, mouth.y - chin);
    float height = Max(.045f, orbit - mouth.y);
    // Reserve space for the lower lip on short chins.
    float shift = -face.lowerMidfaceHeight * Min(.006f, .145f * span);
    for (int k : Data.ids) {
        if (throat.boundary[k] || throat.coordinate[k] < 1) continue;
        Vec &v = p[k];
        Vec q = v;
        float x = std::abs(q.x), side = Sign(q.x);
        if (face.jawSquareness && q.y < orbit) {
            // A square mandible has a long, straight ramus and a
            // flatter lower border. Support the lateral mental pad
            // while moving the angle. Keep the central chin still.
            float lower = Smooth(orbit - .27f * height, mouth.y - .008f, q.y);
            float rim = Smooth(chin - .013f, chin + .009f, q.y);
            float jawSide = Smooth(.014f, .049f, x) * Smooth(-.005f, .025f, q.z);
            float load = face.jawSquareness * lower * rim * jawSide * Smooth(.096f, .067f, q.z);
            v.x += side * .0065f * load;
            v.y -= .0055f * load * Smooth(mouth.y, jaw - .004f, q.y);
            v.z += .0020f * load * Smooth(.050f, .024f, q.z);
        }
        if (shift && q.y < orbit && q.y > chin) {
            // Stretch the bridge gradually. Move the lip contact as
            // one piece, absorbing the change below the vermilion.
            float band = Smooth(orbit - .13f * height, mouth.y + .12f * height, q.y) *
                         Smooth(chin, mouth.y - .25f * span, q.y);
            v.y += shift * band * Smooth(.054f, .085f, q.z) * Smooth(.058f, .027f, x);
        }
        if (face.innerEyeFold) {
            // Round the medial aperture by bringing the upper nasal
            // wall over the duct. Fade out before the pupil and carry
            // both lid margins to the same new corner.
            Vec d = q - ducts[q.x > 0];
            float u = side * d.x;
            float fold = face.innerEyeFold * Smooth(.003f, .012f, x) *
                         Smooth(.015f, .002f, u) * Smooth(-.014f, -.003f, u) *
                         Smooth(.018f, .004f, std::abs(d.y)) * Smooth(.017f, .006f, std::abs(d.z));
            v.x += side * .0024f * fold;
            v.y += (.00085f - .22f * d.y) * fold;
            v.z += .0018f * fold * Smooth(-.006f, .003f, d.y);
        }
    }
}

// Relative projection of the brow, nasal root and lower face from
// the plane of the eyes. Carry both surfaces of the lips and nose
// together. Fade to zero across the cheek, before the ears and neck.
void FacialPlane() {
    auto &p = human.p;
    const float eye = .5f * (Lid(-1, true, 1).y + Lid(1, true, 1).y);
    const float chin = p[780].y;
    const float scale = Clamp((eye - chin) / .116f, .85f, 1.15f);
    const float male = 1 - face.sex;
    const float shift = .0042f * face.chinPad;
    Vec eyes[2];
    float aperture[2];
    for (int i : {0, 1}) {
        int side = 2 * i - 1;
        Vec upper = Lid(side, true, .5f), lower = Lid(side, false, .5f);
        eyes[i] = (upper + lower) * .5f;
        aperture[i] = (.042f + .047f * male) * Smooth(.014f, .010f, upper.y - lower.y) *
                      Smooth(-1, -.32f, face.lidOpening);
    }
    const float tissue = .55f * face.cheekVolume + .45f * face.fullness;
    for (int k : Data.ids) {
        Vec &v = p[k];
        if (v.z <= .018f || throat.coordinate[k] < 1 || throat.boundary[k]) continue;
        float x = std::abs(v.x);
        float y = (v.y - eye) / scale;
        float front = Smooth(.018f, .071f, v.z);
        float jaw = Smooth(-.007f, -.067f, y);
        float ridge = Smooth(.029f, .009f, x);
        float midline = Smooth(.064f, .015f, x);
        float brow = Smooth(-.004f, .019f, y) * Smooth(.090f, .040f, y);
        float bridge = Smooth(.041f, .015f, y);
        float orbital = Smooth(.012f, .024f, x) * Smooth(.060f, .042f, x) *
                        Smooth(.027f, .010f, std::abs(y));
        float central = Lerp(ridge, midline, jaw);
        float projection = (.00375f + .00185f * male) *
                           (central * bridge + .86f * midline * brow * (1 - central * bridge));
        // Scale the whole fold, including the deep return, about the
        // centre of the opening. Retain the user's narrow and wide stops.
        int side = v.x > 0;
        Vec d = v - eyes[side];
        float orbit = Smooth(.027f, .014f, std::abs(d.x)) * Smooth(.024f, .009f, std::abs(d.y));
        v.y += aperture[side] * d.y * orbit * Smooth(.047f, .016f, std::abs(d.z));
        // The cheek and fullness morphs mostly change lateral width.
        // Carry a change of tissue depth below the cheekbone, fading
        // before the lip returns and the angle of the mandible.
        float pad = Bell((x - .045f) / scale, .026f) * Bell(y + .052f, .030f);
        float buccal = Smooth(.021f, .043f, x) * Smooth(.028f, .065f, v.z);
        v.z += .0048f * tissue * pad * buccal;

        // Roll the base of the mental pad back as the front advances.
        // Fade before the labiomental crease and the jaw angles.
        float base = Smooth(.018f, .003f, (v.y - chin) / scale);
        v.z -= shift * base * Smooth(.037f, .010f, x) * Smooth(.036f, .070f, v.z);
        v.z += front * scale * (projection - (.0009f + .00048f * male) * orbital);
    }
}

// Redistribute curvature in two sparse HM08 fans. Keep the central
// height, head width and profile depth. Only vertical positions move.
void RoundRims() {
    auto &p = human.p;
    // Keep the original lower extent if a side of the crest
    // protrudes below the centre.
    p[780].y = Min(p[780].y, Min(p[744].y, p[7464].y));
    float room = Max(0, p[747].y - p[780].y - .00065f);
    for (int side : {0, 1}) {
        // Redistribute the high point of the helix across its two
        // supporting rows. Their source IDs have different mirror offsets.
        int rim = side ? 12012 : 5413, rear = side ? 12015 : 5416;
        int outer = side ? 12034 : 5435, front = side ? 12014 : 5415;
        int root = side ? 12322 : 5725, back = side ? 12321 : 5724;
        float peak = p[rim].y - .25f * (p[rear].y + p[outer].y + p[front].y + p[root].y);
        // A strongly turned ear presents the side wall instead.
        int edge = side ? 12037 : 5438;
        float wrap = Max(Smooth(-.00045f, .00035f, std::abs(p[edge].x) - std::abs(p[outer].x)),
                         Smooth(0, .0008f, p[rim].y - p[rear].y));
        float arc = Clamp(peak, 0, .0038f) * wrap;
        p[rim].y -= .54f * arc;
        // Keep the return below the crest even when the ear turns away.
        float roll = Clamp(p[rear].y - p[rim].y + .00085f, 0, .55f * arc);
        p[rear].y -= .11f * arc + .63f * roll;
        p[outer].y -= .10f * arc;
        p[front].y -= .08f * arc;
        p[edge].y -= .12f * arc + .21f * roll;
        p[root].y += .42f * arc;
        p[back].y += .39f * arc - .18f * roll;

        // At the transition to the faired jaw the two lateral points
        // can sit below the local quadratic. Share the excess with the
        // following crest node and the forward row of the mental pad.
        Vec &a = p[side ? 7464 : 744], &b = p[side ? 7466 : 746];
        Vec &c = p[side ? 7448 : 726];
        float t = Clamp01(std::abs(a.x) / Max(.005f, std::abs(b.x)));
        float sag = Lerp(p[780].y, b.y, t * t) - a.y;
        float limit = Min(.001f, Min(.45f * (b.y - a.y), .50f * (c.y - a.y)));
        float d = Max(0, Min(limit, sag)) * Smooth(.00045f, .0011f, c.y - p[780].y);
        a.y += .87f * d;
        b.y -= .32f * d;
        c.y -= .52f * d;
        p[747].y -= Min(.35f * d, .50f * room);
        p[side ? 7449 : 727].y += .20f * d;
    }
}

// Protect the contours after both the packed morphs and the local edits.
// This also covers a single edit on an otherwise unmoved HM08 base.
void FairContours() {
    auto &p = human.p;
    const Vec base = p[317], contact = (p[468] + p[494]) * .5f;
    // On a shallow bridge, small negative edits of the root, dorsum
    // and tip can consume the remaining projection together. Measure
    // the reach from the upper lid margins and distribute support up
    // the whole nasal ridge. Keep a positive slope through the stops.
    const Vec orbit = (p[0] + p[6784]) * .5f;
    const Vec tip = p[297], root = p[169];
    float reach = tip.z - orbit.z;
    float shortfall = Max(0, .020f - reach);
    if (shortfall > 0) {
        float support = .0055f * std::tanh(shortfall * 135);
        for (int k : Data.ids) {
            Vec q = p[k];
            if (q.y < base.y - .011f || q.y > root.y + .024f || q.z < tip.z - .035f) continue;
            float t = InverseLerp(root.y, tip.y, q.y);
            float x = q.x - Lerp(root.x, tip.x, t);
            float ridge = Lerp(.68f, 1, t) * Bell(x, .011f) * Smooth(root.y + .024f, root.y, q.y);
            float front = Smooth(tip.z - .035f, tip.z - .014f, q.z);
            float bulb = Smooth(base.y - .011f, tip.y, q.y);
            float tilt = .36f * Bell(q.y - tip.y, .009f);
            p[k] += Vec(0, tilt, 1) * (support * ridge * front * bulb);
        }
    }

    // Rotate a compressed alar return away from the sill. Use a shear
    // so the inside follows the outside without flipping the fold.
    float reveal = (p[348].y - p[332].y) * 1000;
    float depth = Max(5, (p[348].z - p[332].z) * 1000);
    float slope = Min(.64f, Max(0, 3.22f - reveal) / depth);
    // The roof can be open behind a low tip, but hidden by the
    // anterior lip of the ala. Roll the tip and the external rim
    // together if the front edge descends over the opening.
    float overhang = Smooth(.004f, -.001f, p[297].y - p[348].y);
    slope = Max(slope, .49f * overhang);
    if (slope > 0)
        for (int k : Data.ids) {
            Vec q = (p[k] - base) * 1000;
            float x = std::abs(q.x);
            if (x > 27 || q.y < -13 || q.y > 28 || q.z < -20) continue;
            float nasal = Smooth(27, 13, x) * Smooth(-13, -3, q.y) * Smooth(28, 10, q.y);
            float ramp = 9 * std::tanh((q.z + 4) / 9);
            p[k].y += .001f * slope * nasal * Smooth(-20, -10, q.z) * ramp;
        }

    // A concavity between the mental pad and the angle reads as a
    // second corner. Measure the rise above a quadratic arch on the
    // underlying crest. Spread the excess over the adjacent soft tissue.
    float span = Clamp(before[920].x / Min(-.025f, before[740].x), 0, 1);
    float rise = before[920].y - before[780].y;
    float notch = 1000 * (rise - span * span * (before[740].y - before[780].y));
    float pad = 4.6f * std::tanh(Max(0, notch) * .28f);
    if (pad > 0)
        for (int k : Data.contours) {
            if (throat.coordinate[k] < 1 || throat.boundary[k]) continue;
            Vec q = p[k] * 1000;
            float x = std::abs(q.x);
            if (x < 4 || x > 60 || q.z < 18 || q.y > contact.y * 1000) continue;
            float band = Bell(x - 27, 21) * Smooth(4, 15, x) * Smooth(60, 40, x);
            float jaw = Smooth(18, 45, q.z) * Smooth(114, 88, q.z);
            float low = Smooth(-6, -28, q.y - contact.y * 1000);
            p[k] += Vec(.48f * Sign(q.x), -1, .22f) * (.001f * pad * jaw * band * low);
        }

    Proportions();
    SideWall();
    AlarRim();
    Columella();
    // Treat the sparse jaw fans on both sides alike. A reverse pass
    // after each diffusion limits shrinkage of the lower cheek.
    struct Sample { int node; float blend; };
    vector<Sample> active;
    for (int k : Data.contours) {
        Vec q = p[k] * 1000;
        float x = std::abs(q.x), y = q.y - contact.y * 1000;
        if (x < 8 || q.z < -12 || throat.coordinate[k] < 1 || throat.boundary[k]) continue;
        float w = Smooth(8, 24, x) * Smooth(-12, 14, q.z) * Smooth(106, 75, q.z) *
                  Smooth(-68, -40, y) * Smooth(40, 4, y);
        if (w <= 0) continue;
        active.push_back({k, w});
    }
    for (int pass = 0; pass < 8; ++pass)
        for (float step : {.79f, -.48f}) {
            for (auto [k, blend] : active) {
                Vec sum;
                float total = 0;
                for (int j : Data.neighbours[k]) {
                    Vec edge = p[j] - p[k];
                    float weight = 1 / Max(.001f, edge.length());
                    sum += weight * edge;
                    total += weight;
                }
                smooth[k] = sum * (step * blend / total);
            }
            for (auto point : active) p[point.node] += smooth[point.node];
        }
    RoundRims();
}

// Move the vermilion towards the contact arc. Use the same monotone
// mapping through the internal returns. The two inner edges stay apart.
void PressLips() {
    float pressure = face.lipPress;
    if (pressure == 0) return;
    auto &p = human.p;
    Vec centre = (p[468] + p[494]) * .5f;
    Vec corners[] = {p[379], p[7139]};
    for (int k : Data.ids) {
        Vec &q = p[k];
        float dx = q.x - centre.x;
        Vec corner = corners[dx > 0];
        float span = std::abs(dx) / Max(.014f, std::abs(corner.x - centre.x));
        float y = q.y - Lerp(centre.y, corner.y, Smooth(.2f, 1, span));
        if (span >= 1.4f || std::abs(y) >= .022f || q.z < .058f) continue;
        float oral = Smooth(1.4f, .64f, span) * Smooth(.058f, .086f, q.z);
        float band = Smooth(.022f, .0075f, std::abs(y));
        float amount = pressure * (pressure > 0 ? .52f : .26f);
        q.y -= amount * y * oral * band;
        q.z -= amount * .0045f * oral * band;
    }
}
