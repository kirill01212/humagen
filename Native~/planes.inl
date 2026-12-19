// Work in millimetres on the registered HM08 head. Apply the change of
// proportions after fitting, so it cannot feed back into the throat solve.
void AdultPlanes() {
    const auto &f = face;
    auto &p = human.p;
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
        auto w = nodeWeight[k];
        if (w.boneIndex0 != int(J::Head) || w.weight0 != 1) continue;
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

    // Redistribute the change in slope where the densely sampled
    // chin meets the sparse long edges below the ramus. The mask
    // fades out towards the lips and excludes all neck-bound nodes.
    for (int pass = 0; pass < 4; ++pass) {
        for (int k : Data.contours) {
            auto q = p[k] * 1000;
            float x = std::abs(q.x);
            if (q.y > lipY + 27 || q.z < 12 || x < 11 || q.z > 92) continue;
            auto w = nodeWeight[k];
            if (w.boneIndex0 != int(J::Head) || w.weight0 != 1) continue;
            float edge = Smooth(12, 33, q.z) * Smooth(92, 72, q.z) * Smooth(11, 35, x);
            float strength = edge * Smooth(lipY + 27, lipY - 11, q.y);
            if (strength == 0) continue;
            Vec sum;
            float total = 0;
            for (int adj : Data.neighbours[k]) {
                Vec offset = p[adj] - p[k];
                float inv = 1 / Max(.001f, offset.length());
                sum += inv * offset;
                total += inv;
            }
            smooth[k] = sum * (strength * .54f / total);
        }
        for (int k : Data.contours) {
            p[k] += smooth[k];
            smooth[k] = Vec{};
        }
    }
}
