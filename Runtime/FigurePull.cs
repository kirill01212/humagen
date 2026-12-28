using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal const float SideTravel = .0288f;

        internal sealed partial class Tailor
        {
            // The outer crest and the neighbouring sections lose thickness
            // at different rates. Rebuild the crest along the oblique fold,
            // and return the two flanks towards the joint according to their
            // skinning weights. Leave the cuff and hand completely free.
            Vector3 Fold(Vector3 offset, int side, float balance, float compression)
            {
                float x = side * offset.x / rig.ArmScale;
                float t = Mathf.Abs(x);
                if (t >= .226f) return Vector3.zero;
                float g = rig.ArmGirth;
                float forearm = Smooth(.180f, .127f, x);
                float inner = Mathf.Clamp01((offset.z - .012f * rig.ArmScale) / (.049f * g));
                float contact = Smooth(.226f, .085f, t) * (.4f + .6f * Smooth(0, .032f, t));
                float outer = Smooth(0, .020f * g, -offset.z);
                float u = t / .042f;
                float depth = g * forearm * (.032f * compression * contact * inner + .022f * outer * Mathf.Exp(-u * u));

                float taper = Smooth(-.185f, -.065f, x) * Smooth(.165f, .078f, x);
                // The forearm contracts farther from the joint than the
                // humerus. Restore its flank separately from the elbow tip.
                // Share the displacement along the two shafts and across
                // the lateral surfaces rather than extending the tip.
                float r = t / .032f;
                float height = .003f + .027f * Mathf.Exp(-r * r) + .025f * Smooth(.032f, .078f, x);
                float face = offset.z / g + .30f * offset.y / g;
                float support = g * taper * height * Smooth(.020f, -.020f, face);
                float along = -.024f * g * taper * balance * Smooth(.024f, -.012f, face);
                float lateral = .14f * offset.y * taper * Smooth(.030f, 0, face);
                // The two flanks move towards each other along the bones.
                // Keep the displacement off the tip and the inside crease.
                float shear = Mathf.Exp(-x * x / (.035f * .035f)) * Smooth(.001f, -.023f, face)
                    * Smooth(.010f, .025f, Mathf.Abs(offset.y) / g);
                along += .070f * g * balance * shear;
                return new Vector3(side * along, lateral - .30f * support + .056f * shear * offset.y,
                    -depth - support + .056f * shear * offset.z);
            }

            // Measure the inside of the fold in the spread mesh. The space available in
            // the fold depends on forearm thickness relative to bone length.
            float FoldCompression(Vector3[] points, Vector3 centre, int side)
            {
                float radius = 0;
                foreach (var entry in remap)
                {
                    var d = points[entry.Value] - centre;
                    float along = side * d.x / rig.ArmScale;
                    if (along > .020f && along < .090f) radius = Mathf.Max(radius, d.z);
                }
                float reach = radius / rig.ArmScale;
                return Smooth(.043f, .066f, reach) * Mathf.Lerp(.62f, 1, Smooth(.061f, .086f, reach));
            }

            // Just under the socket the side wall is already stretched by
            // elevation. Spread the load further around the ribs there and
            // slide the posterior skin tangentially towards the flank.
            Vector3 BackSlide(Vector3 point, int side)
            {
                float span = rig.Bind[8].x;
                float depth = (rig.ShoulderY - point.y) / (rig.ShoulderY - rig.Bind[0].y);
                if (depth <= .215f || depth >= .68f || point.z >= -.005f) return Vector3.zero;
                float extent = Mathf.Lerp(.135f, .25f, Smooth(.345f, .275f, depth));
                float rear = Smooth(-.005f, -extent * span, point.z);
                float flank = Smooth(.22f, .815f, Mathf.Abs(point.x) / span);
                float vertical = Smooth(.215f, .315f, depth) * Smooth(.68f, .47f, depth);
                float wrap = .23f * Smooth(.455f, .30f, depth) * Smooth(.70f, .15f, -point.z / span);
                return new Vector3(side, 0, wrap) * (.14f * span * rear * flank * vertical);
            }

            // The upper rear ribs follow the shoulder before the lower flank
            // widens. Spread the load across the ribs and taper it beneath
            // the moving axilla, clear of the medial fold and the arm.
            Vector3 UpperBack(Vector3 point, int side)
            {
                float span = rig.Bind[8].x;
                float depth = (rig.ShoulderY - point.y) / (rig.ShoulderY - rig.Bind[0].y);
                float flank = Smooth(.28f, .68f, Mathf.Abs(point.x) / span);
                float band = Smooth(.20f, .30f, depth) * Smooth(.44f, .34f, depth);
                float rear = Smooth(-.005f, -Mathf.Max(.033f, .034f * rig.ArmGirth), point.z);
                float travel = Mathf.Min(.20f * span, .028f * rig.ArmGirth);
                return new Vector3(side * travel * flank * band * rear, 0, 0);
            }

            // In the raised pose the skin between the chest and humerus
            // rotates through a smaller angle than the outside of the arm.
            // Separate the two sides of the medial fold and carry the outer
            // deltoid around the socket, tapering into the unchanged shaft.
            Vector3 Deltoid(Vector3 p, int side, float arm)
            {
                float g = rig.ArmGirth;
                float x = side * p.x / rig.ArmScale;
                float y = p.y / g, z = p.z / g;
                float medial = Smooth(-.083f, -.041f, x) * Smooth(.142f, .035f, x)
                    * Smooth(-.051f, -.004f, y) * Smooth(-.075f, -.036f, z)
                    * Smooth(.143f, .092f, z) * Smooth(.28f, .94f, arm);
                float outer = Smooth(-.080f, .017f, x) * Smooth(.165f, .045f, x)
                    * Smooth(0, .057f, -y) * Smooth(.056f, .026f, z)
                    * Smooth(-.084f, -.034f, z) * Smooth(.15f, .57f, arm);

                // Invert the transverse part of the blended skin matrix
                // at a representative 74 degree rotation from the spread
                // pose. This keeps the slide lateral across mixed weights.
                float c = 1 - .72f * arm, s = .96f * arm;
                float slide = .010f * rig.Dims.Height * medial;
                // Roll slightly up the humerus instead of pulling the
                // lowermost edge of the cap straight out into a corner.
                float shoulder = .035f * outer;
                float shaft = .041f * Smooth(-.080f, .017f, x) * Smooth(.165f, .052f, x)
                    * Smooth(.004f, .057f, -y) * Smooth(.078f, .014f, z)
                    * Smooth(-.119f, -.020f, z) * Smooth(.15f, .57f, arm);
                float transfer = Smooth(-.005f, .034f, x);
                float roll = g * Mathf.Lerp(shoulder, shaft, transfer);
                // Behind the joint the upper arm folds onto the torso
                // as the socket descends. Let its rear edge ride up over
                // the shoulder, retaining the depth of the posterior cap.
                float back = g * Smooth(-.085f, -.018f, x) * Smooth(.165f, .016f, x)
                    * Smooth(-.042f, -.006f, y) * Smooth(.054f, .020f, y)
                    * Smooth(-.038f, -.080f, z) * Smooth(.12f, .65f, arm);
                float lateral = slide + roll + .002f * back;
                float rise = g * Mathf.Lerp(.20f * shoulder, .30f * shaft, transfer) + .005f * back;
                float inverse = 1 / (c * c + s * s);
                return new Vector3(side * (c * lateral + s * rise) * inverse,
                    (c * rise - s * lateral) * inverse,
                    -.25f * slide * Smooth(.030f, .080f, z) * Smooth(.10f, .075f, z) - .001f * back);
            }

            // When the raised arm clears the head, distribute support
            // across the moving shaft and the mixed chest/arm strip.
            // The medial edge turns onto the shaft before the lateral one.
            Vector3 ElevatedAxilla(Vector3 p, int side, float arm, float clearance)
            {
                float g = rig.ArmGirth;
                float x = side * p.x / rig.ArmScale;
                float y = p.y / g, z = p.z / g;
                float medial = Smooth(-.016f, .022f, y + .45f * z);
                float shaft = Smooth(.020f, .106f - .032f * medial, x)
                    * Smooth(.214f - .060f * medial, .092f - .015f * medial, x)
                    * Smooth(.47f, .97f, arm);
                float ribs = Smooth(.09f, .28f, arm) * Smooth(.58f, .25f, arm)
                    * Smooth(-.015f, -.070f, y) * Smooth(-.040f, .010f, x);

                // Let the inside roll down around the socket. Bring the
                // anterior fold forward so it clears the moving arm.
                float fold = Smooth(-.060f, .005f, x) * Smooth(.080f, .012f, x)
                    * Smooth(0, .32f, arm) * Smooth(-.056f, 0, y + .40f * z);
                float front = fold * Smooth(-.016f, .032f, z) * Smooth(1, .78f, arm);
                float lip = Smooth(-.045f, .015f, x) * Smooth(.096f, .040f, x)
                    * Smooth(0, .70f, arm) * Smooth(.012f, -.028f, y)
                    * Smooth(-.10f, -.050f, y) * Smooth(-.010f, .050f, z);
                float slide = (.018f - .002f * medial) * shaft + .010f * ribs - .010f * front + .013f * lip;
                float drop = .014f * fold * Smooth(-.025f, .012f, y);
                var offset = Unrotate(slide, -drop, 1 - .72f * arm, .96f * arm);
                var close = g * new Vector3(side * offset.x, offset.y, .008f * front + .004f * lip);
                if (clearance <= 0) return close;

                // A socket outside the rib wall still needs support at
                // the medial root. Ease it off on the free shaft and
                // distribute the lower edge across the flank.
                float outer = Smooth(0, -.042f, y) * Smooth(.055f, .015f, z) * Smooth(-.095f, -.060f, z);
                float shared = Smooth(.13f, .53f, arm) * Smooth(1, .67f, arm);
                float free = Smooth(0, .035f, y) * Smooth(.74f, .98f, arm) * Smooth(-.020f, .050f, x);
                var wide = Deltoid(p, side, arm) * (1 - .36f * shared * outer - .68f * free)
                    + close * (.58f * Smooth(.55f, .29f, arm) * outer);
                return Vector3.Lerp(close, wide, clearance);
            }

            // Convert a displacement in the raised pose to a delta in the
            // spread mesh. The two terms are the diagonal and off-diagonal
            // entries of a chest/humerus blend in the plane of rotation.
            static Vector2 Unrotate(float x, float y, float c, float s)
            {
                return new Vector2(c * x + s * y, c * y - s * x) / (c * c + s * s);
            }

            Vector3 RaisedArc(Vector3 p, int side, float arm)
            {
                float g = rig.ArmGirth;
                float x = side * p.x / rig.ArmScale, y = p.y / g, z = p.z / g;
                // Share the socket descent across the medial fold. Bound
                // the travel by local thickness on long, slender arms.
                float upper = Smooth(-.020f, .026f, y);
                float travel = Mathf.Min(.032f * rig.Dims.Height, .043f * g);
                float ride = travel * upper * Mathf.Sqrt(arm) * Smooth(-.075f, -.028f, x)
                    * Smooth(.181f, .008f, x) * Smooth(-.090f, -.032f, z) * Smooth(.100f, .046f, z);
                float root = .009f * g * upper * Smooth(.025f, .45f, arm) * Smooth(-.075f, -.042f, x)
                    * Smooth(.078f, -.012f, x) * Smooth(-.046f, -.015f, z) * Smooth(.054f, .024f, z);
                float turn = -.22f + .33f * Smooth(.032f, -.017f, x) * Smooth(.048f, .022f, z);
                float width = rig.Bind[8].x / rig.Dims.Height, thickness = g / rig.Dims.Height;
                // A close-set socket leaves less space for the medial fold.
                // Roll it onto the shaft instead of widening the upper arm.
                float carry = 1 - .30f * Smooth(.115f, .095f, width) * Smooth(.45f, .62f, thickness)
                    * Smooth(1, .54f, arm);
                float roll = .335f - .205f * Smooth(.116f, .144f, width) - .105f * Smooth(.57f, .39f, thickness);
                float lateral = carry * (ride * turn + .06f * root) + roll * ride * Smooth(-.042f, .026f, x);
                var inner = Unrotate(lateral, carry * (ride + root), 1 - .75f * arm, .968f * arm);

                // Quadratic transfer from the rib wall through the mixed
                // strip to the shaft. Carry the two ends past the corner
                // to spread curvature along the outside of the cap.
                float band = g * Smooth(-.025f, .040f, x) * Smooth(.165f, .105f, x)
                    * Smooth(.001f, .038f, -y) * Smooth(.051f, .008f, z)
                    * Smooth(-.110f, -.044f, z) * Smooth(.12f, .44f, arm);
                float chest = (1 - arm) * (1 - arm), shared = 4 * arm * (1 - arm), shaft = arm * arm;
                float end = Smooth(.056f, .12f, x), rear = Smooth(-.005f, -.052f, z);
                float across = .005f * chest - .013f * shared + .008f * shaft - .001f * end - .004f * rear;
                float along = -.007f * chest - .003f * shared + .008f * shaft - .007f * (end + rear);
                var shift = inner + band * Unrotate(across, along, 1 - .72f * arm, .96f * arm);
                // Pass the change of tangent through the two sides of the
                // mixed strip and transfer the displaced tissue rearwards.
                float socket = Smooth(.20f, .50f, arm) * Smooth(.79f, .50f, arm);
                float shoulder = Smooth(.52f, .76f, arm) * Smooth(.97f, .78f, arm);
                float bend = .001f * (socket - 2 * shoulder) - .0047f * shaft * Smooth(.024f, .080f, x);
                shift += band * Unrotate(bend, .001f * shoulder, 1 - .75f * arm, .968f * arm);
                float posterior = .0055f * g * arm * Smooth(-.028f, .057f, x)
                    * Smooth(.172f, .104f, x) * Smooth(-.023f, -.066f, z);
                // On a broad shoulder the back of the socket is exposed
                // well before the upper arm crosses it in projection.
                // Let that strip slide medially along the scapular ridge.
                float ridge = .012f * g * Smooth(.102f, .145f, width) * Smooth(0, .31f, arm)
                    * Smooth(-.113f, -.036f, x) * Smooth(-.016f, -.055f, x)
                    * Smooth(-.080f, -.015f, y) * Smooth(.090f, .044f, y)
                    * Smooth(-.003f, -.052f, z) * Smooth(-.142f, -.095f, z);
                shift += Unrotate(-.32f * ridge, ridge, 1 - .75f * arm, .968f * arm);
                float depth = carry * (.016f * ride + .010f * root) - .25f * ridge - posterior;
                return new Vector3(side * shift.x, shift.y, depth);
            }

            // Carry the whole proximal section forward. On its posterior
            // side, taper at the insertion where the arm meets the back.
            Vector3 ReachSocket(Vector3 p, int side, float arm, float bias, float relief)
            {
                float g = rig.ArmGirth;
                float x = side * p.x / rig.ArmScale, y = p.y / g, z = p.z / g;
                float under = (.014f * g - .27f * bias) * TricepsRoot(x, y, z, arm);
                if (relief > 0)
                {
                    // The forward reach props up the long head of the triceps.
                    // When flexion also supports the section, let the free shaft
                    // yield on both sides without moving the cap or the crease.
                    float band = Smooth(.055f, .110f, x) * Smooth(.212f, .185f, x);
                    float belly = Bell(x - .158f, .036f) * Smooth(.010f, .036f, y) * Smooth(-.020f, 0, z);
                    return Vector3.up * (relief * arm * band * (.60f * under - .0038f * g * belly));
                }
                float free = Smooth(-.063f, -.024f, x);
                float front = Mathf.Lerp(free, 1, Smooth(.016f, .052f, z));
                float zone = Mathf.Lerp(Smooth(-.049f, .010f, z), 1, Smooth(0, .058f, x));
                zone *= 1 - Smooth(-.022f, -.085f, y) * Smooth(.035f, .064f, z) * Smooth(.77f, .27f, arm);
                float k = g * arm * zone * front * Smooth(-.075f, -.012f, side * p.x / g) * Smooth(.22f, .070f, x);
                var shift = Unrotate(.022f, .026f, 1 - .83f * arm, .985f * arm);
                // Return the excess length along the shaft as the
                // insertion travels. Keep both ends of the arm fixed.
                float recoil = .0075f * g * arm * Smooth(.025f, .105f, x) * Smooth(.214f, .130f, x);
                // A deep posterior ridge otherwise catches on the moving arm.
                // Carry it partway forward and spread it into the free shaft.
                float rear = g * Smooth(.19f, .76f, arm) * Smooth(-.072f, -.013f, x)
                    * Smooth(.168f, .038f, x) * Smooth(-.115f, -.026f, y) * Smooth(-.056f, -.129f, z);
                float wrap = bias * Smooth(.31f, .87f, arm) * Smooth(.004f, .066f, x)
                    * Smooth(.195f, .061f, x) * Smooth(.028f, -.022f, y) * Smooth(.050f, -.032f, z);
                return new Vector3(side * (k * shift.x - recoil + .012f * rear),
                    .018f * k - .009f * rear - under - .78f * wrap,
                    k * shift.y + .032f * rear - .43f * wrap);
            }

            // The posterior medial surface spans the shoulder and the
            // triceps. Keep its support independent of the crown falloff.
            static float TricepsRoot(float x, float y, float z, float arm) =>
                Smooth(.16f, .80f, arm) * Smooth(.006f, .135f, x) * Smooth(.212f, .081f, x)
                * Smooth(.018f, -.034f, y) * Smooth(.034f, -.025f, z);

            // When the nearly extended arm passes the ribs, the hanging
            // contour may lie substantially medial to its bone. Let the
            // outside follow the compressed surface and redistribute some
            // of the proximal tissue in depth. Stop before the wrist blend.
            Vector3 SideContact(Vector3 offset, int side, float arm, bool pivot)
            {
                float x = side * offset.x / rig.ArmScale;
                float y = offset.y / rig.ArmGirth, z = offset.z / rig.ArmGirth;
                float length = Smooth(.020f, .152f, x) * Smooth(.443f, .400f, x);
                float tissue = SideTravel * rig.ArmGirth * length * Smooth(.30f, .80f, arm)
                    * Smooth(.090f, .045f, z);
                // Turn the common translation from (1,0) to (.6,-.8)
                // in the spread YZ plane as the forearm clears the ribs.
                if (pivot) return new Vector3(0, -.4f, -.8f) * (tissue * Smooth(.155f, .240f, x));
                float lateral = .62f + .38f * Smooth(.065f, -.040f, y);
                float wrap = 4.5f * (z + .008f) * Smooth(.445f, .370f, x);
                // The sides of the elbow and the forearm move together.
                // Keep the posterior crest between them from lagging as
                // the extended arm approaches the torso.
                float elbow = (rig.Bind[8].y - rig.Bind[9].y) / rig.ArmScale;
                float r = (x - elbow) / .030f;
                float crest = .16f * SideTravel * rig.ArmGirth * Smooth(.005f, -.024f, z) * Mathf.Exp(-r * r);
                return new Vector3(0, tissue * lateral, tissue * wrap - crest);
            }

            // Height above the socket in the spread mesh. A paraboloid
            // discounts high points away from the joint (neck and shaft)
            // without depending on a particular edge loop or vertex count.
            float CrownAllowance(Vector3[] points, int upper, Vector3 shaft, out float bias)
            {
                float height = 0, outer = 0, inner = 0;
                foreach (int k in remap.Values)
                {
                    if (k < seam) continue;
                    var d = (points[k] - rig.Bind[upper]) / rig.ArmGirth;
                    float level = d.y - (d.x * d.x + d.z * d.z) / .075f;
                    height = Mathf.Max(height, level);
                    // Estimate how far the upper arm section sits off the
                    // shaft. A deep, high section can hollow out underneath
                    // when the humerus rolls forward in flexion.
                    if (influences[k].boneIndex0 != upper) continue;
                    float t = Vector3.Dot(points[k] - rig.Bind[upper], shaft) / shaft.sqrMagnitude;
                    float y = d.y - t * shaft.y / rig.ArmGirth;
                    float penalty = 1.5f * (t - .37f) * (t - .37f);
                    outer = Mathf.Max(outer, y - penalty);
                    inner = Mathf.Max(inner, -y - penalty);
                }
                bias = rig.ArmGirth * Mathf.Clamp(.5f * (outer - inner), 0, .018f);
                return Mathf.Clamp(.050f - height, 0, .018f);
            }

            // As the arm draws down, the inferior angle turns towards
            // the spine and the blade re-seats against the curved rib wall.
            // Carry the lower fibres farther than the root of the spine.
            Vector3 RetractBlade(Vector3 p, int side, float arm, float tone)
            {
                float span = rig.Bind[8].x;
                float x = 1 + side * p.x / span;
                float y = -p.y / rig.Dims.Height;
                float low = Smooth(-.012f, .070f, y);
                float back = Smooth(-.036f, -.074f, p.z / rig.ArmGirth);
                float edge = x - .15f * (1 - low);
                float lateral = Smooth(.09f, .41f, edge) * Smooth(.95f, .50f, x);
                float blade = lateral * back * Smooth(-.032f, .008f, y) * Smooth(.122f, .063f, y)
                    * Smooth(.46f, .08f, arm);
                // Tilt about the scapular spine, letting the lateral edge
                // settle forward as the medial edge rolls posteriorly.
                float tilt = (Smooth(.67f, .25f, edge) - .43f) * Smooth(-.023f, .009f, y) * Smooth(.081f, .032f, y);
                return blade * new Vector3(-side * span * (.016f + .042f * low),
                    -.003f * rig.Dims.Height, -.022f * tone * rig.ArmGirth * tilt);
            }

            // Redistribute the deep posterior cap as the humerus rolls
            // forward. The lateral surface in the spread mesh (+Y) rotates
            // outwards, so take the crest a little towards the socket too.
            Vector3 LoadedCap(Vector3 offset, int side, float arm, bool oblique, float allowance, float tone)
            {
                float g = rig.ArmGirth;
                float x = side * offset.x / rig.ArmScale, y = offset.y / g, z = offset.z / g;
                // Across the acromion the humeral weight falls much faster
                // than the silhouette. Carry the top into the trapezius
                // over the joint radius, leaving the neck and axilla free.
                float shallow = Smooth(0, .020f, allowance);
                float top = .86f * shallow * Smooth(-.008f, .030f, y) * Smooth(.036f, 0, z);
                float span = rig.Bind[8].x;
                float bridge = Smooth(-Mathf.Min(.1f, .59f * span / rig.ArmScale), 0, x);
                float root = Smooth(-.095f, -.029f, x) * Smooth(0, .64f, arm);
                float band = Mathf.Lerp(root, bridge, top) * Smooth(.145f, .01f, x)
                    * Smooth(.105f, .075f, y);
                // Keep the front of the medial fold clear as the arm comes across.
                band *= 1 - Smooth(0, .042f, z) * Smooth(.009f, -.025f, x);
                float crest = Smooth(-.043f, .041f - .55f * allowance, y) * Smooth(.105f, .030f, z);
                float posterior = Smooth(-.025f, -.110f, z) * Smooth(-.106f, -.043f, y);
                float radius = band * g * (.54f + .55f * tone);
                // At low crown height the medial arch has less room
                // to rotate into view. Keep that support near the socket.
                float arch = Smooth(.071f, .004f, Mathf.Abs(x + .012f)) * Smooth(.060f, .012f, z);
                float lift = allowance * (.56f + (oblique ? .28f : .96f) * arch);
                // Roll a full cap over the joint, tapering towards the
                // collar instead of leaving a high, flat medial edge.
                float rounded = Smooth(-.082f, -.026f, x) * Smooth(.123f, -.018f, x);
                lift += (1 - shallow) * (.014f * rounded - .008f) * Smooth(.075f, -.002f, z);
                float rise = ((oblique ? .034f : .023f) + lift) * crest
                    + .019f * posterior * (1 - crest);
                float roll = ((oblique ? .021f : .011f) + .28f * allowance) * crest
                    * Mathf.Lerp(1, arm, shallow);
                // As the lateral head rolls, carry its posterior edge
                // proximally. The underside gives way to the triceps.
                float wrap = Smooth(.07f, -.025f, x) * Smooth(-.026f, -.071f, z);
                float depth = posterior * (.020f - .012f * wrap * crest)
                    - .009f * Smooth(.016f, .075f, z) * crest;
                // Rotation already lifts the medial cap as the arm comes
                // down. Taper the residual at the trapezius insertion.
                float insertion = Smooth(-.065f, -.025f, x);
                rise -= (.011f + .006f * insertion) * Smooth(.003f, .041f, y) * Smooth(.066f, -.020f, x)
                    * Smooth(.010f, -.013f, z - .033f * insertion);
                rise -= .009f * Smooth(.008f, .047f, z) * crest;
                // Move the high point back over the acromion as the humerus
                // protracts, carrying the outer section rather than scaling it.
                if (oblique)
                {
                    float arc = Smooth(-.038f, .041f, x) * Smooth(.54f, .96f, arm)
                        * Smooth(-.041f, .037f, y) * Smooth(.084f, .032f, z)
                        * Smooth(-.093f, -.022f, z);
                    float inner = Bell(x + .020f, .035f) * crest * Smooth(.047f, .009f, z);
                    rise += .016f * inner - .014f * arc;
                    depth -= .004f * arc;
                }
                // The proximal head also rises with the rotating humerus.
                // Keep less of the extra lift near the socket, easing back
                // to the full contour along the shaft. Preserve the deeper
                // posterior section and the underside over the triceps.
                float outer = Smooth(-.044f, .028f, y) * Smooth(.100f, .030f, z) * Smooth(.145f, .036f, x);
                float cap = radius * (1 - (.78f - .30f * tone) * outer);
                float support = g * (.008f + .012f * tone) * TricepsRoot(x, y, z, arm);
                return new Vector3(-side * cap * roll, cap * rise - support, radius * depth)
                    + RetractBlade(offset, side, arm, tone);
            }

            // When the upper arm swings forward, skin with a small humeral
            // influence folds across the medial wall of the socket. Compensate
            // the shear in proportion to its lever arm. Leave the shaft free.
            Vector3 ShoulderSweep(Vector3 p, int side, float arm)
            {
                float lever = rig.Bind[8].x - side * p.x;
                float distance = lever / rig.ArmScale;
                float y = (p.y - rig.ShoulderY) / rig.Dims.Height;
                float z = -p.z / rig.ArmGirth;
                float fold = Smooth(.059f, .111f, distance) * Smooth(-.018f, .015f, y)
                    * Smooth(.053f, .032f, y) * Smooth(.084f, .024f, z) * Smooth(-.054f, -.030f, z);
                float gradient = Mathf.Clamp(1 + 1.12f * (arm - .25f)
                    + 1.704f * (distance - .10f) - 24.704f * z, 0, 2);
                return new Vector3(side * .136f, -.331f, .112f) * (fold * arm * lever * gradient);
            }

            // Elevation carries the upper trapezius with the socket. Taper
            // towards the spine and keep the lateral travel on the back
            // below the crest, clear of the compressed medial arm fold.
            Vector3 ScapularRise(Vector3 p, int side, float arm)
            {
                float span = rig.Bind[8].x, ax = side * p.x;
                float outer = (ax - span) / rig.ArmScale;
                float x = ax / span, y = (p.y - rig.ShoulderY) / rig.Dims.Height;
                float z = -p.z / rig.ArmGirth;
                float band = Smooth(-.095f, .016f, y) * Smooth(.050f, .033f, y)
                    * Smooth(.024f, .054f, ax) * Smooth(.004f, -.051f, outer)
                    * Smooth(.005f / rig.ArmGirth, .028f, z) * Smooth(.175f, .100f, z);
                // A broad shoulder girdle leaves more room for the lateral
                // part of the muscle. On narrow backs keep the lift medial.
                float breadth = Smooth(.104f, .15f, span / rig.Dims.Height);
                float reach = .135f * breadth * Smooth(.033f, .058f, z) * Smooth(.036f, .018f, y);
                band *= Smooth(.70f + reach, .40f + reach, x) * Smooth(.66f, .24f, arm);
                band *= 1 - Smooth(-.077f, -.033f, outer) * Smooth(.006f, -.018f, y);
                band *= 1 - Smooth(.046f, .097f, -outer) * Smooth(.01f, .165f, arm) * Smooth(.061f, .026f, z);
                float lift = .0095f * rig.Dims.Height * band * (1 + .28f * (x - .5f));
                float slide = .59f * Smooth(.40f, .83f, x) - .17f * Smooth(.62f, .34f, x);
                var delta = Unrotate(slide, 1, 1 - .78f * arm, .975f * arm);
                return lift * new Vector3(side * delta.x, delta.y, -.32f);
            }

            Vector3 GirdleSlide(Vector3 p, int side, float arm)
            {
                float span = rig.Bind[8].x, height = rig.Dims.Height, girth = rig.ArmGirth;
                float lateral = side * p.x / span, level = (p.y - rig.ShoulderY) / height;
                float x = (side * p.x - span) / rig.ArmScale;
                float y = (p.y - rig.ShoulderY) / girth, z = p.z / girth;

                // Carry the lower rear cap out with the upper arm. Fade into
                // the back before crossing the axilla or reaching the neck.
                float flank = Smooth(.34f, .90f, lateral) * Smooth(-.18f, -.075f, level);
                // Slide scales with height. On a slender arm start the fade
                // closer to the socket so the cap has room to take up the shear.
                float taper = Smooth(1.55f, 2f, height / girth) * Smooth(.50f, .80f, arm);
                float band = Smooth(.115f - .037f * Smooth(.80f, .93f, arm), .042f - .038f * taper, x)
                    * Smooth(.052f, .002f, z) * Smooth(-.140f, -.075f, z);
                float rear = Smooth(-.005f, -.067f, p.z);
                float cap = flank * band * Smooth(-.009f - .012f * Smooth(-.048f, -.080f, z), -.048f, y)
                    * Mathf.Lerp(rear, 1, Smooth(.02f, .84f, arm));
                float back = Smooth(.14f, .61f, lateral) * Smooth(-.168f, -.045f, level)
                    * Smooth(-.021f, -.050f, level) * rear * Smooth(.62f, .11f, arm);

                // Limit shear in the mixed weights of broad shoulders.
                float roll = Smooth(.33f, .79f, arm);
                float joint = Smooth(.25f, .49f, arm) * Smooth(.79f, .54f, arm) * Smooth(.118f, .142f, span / height);
                float across = girth * ((.018f - .002f * roll - .006f * joint) * cap + .013f * back * flank * (1 - cap));
                // BackSlide already widens the rib wall. Keep the lateral
                // support where the shoulder starts to follow the arm.
                float below = Smooth(-.035f, -.072f, level);
                float attachment = Smooth(.12f, .26f, arm);
                across *= 1 - .4f * Smooth(-.05f, -.11f, level) - .08f * below * (1 - attachment);
                across *= 1 + .25f * attachment * Smooth(.52f, .26f, arm);
                float down = height * ((.031f - .010f * roll - .002f * joint) * cap * Smooth(.122f, .046f, x)
                    + .016f * back * (1 - cap));
                var shift = Unrotate(across, -down, 1 - .76f * arm, .97f * arm);
                // Keep the thin-wall fade and extend it through thicker flanks.
                float ribs = below * Smooth(.35f, .12f, arm);
                float posterior = Mathf.Min(Smooth(-.012f, -.078f, p.z), Smooth(-.022f, -.070f, z));
                float carry = Mathf.Lerp(1, posterior, ribs);
                // Let the rear attachment follow part of the slide across the
                // rib fade. A sudden stop here twists the underside of the cap.
                carry += (1 - carry) * .32f * Smooth(.095f, .125f, span / height)
                    * Smooth(.04f, .13f, arm) * Smooth(-.025f, -.055f, z);
                var motion = carry * new Vector3(side * shift.x, shift.y, -girth * (.007f * cap + .008f * back));
                if (arm <= .28f || y >= -.015f) return motion;

                // Ease the descent where the chest and arm have comparable
                // influence. The easing is vertical in the raised pose.
                float root = Smooth(.28f, .50f, arm) * Smooth(.78f, .54f, arm);
                float ease = .003f * height * root * Smooth(.086f, .042f, x)
                    * Smooth(-.020f, -.055f, y) * Smooth(.040f, 0, z) * Smooth(-.122f, -.075f, z);
                var relief = Unrotate(0, ease, 1 - .76f * arm, .97f * arm);

                // Continue the curve along the deltoid in the spread mesh.
                // Long, slender arms need more radial support and less pull
                // along the shaft. Fade both before the middle of the arm.
                float slender = Smooth(1.46f, 2, height / girth);
                float belly = Smooth(.52f, .78f, arm) * Smooth(.99f, .79f, arm) * Smooth(.115f, .078f, x);
                float shaft = Smooth(.80f, .95f, arm);
                float reach = .004f * (1 + Smooth(.114f, .14f, span / height));
                float along = belly * Mathf.Lerp(reach, .002f, slender) + shaft * (.00045f * Smooth(.115f, .068f, x)
                    + .00038f * Smooth(.082f, .096f, x) * Smooth(.115f, .094f, x));
                float radial = .0016f * root + belly * (.0005f + .005f * Smooth(1.69f, 2.15f, height / girth))
                    + shaft * Smooth(.092f, .065f, x) * Smooth(-.024f, -.05f, y) * (.0025f + .011f * slender);
                float round = Smooth(-.018f, -.073f, z) * (.0025f * root + (.007f + .008f * slender)
                    * Smooth(.39f, .74f, arm) * Smooth(.107f, .075f, x) * (1 - .37f * shaft));
                float extent = girth * Smooth(-.015f, -.035f, y) * Smooth(.063f, .015f, z) * Smooth(-.135f, -.084f, z);
                return motion + new Vector3(side * (relief.x - extent * along), relief.y - extent * radial, -extent * round);
            }

            // A close-set shoulder has a steep transition between the
            // mixed chest weights and the skin carried by the humerus.
            // Continue the outside of the cap onto the raised arm, with
            // a small posterior roll. Leave the axillary fold free.
            Vector3 DeltoidRoll(Vector3 offset, int side, float arm, float crowding)
            {
                float g = rig.ArmGirth;
                float x = side * offset.x / rig.ArmScale;
                // Centre the rear falloff on the torso. Using socket
                // depth here carries the fold too far around the back.
                float y = offset.y / g, z = (offset.z + rig.Bind[8].z) / g;
                float crest = Smooth(.045f, .080f, x) * Smooth(.145f, .080f, x) * Smooth(.60f, .76f, arm);
                float outer = Smooth(.030f, .060f, -y) * Smooth(.045f, 0, z) * Smooth(-.090f, -.065f, z);
                float travel = .0045f * g * crowding * crest * outer;
                var shift = Unrotate(travel, 0, 1 - .75f * arm, .968f * arm);
                return new Vector3(side * shift.x, shift.y, -.22f * travel);
            }

            // The muscle belly shortens above the elbow. Give the upper
            // arm a broader section, taper to the tendon and keep the
            // distal forearm clear. Measure along the shaft from the elbow.
            Vector3 ArmFlex(Vector3 offset, Vector3 upper, float tone, float bias, float hollow)
            {
                float t = Vector3.Dot(offset, upper) / upper.sqrMagnitude;
                if (t <= -.90f || t >= .27f) return Vector3.zero;
                var radial = offset - t * upper;
                float belly = Smooth(-.86f, -.57f, t) * Smooth(-.18f, -.44f, t);
                float tendon = Smooth(-.34f, -.12f, t) * Smooth(.27f, .05f, t);
                float back = Smooth(.01f, -.04f, radial.z / rig.ArmGirth);
                float strength = .30f + .79f * tone;
                // Avoid stacking transverse expansion and the shift of an
                // already deep triceps at the same point on the shaft.
                belly *= 1 - .26f * Smooth(0, .018f, bias / rig.ArmGirth);
                float lateral = Smooth(-.045f, .026f, radial.y / rig.ArmGirth);
                float width = (.117f + .029f * lateral) * belly - .18f * tendon;
                float depth = (.105f * back - .04f) * belly - .095f * tendon;
                // Localise the tip on the outside of the fold. The lateral
                // head of the triceps tapers to it, clear of the inner crease.
                float tip = Smooth(.120f, .005f, Mathf.Abs(t)) * back;
                float ridge = .009f * lateral * back * Smooth(-.82f, -.54f, t) * Smooth(-.07f, -.39f, t);
                // Recenter the proximal section as it rolls. Keep the
                // displacement continuous through the back of the arm.
                float shift = .89f * bias * Smooth(-.90f, -.73f, t) * Smooth(-.24f, -.74f, t)
                    * Mathf.Lerp(.52f, 1, back);
                // With a shallow anterior section, redistribute the contraction
                // towards the crease instead of raising a second triceps ridge.
                strength *= 1 - .76f * hollow * Smooth(-.09f, -.37f, t) * Smooth(-.86f, -.70f, t);
                return strength * new Vector3(0, width * radial.y - shift,
                    depth * radial.z - rig.ArmGirth * (ridge + .012f * tip));
            }

            // The inner skin is shared by two shafts. As they close, skinning
            // pulls it towards the hinge, especially where the fitted forearm
            // has little anterior offset. Roll the distal pad over the tendon
            // and let the long outer contour follow without extending the tip.
            Vector3 ElbowPad(Vector3 offset, Vector3 upper, float hollow, bool closing)
            {
                float t = -Vector3.Dot(offset, upper) / upper.sqrMagnitude;
                if (t <= -.46f || t >= .85f) return Vector3.zero;
                var radial = (offset + t * upper) / rig.ArmGirth;
                float inner = Smooth(-.032f, .031f, radial.z + .64f * radial.y);
                if (closing)
                {
                    // At deep flexion the forearm meets the distal pad. Let
                    // the two sides roll together while spreading the bony
                    // crest along the shafts, clear of the inner crease.
                    float envelope = Smooth(-.46f, -.13f, t) * inner;
                    float roll = envelope * Smooth(.16f, -.155f, t);
                    float hinge = envelope * Smooth(.52f, .30f, t)
                        * Mathf.Exp(-(t - .05f) * (t - .05f) / (.24f * .24f));
                    float back = (1 - inner) * Mathf.Exp(-t * t / (.105f * .105f));
                    float spread = Smooth(.44f, .23f, Mathf.Abs(t)) * (1 - inner)
                        * Mathf.Exp(-t * t / (.21f * .21f));
                    // Roll the projecting lip towards the crease and let the
                    // tissue behind it yield, tapering off before the belly.
                    float contact = inner * Smooth(.030f, .040f, radial.z)
                        * Smooth(-.12f, .12f, t) * Smooth(.36f, .28f, t);
                    float transfer = contact * Mathf.Lerp(1, -.75f, Smooth(.15f, .24f, t));
                    float slide = t * upper.x * (-.23f * roll + .15f * spread) + .008f * upper.x * transfer;
                    return hollow * new Vector3(slide, rig.ArmGirth * (.014f * roll + .018f * hinge + .007f * back),
                        rig.ArmGirth * (.020f * roll + .015f * hinge + .014f * back + .004f * transfer));
                }
                float pad = Smooth(-.19f, .10f, t) * Smooth(.49f, .145f, t) * inner;
                float taut = (.002f * Smooth(.08f, .22f, t) + .002f * Smooth(.39f, .57f, t))
                    * Smooth(.85f, .58f, t) * (1 - inner);
                return hollow * rig.ArmGirth * new Vector3(0, .021f * pad + taut, .030f * pad + taut);
            }

            // The neck ring and the compressed anterior wall of the socket
            // stay fixed. Allow more of the humerus across the upper crest.
            float ScapularMask(Vector3 p, BoneWeight w, float collarY)
            {
                // Near the collar even a torso vertex can carry a small
                // head weight. Fade by height through this transition.
                if (w.boneIndex0 == 4) return 0;
                float u = Mathf.Abs(p.x) / rig.Bind[8].x;
                float down = (rig.ShoulderY - p.y) / rig.Dims.Height;
                float rear = -p.z / rig.ArmGirth;
                float rib = Smooth(.006f, .038f, down);
                float arm = Smooth(.82f - .20f * rib, .25f - .15f * rib, ArmShare(w));
                float medial = Smooth(.62f, .39f, u);
                float crest = Smooth(.020f - .060f * medial, .047f - .037f * medial, rear);
                float wall = Mathf.Lerp(crest, Smooth(-.031f, .027f, rear), rib);
                return arm * wall * Smooth(.045f, .26f, u)
                    * Smooth(1.23f, .94f, u) * Smooth(.19f, .14f, down) * Smooth(0, .029f * rig.Dims.Height, collarY - p.y);
            }

            // Distribute the motion of the posterior axillary fold down the
            // rib wall. Work in the fitted torso, independently of arm length.
            Vector3 ScapularWrap(Vector3 p, int side, float tone, bool elevated)
            {
                float span = rig.Bind[8].x, height = rig.Dims.Height;
                float u = side * p.x / span;
                float down = (rig.ShoulderY - p.y) / height;
                float rear = -p.z / rig.ArmGirth;
                float back = Smooth(.012f, .075f, rear);
                float reach = Smooth(.33f + .11f * back, .84f, u);

                // As the scapula turns, the posterior fold wraps from the
                // back onto the flank. Return depth as the fibres fan out.
                float fan = Smooth(.002f, .070f, down) * Smooth(.191f, .057f, down);
                float taper = Smooth(.082f, .153f, down);
                float travel = span * (.045f + .133f * tone);
                float across = travel * reach * ((elevated ? .92f : 1) * fan - .22f * taper);
                float forward = travel * back * Smooth(.045f, .36f, u) * Smooth(1.03f, .57f, u);
                float lift = travel * (elevated ? .30f : -.20f) * reach * fan;

                // The blade turns on the ribs. Its lower angle comes
                // medially as the scapular spine rolls back into view.
                float low = Smooth(.008f, .081f, down);
                float axis = u - (elevated ? .14f : -.12f) * low;
                float blade = Bell(axis - .63f, .205f) * Smooth(-.021f, .012f, down)
                    * Smooth(.126f, .060f, down) * back;
                float ridge = Bell(down - .018f + .048f * (axis - .57f), .019f);
                float edge = Bell(down - .063f + .070f * (axis - .55f), .028f);
                float slide = tone * span * blade;
                across += slide * low * (elevated ? .036f : -.054f);
                forward = .59f * forward * fan - slide * (.035f * ridge + .073f * edge);
                lift += slide * (elevated ? .040f : -.022f);

                // The medial attachment stays high as the lateral end of
                // the scapular spine follows the socket down and out.
                float crest = Smooth(.017f, -.031f, down) * Smooth(1.12f, .22f, u);
                float root = Smooth(.60f, .25f, u);
                // As the blade settles, retain the long slope at low
                // muscle mass. Only the medial fibres gain the extra
                // relief of a contracted trapezius. Preserve overhead lift.
                float muscle = Smooth(.10f, .95f, rig.Dims.Muscle);
                float slope = height * (elevated ? .0025f : .0064f + .0016f * muscle) * crest;
                float baseNeck = root * Smooth(.090f, .044f, rear);
                lift += slope * (1 + (elevated ? .79f : .63f * muscle) * baseNeck);
                across -= .40f * slope * baseNeck;
                forward += .53f * slope * root * Smooth(.019f, .055f, rear);
                return new Vector3(side * across, lift, forward);
            }

            // The front crease is pulled in opposite directions as the
            // socket rounds the rib wall. Share the resulting shear with
            // the humerus, in the spread coordinates of the mixed strip.
            Vector3 SocketArc(Vector3 p, int side, float arm)
            {
                float x = side * p.x / rig.ArmScale;
                float y = p.y / rig.ArmGirth;
                float z = p.z / rig.ArmGirth;
                float band = Smooth(-.127f, -.082f, x) * Smooth(.049f, -.038f, x)
                    * Smooth(-.11f, -.038f, y) * Smooth(.047f, .018f, y)
                    * Smooth(.019f, .050f, z) * Smooth(.98f, .39f, arm);
                return arm * band * rig.Bind[8].x * new Vector3(side * .099f, .032f, -.098f);
            }

            // Measure the actual section after grading, including any offset
            // between the skin and the shaft. A quadratic window interpolates
            // between rings without assuming a particular vertex layout.
            (float centre, float radius) UpperSection(Vector3[] points, int upper, Vector3 shaft)
            {
                float high = 0, low = 0;
                float length = shaft.magnitude;
                foreach (int k in remap.Values)
                {
                    if (influences[k].boneIndex0 != upper || !ShoulderSkin(k)) continue;
                    var p = points[k] - rig.Bind[upper];
                    float t = Vector3.Dot(p, shaft) / shaft.sqrMagnitude;
                    float y = p.y - t * shaft.y;
                    float penalty = 3 * length * (t - .55f) * (t - .55f);
                    high = Mathf.Max(high, y - penalty);
                    low = Mathf.Max(low, -y - penalty);
                }
                return (.5f * (high - low), Mathf.Min(.5f * (high + low), .22f * length));
            }

            // An off-centre section already riding high on the humerus
            // needs less lift where the contracting arm meets the deltoid.
            // Keep the full support for a low section and near the elbow.
            static float InsertionSupport(float t, float y, float support) =>
                1 - .84f * (1 - support) * Smooth(.32f, .54f, t) * Smooth(.68f, .56f, t) * Smooth(-.40f, .65f, y);

            static Vector3 UpperContour(Vector3 p, Vector3 shaft, (float centre, float radius) section,
                float tone, bool arch)
            {
                float t = Vector3.Dot(p, shaft) / shaft.sqrMagnitude;
                float radius = section.radius;
                if (radius <= 0 || t >= .80f || t <= -.24f) return Vector3.zero;
                var radial = p - t * shaft;
                float y = (radial.y - section.centre) / radius;
                float z = radial.z / radius;
                float top = Smooth(-.42f, .76f, y);
                float rear = Smooth(.05f, -.96f, z);
                // A section that already rides high on the shaft needs
                // less lift, even for a thick, well-defined arm.
                float support = Smooth(.30f, -.20f, section.centre / radius);
                float scale = radius * (.75f + .30f * tone);
                // Exclude the rib wall and the neck on close-set sockets.
                scale *= Smooth(2.35f, 1.62f, Mathf.Abs(y)) * Smooth(2.36f, 1.62f, Mathf.Abs(z));
                if (arch)
                {
                    // Roll the high part towards the socket and let the
                    // outer section follow as a whole, preserving depth.
                    float root = Smooth(-.24f, -.050f, t) * Smooth(.35f, 0, t);
                    float front = .53f + .45f * Smooth(-.10f, .12f, t);
                    float cap = root * Smooth(-.16f, .57f, y) * Smooth(front, front - 1.02f, z)
                        * Smooth(-1.64f, -.65f, z);
                    float outer = Smooth(.08f, .31f, t) * Smooth(.62f, .33f, t);
                    float wrap = Smooth(-.01f, .17f, t) * Smooth(.49f, .19f, t);
                    return scale * new Vector3(-Mathf.Sign(shaft.x) * .095f * cap,
                        (.14f + .18f * support) * cap - (.02f + .065f * support) * outer, -.085f * rear * wrap);
                }
                // Carry the contracting belly into the deltoid insertion.
                // Stop above the joint and ease away from the inside fold.
                float belly = Smooth(.14f, .62f, t) * Smooth(.80f, .54f, t) * InsertionSupport(t, y, support);
                float room = Smooth(1.14f, .36f, z);
                float depth = .065f * rear * Smooth(-1.3f, -.45f, y)
                    + .11f * support * top * room;
                float lift = (.09f + .34f * support) * top * room - .10f * (1 - top);
                // Shift the outer fibres along the humerus as they rise.
                // This distributes the change over the curve instead of
                // leaving a second summit above the bend.
                float along = Mathf.Sign(shaft.x) * .14f * top * room;
                return scale * belly * new Vector3(along, lift, -depth);
            }

            // Support the medial end of the cap and translate the section
            // above the bend together, without inflating its outer radius.
            static Vector3 CarrySection(Vector3 p, Vector3 shaft, (float centre, float radius) section, float span)
            {
                float r = section.radius;
                if (r <= 0 || span <= 0) return Vector3.zero;
                float x = Mathf.Sign(shaft.x) * p.x;
                if (x <= -.83f * span || x > shaft.magnitude || Mathf.Abs(p.z) >= 1.68f * r) return Vector3.zero;
                float z = p.z / r;
                // The higher the surface already sits on the humerus,
                // the less tissue needs to roll over the collar.
                float support = Smooth(.30f, -.20f, section.centre / r);
                if (x < 0)
                {
                    // Hand off from the sloping collar to the cap before
                    // their two lifts can stack over the acromion.
                    float inner = Smooth(-.80f, -.53f, x / span) * Smooth(-.34f, -.53f, x / span);
                    float cap = Smooth(.16f, .72f, p.y / r) * Smooth(1.65f, 1.15f, p.y / r)
                        * Smooth(-1.36f, -.64f, z) * Smooth(.54f, -.09f, z);
                    return new Vector3(-Mathf.Sign(shaft.x) * .10f, .24f, 0)
                        * (r * inner * cap * support);
                }
                float t = Vector3.Dot(p, shaft) / shaft.sqrMagnitude;
                if (t <= .08f || t >= .80f) return Vector3.zero;
                float y = (p.y - t * shaft.y - section.centre) / r;
                // The medial fold is shared with the thorax. Bring in
                // the lower half only beyond that fold.
                float start = Mathf.Lerp(.21f, .08f, Smooth(-.9f, .3f, y));
                float band = Smooth(start, .59f, t) * Smooth(.80f, .51f, t);
                float free = Smooth(1.86f, 1.22f, Mathf.Abs(y)) * Smooth(1.68f, 1.16f, Mathf.Abs(z));
                float lift = (.07f + .275f * support) * r * band * free * InsertionSupport(t, y, support);
                // Let the underside follow a little farther and roll the
                // rear surface towards the upper edge as the arm turns.
                float lower = Smooth(.58f, -.76f, y);
                float rear = Smooth(.18f, -.86f, z);
                return lift * new Vector3(0, 1 + .31f * lower, .12f + .15f * rear);
            }

            enum PullShape { Fold, Spread, Cap, Axilla, Side, Loaded, Arc, Reach, Pivot, Sweep, Rise, Crown, Slide, UpperBack, Roll, Flex, Socket, ElbowPad, ElbowRoll, FlexedReach, Arch, Fullness, Carry }

            IEnumerable<string> AddPullShapes(Mesh mesh, Vector3[] points, Vector3[] normals, Vector3[] moved, Vector3[] turned)
            {
                // A cut can cover the trunk but leave part of the arm
                // exposed. Keep the existing trunk correctives separate.
                bool trunk = BareChest;
                float tone = Tone(rig.Dims);
                float crowding = Smooth(.190f, .145f, rig.Bind[8].x / rig.ArmGirth);
                float clearance = trunk ? field.Surface.AxillaClearance() : 0;
                var section = Vector2.zero;
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    int upper = i == 0 ? 5 : 8;
                    var centre = rig.Spread(i == 0 ? Region.ArmL : Region.ArmR, rig.Bind[upper + 1]);
                    float compression = trunk ? FoldCompression(points, centre, side) : 0;
                    // A hinge already well behind the centre of the section
                    // has enough material in front to maintain the fold.
                    float hollow = trunk ? Smooth(.80f, .04f, ElbowSupport(centre)) : 0;
                    var shaft = centre - rig.Bind[upper];
                    float bias = 0;
                    float allowance = trunk ? CrownAllowance(points, upper, shaft, out bias) : 0;
                    section[i] = bias;
                    var profile = UpperSection(points, upper, shaft);
                    float span = Mathf.Abs(rig.Bind[upper].x) - (seam > 0 ? Mathf.Abs(points[0].x) : 0);
                    if (!trunk && profile.radius <= 0) continue;
                    var first = trunk ? PullShape.Fold : PullShape.Arch;
                    for (var mode = first; mode <= PullShape.Carry; mode++)
                    {
                        if (mode == PullShape.Roll && crowding <= 0) continue;
                        if (hollow <= 0 && (mode == PullShape.ElbowPad || mode == PullShape.ElbowRoll
                            || mode == PullShape.FlexedReach)) continue;
                        yield return "Arm correctives";
                        bool any = false;
                        System.Array.Clear(moved, 0, moved.Length);
                        System.Array.Clear(turned, 0, turned.Length);
                        int scanned = 0;
                        foreach (var kv in remap)
                        {
                            if ((++scanned & 511) == 0) yield return "Arm correctives";
                            int k = kv.Value;
                            if (k < seam || points[k].x * side <= 0) continue;
                            var w = influences[k];
                            var p = points[k];
                            float mix;
                            switch (mode)
                            {
                                case PullShape.Carry:
                                case PullShape.Arch:
                                case PullShape.Fullness:
                                    p -= rig.Bind[upper];
                                    if (w.boneIndex0 == 4 || !ShoulderSkin(k)) continue;
                                    mix = 0;
                                    break;
                                case PullShape.ElbowRoll:
                                case PullShape.ElbowPad:
                                case PullShape.Flex:
                                case PullShape.Fold:
                                    if (w.boneIndex0 != upper && w.boneIndex0 != upper + 1) continue;
                                    p -= centre;
                                    if (mode != PullShape.Fold)
                                    {
                                        mix = 1;
                                        break;
                                    }
                                    if (Mathf.Abs(p.x) >= .226f * rig.ArmScale) continue;
                                    mix = (w.boneIndex0 == upper ? w.weight0 : -w.weight0)
                                        + (w.boneIndex1 == upper ? w.weight1 : w.boneIndex1 == upper + 1 ? -w.weight1 : 0);
                                    break;
                                case PullShape.UpperBack:
                                    if (w.boneIndex0 != 2 && w.boneIndex0 != 1) continue;
                                    if (p.z >= -.005f || p.y <= rig.Bind[1].y || side * p.x >= rig.Bind[8].x + .055f) continue;
                                    mix = Smooth(.155f, .04f, ArmShare(w));
                                    break;
                                case PullShape.Spread:
                                    if (w.boneIndex0 != 2 && w.boneIndex0 != 1) continue;
                                    mix = Smooth(.20f, .04f, ArmShare(w));
                                    break;
                                case PullShape.Sweep:
                                    if (side * p.x >= rig.Bind[8].x) continue;
                                    mix = ArmShare(w);
                                    if (mix <= 0) continue;
                                    break;
                                case PullShape.Slide:
                                    if (p.y >= rig.ShoulderY || p.y <= rig.ShoulderY - .18f * rig.Dims.Height
                                        || side * p.x >= rig.Bind[8].x + .115f * rig.ArmScale) continue;
                                    mix = ArmShare(w);
                                    if (mix <= 0 && (p.z >= -.005f || side * p.x <= .02f || side * p.x >= rig.Bind[8].x + .055f
                                        || p.y <= rig.Bind[1].y || p.y >= rig.Bind[3].y + .03f)) continue;
                                    break;
                                case PullShape.Rise:
                                    if (p.z >= -.005f || side * p.x <= .02f || side * p.x >= rig.Bind[8].x + .055f
                                        || p.y <= rig.Bind[1].y || p.y >= rig.Bind[3].y + .03f) continue;
                                    mix = ArmShare(w);
                                    break;
                                default:
                                    p -= rig.Bind[upper];
                                    float length = side * p.x / rig.ArmScale;
                                    if (w.boneIndex0 == upper + 2 || w.boneIndex1 == upper + 2) continue;
                                    if (mode == PullShape.Side || mode == PullShape.Pivot)
                                    {
                                        if (length <= .020f || length >= .443f) continue;
                                    }
                                    else if (mode == PullShape.Crown || mode == PullShape.Loaded)
                                    {
                                        if (side * p.x <= -.90f * rig.Bind[8].x || length >= .212f) continue;
                                    }
                                    else if (mode == PullShape.Reach || mode == PullShape.FlexedReach)
                                    {
                                        if (length >= .220f || side * p.x <= -.075f * rig.ArmGirth) continue;
                                    }
                                    else if (mode == PullShape.Axilla)
                                    {
                                        if (length <= -.085f || length >= .214f) continue;
                                    }
                                    else if (Mathf.Abs(length) >= (mode == PullShape.Arc ? .181f : .165f)) continue;
                                    mix = ArmShare(w);
                                    if (mix <= 0 && mode != PullShape.Crown && mode != PullShape.Loaded) continue;
                                    break;
                            }

                            Vector3 Offset(Vector3 sample)
                            {
                                if (mode == PullShape.Carry)
                                    return CarrySection(sample, shaft, profile, span);
                                if (mode == PullShape.Arch) return UpperContour(sample, shaft, profile, tone, true);
                                if (mode == PullShape.Fullness)
                                    return (1 - .83f * hollow) * UpperContour(sample, shaft, profile, tone, false);
                                if (mode == PullShape.Socket) return SocketArc(sample, side, mix);
                                if (mode == PullShape.ElbowPad || mode == PullShape.ElbowRoll)
                                    return ElbowPad(sample, shaft, hollow, mode == PullShape.ElbowRoll);
                                if (mode == PullShape.Flex) return ArmFlex(sample, shaft, tone, bias, hollow);
                                if (mode == PullShape.Fold) return Fold(sample, side, mix, compression);
                                if (mode == PullShape.UpperBack) return mix * UpperBack(sample, side);
                                if (mode == PullShape.Spread) return mix * BackSlide(sample, side);
                                if (mode == PullShape.Sweep) return ShoulderSweep(sample, side, mix);
                                if (mode == PullShape.Rise) return ScapularRise(sample, side, mix);
                                if (mode == PullShape.Slide) return GirdleSlide(sample, side, mix);
                                if (mode == PullShape.Side || mode == PullShape.Pivot)
                                    return SideContact(sample, side, mix, mode == PullShape.Pivot);
                                if (mode == PullShape.Axilla) return ElevatedAxilla(sample, side, mix, clearance);
                                if (mode == PullShape.Roll) return DeltoidRoll(sample, side, mix, crowding);
                                if (mode == PullShape.Arc) return RaisedArc(sample, side, mix);
                                if (mode == PullShape.Reach || mode == PullShape.FlexedReach)
                                    return ReachSocket(sample, side, mix, bias, mode == PullShape.FlexedReach ? hollow : 0);
                                if (mode == PullShape.Crown || mode == PullShape.Loaded)
                                    return LoadedCap(sample, side, mix, mode == PullShape.Crown, allowance, tone);
                                return Deltoid(sample, side, mix);
                            }

                            var delta = Offset(p);
                            if (delta.sqrMagnitude == 0) continue;
                            any = true;
                            moved[k] = delta;
                            // Cofactor of the local deformation gradient. Keep
                            // the source normal at UV splits and sharp edges.
                            Vector3 Column(Vector3 axis)
                            {
                                const float step = .0005f;
                                var h = step * axis;
                                return axis + (Offset(p + h) - Offset(p - h)) / (2 * step);
                            }
                            var x = Column(Vector3.right);
                            var y = Column(Vector3.up);
                            var z = Column(Vector3.forward);
                            var n = normals[k];
                            turned[k] = (n.x * Vector3.Cross(y, z) + n.y * Vector3.Cross(z, x)
                                + n.z * Vector3.Cross(x, y)).normalized - n;
                        }
                        if (!any) continue;
                        foreach (var pair in twins)
                        {
                            if (pair.x >= points.Length || pair.y >= points.Length) continue;
                            moved[pair.x] = moved[pair.y];
                            turned[pair.x] = turned[pair.y];
                        }
                        string name = mode switch
                        {
                            PullShape.Carry => i == 0 ? "Left shoulder carry" : "Right shoulder carry",
                            PullShape.Arch => i == 0 ? "Left deltoid arch" : "Right deltoid arch",
                            PullShape.Fullness => i == 0 ? "Left upper fullness" : "Right upper fullness",
                            PullShape.Socket => i == 0 ? "Left socket arc" : "Right socket arc",
                            PullShape.Flex => i == 0 ? "Left arm flex" : "Right arm flex",
                            PullShape.ElbowPad => i == 0 ? "Left elbow pad" : "Right elbow pad",
                            PullShape.ElbowRoll => i == 0 ? "Left elbow roll" : "Right elbow roll",
                            PullShape.Roll => i == 0 ? "Left arm up roll" : "Right arm up roll",
                            PullShape.Arc => i == 0 ? "Left arm up arc" : "Right arm up arc",
                            PullShape.FlexedReach => i == 0 ? "Left flexed reach" : "Right flexed reach",
                            PullShape.Reach => i == 0 ? "Left shoulder reach" : "Right shoulder reach",
                            PullShape.Pivot => i == 0 ? "Left contact pivot" : "Right contact pivot",
                            PullShape.Sweep => i == 0 ? "Left shoulder sweep" : "Right shoulder sweep",
                            PullShape.Rise => i == 0 ? "Left arm up rise" : "Right arm up rise",
                            PullShape.Crown => i == 0 ? "Left flexed crown" : "Right flexed crown",
                            PullShape.UpperBack => i == 0 ? "Left arm up ribs" : "Right arm up ribs",
                            PullShape.Slide => i == 0 ? "Left arm up slide" : "Right arm up slide",
                            PullShape.Loaded => i == 0 ? "Left loaded cap" : "Right loaded cap",
                            PullShape.Side => i == 0 ? "Left arm contact" : "Right arm contact",
                            PullShape.Axilla => i == 0 ? "Left raised axilla" : "Right raised axilla",
                            PullShape.Cap => i == 0 ? "Left arm up contour" : "Right arm up contour",
                            PullShape.Fold => i == 0 ? "Left deep flex" : "Right deep flex",
                            _ => i == 0 ? "Left back spread" : "Right back spread"
                        };
                        mesh.AddBlendShapeFrame(name, 100, moved, turned, null);
                    }
                }
                yield return "Arm correctives";
                if (!trunk) yield break;
                foreach (var step in AddGirdleSlope(mesh, points, normals, moved, turned)) yield return step;
                foreach (var step in AddShoulderBridge(mesh, points, normals, moved, turned, section, scapula: false)) yield return step;
                foreach (var step in AddShoulderBridge(mesh, points, normals, moved, turned, section, scapula: true)) yield return step;
                foreach (var step in AddElevatedFold(mesh, points, normals, moved, turned)) yield return step;
            }

            // At oblique elevation the chest and upper arm can slide past
            // one another inside the anterior fold. Fair that strip on the
            // posed surface, keeping a rounded crest over the moving socket.
            // Bake the two limits once and interpolate through elevation.
            IEnumerable<string> AddElevatedFold(Mesh mesh, Vector3[] points, Vector3[] normals, Vector3[] moved, Vector3[] turned)
            {
                float g = rig.ArmGirth;
                // A thick upper arm closes the crease before the cap
                // unloads. Leave the thinner, open profiles untouched.
                float fullness = Smooth(.49f, .575f, g / rig.Dims.Height);
                if (fullness <= 0) yield break;
                var rest = mesh.vertices;
                var source = new int[rest.Length];
                for (int k = 0; k < rest.Length; k++) source[k] = k;
                foreach (var pair in twins)
                    if (pair.x < rest.Length && pair.y < rest.Length) source[pair.x] = pair.y;

                // Sample by area in the spread mesh. Points on opposite
                // sides of a closed fold are not neighbours in that frame.
                var area = new float[rest.Length];
                var posed = new Vector3[rest.Length];
                var carried = new Vector3[rest.Length];
                var surface = new Vector3[rest.Length];
                var inverse = new Matrix4x4[rest.Length];
                var mask = new float[rest.Length];
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = source[triangles[i]], b = source[triangles[i + 1]], c = source[triangles[i + 2]];
                    float size = Vector3.Cross(rest[b] - rest[a], rest[c] - rest[a]).magnitude;
                    area[a] += size;
                    area[b] += size;
                    area[c] += size;
                }

                var anterior = new float[rest.Length];
                var overhead = new Vector3[rest.Length];
                var opening = new float[rest.Length];
                float radius = .094f * g;
                for (int side = 0; side < 2; side++)
                {
                    int sign = side == 0 ? -1 : 1, bone = side == 0 ? 5 : 8;
                    var socket = rig.Bind[bone];
                    // A narrow socket puts the mixed chest/arm weights on
                    // the crest. A wider socket already carries the crest on
                    // the upper arm. The upright humerus opens the same gap
                    // further inboard, at the clavicular end of the deltoid.
                    float compression = Smooth(.171f, .141f, sign * socket.x / g);
                    float height = Mathf.Lerp(.003f, .020f, compression);
                    float depth = Mathf.Lerp(.006f, .013f, compression);
                    float peak = Mathf.Lerp(-.014f, -.004f, compression);
                    var shaft = Quaternion.Euler(0, 0, 90 * sign) * (rig.Bind[bone + 1] - socket);
                    var arm = ArmCorrectives.FoldDirection;
                    arm.x *= sign;
                    var turn = Quaternion.AngleAxis(-16 * sign, arm) * Quaternion.FromToRotation(shaft, arm);
                    var matrix = Matrix4x4.Rotate(turn);
                    const float lift = .016f;
                    var offset = new Vector3(0, lift, -.002f) * rig.Dims.Height;
                    var signal = ArmCorrectives.EvaluateShoulder(side, arm, 30, socket.x, lift, lift,
                        rig.Dims.Height, g, 0, shaft.magnitude);
                    var patch = new List<int>();
                    foreach (int k in remap.Values)
                    {
                        if (!ShoulderSkin(k) || sign * rest[k].x <= 0) continue;
                        var p = rest[k] - socket;
                        if (Mathf.Abs(p.x) > .10f * rig.ArmScale + radius || p.y < -.14f * g - radius) continue;
                        patch.Add(k);
                        posed[k] = points[k] - socket;
                        carried[k] = normals[k];
                    }

                    // Full crest release returns to the original spread
                    // positions. The raised fold takes over cap support.
                    signal.Deltoid = 0;
                    for (int j = 0; j <= ArmCorrectives.ShoulderChannels; j++)
                        Accumulate(ArmCorrectives.ChannelName(side, j), signal.Get(j) * .01f);
                    Accumulate(ArmCorrectives.AxillaName(side), signal.Reach);
                    Accumulate(ArmCorrectives.BridgeName(side, true), .45f);
                    Accumulate(ArmCorrectives.ScapulaName(side, true), .80f);

                    void Accumulate(string name, float amount)
                    {
                        if (amount <= 0) return;
                        int channel = mesh.GetBlendShapeIndex(name);
                        if (channel < 0) return;
                        mesh.GetBlendShapeFrameVertices(channel, 0, moved, turned, null);
                        foreach (int k in patch)
                        {
                            posed[k] += moved[k] * amount;
                            carried[k] += turned[k] * amount;
                        }
                    }

                    System.Array.Clear(moved, 0, moved.Length);
                    System.Array.Clear(overhead, 0, overhead.Length);
                    foreach (int k in patch)
                    {
                        float w = ArmShare(influences[k]);
                        posed[k] = Vector3.Lerp(posed[k], turn * posed[k] + offset, w);
                        var skin = Matrix4x4.identity;
                        for (int r = 0; r < 3; r++)
                            for (int c = 0; c < 3; c++) skin[r, c] = Mathf.Lerp(skin[r, c], matrix[r, c], w);
                        inverse[k] = skin.inverse;
                    }

                    var neighbours = new List<(int, int, float)>();
                    int row = 0;
                    foreach (int k in patch)
                    {
                        if ((row++ & 31) == 0) yield return "Elevated fold";
                        var p = rest[k] - socket;
                        float x = sign * p.x / rig.ArmScale, y = p.y / g, z = p.z / g;
                        float root = Smooth(-.093f, -.041f, x) * Smooth(.095f, .029f, x);
                        float fold = root * Smooth(-.127f, -.047f, y) * Smooth(-.004f, .026f, z);
                        float top = Smooth(-.065f, .037f, y) * Smooth(-.119f, -.050f, z) * Smooth(.053f, .008f, z);
                        float crest = Smooth(-.065f, -.006f, x) * Smooth(.102f, -.006f, x) * top;
                        float collar = Smooth(peak - .059f, peak, x) * Smooth(peak + .061f, peak, x) * top;
                        float flank = Smooth(-.065f, -.016f, x) * Smooth(.039f, .006f, x)
                            * Smooth(-.137f, -.099f, y) * Smooth(-.075f, -.099f, y)
                            * Smooth(-.078f, 0, z) * Smooth(.061f, .015f, z);
                        mask[k] = Mathf.Max(Mathf.Max(crest, collar), Mathf.Max(fold, flank));
                        if (mask[k] <= 0) continue;

                        float total = 0;
                        var centre = Vector3.zero;
                        // Share the change in slope across both walls of
                        // the anterior crease, clear of the lower lip.
                        float upper = fold * Smooth(-.078f, -.031f, y);
                        anterior[k] = upper;
                        // The shaft rolls over the chest as it advances.
                        // Separate the walls along the collar, with the
                        // lower lip and the top of the cap held in place.
                        float band = fold * Smooth(-.045f, -.002f, y)
                            * Smooth(.055f, .026f, y) * Smooth(.010f, .033f, z);
                        opening[k] = .024f * g * band * (Smooth(.010f, .060f, x) - .60f);
                        float reach = Mathf.Lerp(.062f * g, radius, upper);
                        foreach (int j in patch)
                        {
                            float t = 1 - (rest[j] - rest[k]).sqrMagnitude / (reach * reach);
                            if (t <= 0) continue;
                            float w = area[j] * t * t * t;
                            neighbours.Add((k, j, w));
                            centre += w * posed[j];
                            total += w;
                        }
                        if (total <= 0) continue;
                        var fair = centre / total - posed[k];
                        var support = new Vector3(-sign * .0096f * flank, 0, .003f * fold);
                        // The lower lip has to slide up and back as it
                        // rolls over the chest, clear of the fixed skin.
                        float share = ArmShare(influences[k]);
                        float lip = root * Smooth(-.110f, -.075f, y) * Smooth(-.015f, -.050f, y)
                            * Smooth(.049f, .074f, z) * Smooth(.09f, .33f, share);
                        support += new Vector3(0, .005f, -.005f) * lip;
                        var arc = new Vector3(0, height, -depth * (1 - upper));
                        moved[k] = fullness * (fair * (Mathf.Max(crest, fold) + .24f * flank) + g * (support + crest * arc));

                        // At full elevation bridge the mixed weights towards
                        // the collar. Neither rigid surface needs this slide.
                        float bridge = 4 * share * (1 - share) * Mathf.Lerp(.006f, .004f, compression);
                        var rise = new Vector3(-sign * bridge, Mathf.Lerp(.012f, .007f, compression) + bridge,
                            -.002f * (1 - upper));
                        overhead[k] = fullness * (fair * (Mathf.Max(collar, fold) + .24f * flank) + g * (support + collar * rise));
                    }

                    yield return "Elevated fold";
                    Bake(moved, false);
                    yield return "Elevated fold";
                    Bake(overhead, true);
                    yield return "Elevated fold";

                    // The native forward target still bends the normals at
                    // the old crease. Cancel only its additional rotation
                    // across the faired strip as the two surfaces open.
                    int forward = mesh.GetBlendShapeIndex(ArmCorrectives.ForwardName(side));
                    if (forward >= 0)
                    {
                        mesh.GetBlendShapeFrameVertices(forward, 0, moved, turned, null);
                        System.Array.Clear(moved, 0, moved.Length);
                        System.Array.Clear(overhead, 0, overhead.Length);
                        foreach (int k in patch)
                        {
                            moved[k] = inverse[k].MultiplyVector(Vector3.right * (sign * fullness * opening[k]));
                            overhead[k] = -fullness * anterior[k] * turned[k];
                        }
                        foreach (var pair in twins)
                        {
                            if (pair.x >= rest.Length || pair.y >= rest.Length) continue;
                            moved[pair.x] = moved[pair.y];
                            overhead[pair.x] = overhead[pair.y];
                        }
                        mesh.AddBlendShapeFrame(ArmCorrectives.FoldForwardName(side), 100, moved, overhead, null);
                    }

                    void Bake(Vector3[] delta, bool high)
                    {
                        // Recompute the fold normals after the slide. Both the
                        // displacements and normals must undo the blended rotation.
                        System.Array.Clear(turned, 0, turned.Length);
                        foreach (int k in patch) posed[k] += delta[k];
                        System.Array.Clear(surface, 0, surface.Length);
                        for (int i = 0; i < triangles.Count; i += 3)
                        {
                            int a = source[triangles[i]], b = source[triangles[i + 1]], c = source[triangles[i + 2]];
                            var n = Vector3.Cross(posed[b] - posed[a], posed[c] - posed[a]);
                            surface[a] += n;
                            surface[b] += n;
                            surface[c] += n;
                        }
                        foreach (int k in patch) surface[k] = surface[k].normalized;
                        foreach (var (k, j, w) in neighbours) turned[k] += surface[j] * w;
                        foreach (int k in patch)
                        {
                            posed[k] -= delta[k];
                            if (mask[k] <= 0) continue;
                            delta[k] = inverse[k].MultiplyVector(delta[k]);
                            var n = Vector3.Lerp(surface[k], turned[k].normalized, Mathf.Lerp(.35f, .90f, anterior[k])).normalized;
                            turned[k] = (inverse[k].MultiplyVector(n) - carried[k]) * (Mathf.Lerp(.78f, .98f, anterior[k]) * mask[k] * fullness);
                        }
                        foreach (var pair in twins)
                        {
                            if (pair.x >= rest.Length || pair.y >= rest.Length) continue;
                            delta[pair.x] = delta[pair.y];
                            turned[pair.x] = turned[pair.y];
                        }
                        mesh.AddBlendShapeFrame(ArmCorrectives.FoldName(side, high), 100, delta, turned, null);
                    }
                }
            }

            // The forward and overhead targets are fitted in different planes.
            // When combined, their gradients across the chest/humerus weights
            // can produce a crease. Solve two residuals on the fitted shoulder
            // in chest space, then bake them back through the skin matrices.
            IEnumerable<string> AddShoulderBridge(Mesh mesh, Vector3[] points, Vector3[] normals,
                Vector3[] moved, Vector3[] turned, Vector2 section, bool scapula)
            {
                var source = new int[points.Length];
                for (int i = 0; i < source.Length; i++) source[i] = i;
                foreach (var pair in twins)
                    if (pair.x < source.Length && pair.y < source.Length) source[pair.x] = pair.y;

                var mask = new float[points.Length];
                float tone = Tone(rig.Dims);
                // The first column of the shared throat ring is lateral.
                float collarY = seam > 0 ? points[0].y : rig.Bind[3].y;
                foreach (int k in remap.Values)
                {
                    if (k < seam) continue;
                    var w = influences[k];
                    if (scapula)
                    {
                        mask[k] = ScapularMask(points[k], w, collarY);
                        continue;
                    }
                    if (w.boneIndex0 == 3 || (w.boneIndex1 == 3 && w.weight1 > 0)) continue;
                    float x = (Mathf.Abs(points[k].x) - rig.Bind[8].x) / rig.ArmScale;
                    float y = (points[k].y - rig.ShoulderY) / rig.ArmGirth;
                    float z = points[k].z / rig.ArmGirth;
                    // Stay behind the medial fold and above the axilla.
                    float shaft = Smooth(-.048f, -.004f, x) * Smooth(.45f, .84f, ArmShare(w));
                    float rear = Mathf.Lerp(Smooth(-.018f, -.036f, z), 1, shaft);
                    mask[k] = Smooth(-.113f, -.048f, x) * Smooth(.167f, .063f, x)
                        * Smooth(-.091f, -.025f, y) * Smooth(.10f, .068f, y)
                        * Smooth(.032f, -.018f, z) * Smooth(-.030f, .012f, y - .49f * z) * rear;
                    // Continue across the acromion where the backward and
                    // outward facing strips meet, clear of the front fold.
                    float crest = Smooth(.031f, .044f, y) * Smooth(.085f, .067f, y)
                        * Smooth(-.101f, -.058f, x) * Smooth(.073f, -.007f, x)
                        * Smooth(.021f, .004f, z) * Smooth(-.060f, -.024f, z)
                        * Smooth(.40f, .61f, ArmShare(w));
                    mask[k] = Mathf.Max(mask[k], .84f * crest);
                }

                // Include a complete one-ring around the free patch. UV and
                // hard-edge copies share one displacement and one neighbourhood.
                var index = new Dictionary<int, int>();
                var vertex = new List<int>();
                int Local(int i)
                {
                    if (index.TryGetValue(i, out int id)) return id;
                    index.Add(i, id = vertex.Count);
                    vertex.Add(i);
                    return id;
                }
                var faces = new List<(int, int, int)>();
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = source[triangles[i]], b = source[triangles[i + 1]], c = source[triangles[i + 2]];
                    if (mask[a] + mask[b] + mask[c] > 0) faces.Add((Local(a), Local(b), Local(c)));
                }
                int count = vertex.Count;
                if (count == 0) yield break;

                // Weight a physical radius by area to avoid favouring the
                // denser loops at the socket. Reuse the stencil for both poses.
                var area = new float[count];
                foreach (var (a, b, c) in faces)
                {
                    var p = points[vertex[a]];
                    float size = Vector3.Cross(points[vertex[b]] - p, points[vertex[c]] - p).magnitude;
                    area[a] += size;
                    area[b] += size;
                    area[c] += size;
                }
                var neighbours = new List<(int, int, float)>();
                var weight = new float[count];
                float radius = .055f * rig.ArmGirth;
                for (int i = 0; i < count; i++)
                {
                    if ((i & 31) == 0) yield return "Shoulder neighbours";
                    if (mask[vertex[i]] == 0) continue;
                    for (int j = 0; j < count; j++)
                    {
                        if (mask[vertex[j]] == 0) continue;
                        var diff = points[vertex[i]] - points[vertex[j]];
                        float k = 1 - diff.sqrMagnitude / (3 * radius * radius);
                        if (k <= 0) continue;
                        float w = area[j] * k * k * k * k;
                        neighbours.Add((i, j, w));
                        weight[i] += w;
                    }
                }

                var posed = new Vector3[count];
                var carried = new Vector3[count];
                var inverse = new Matrix4x4[count];
                var glide = new Vector3[count];
                var surface = new Vector3[count];
                var average = new Vector3[count];
                // Only the skin crossing the fold needs a chord constraint.
                // Preserve the blade's own curvature and the spinal groove.
                var fold = scapula ? new float[count] : null;
                if (scapula)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var p = points[vertex[i]];
                        float down = (rig.ShoulderY - p.y) / rig.Dims.Height;
                        float reach = Mathf.Abs(p.x) / rig.Bind[8].x;
                        fold[i] = Smooth(.021f, .069f, down) * Smooth(.165f, .107f, down)
                            * Smooth(.50f, .80f, reach);
                    }
                }
                var offset = new float[count];
                for (int side = 0; side < 2; side++)
                {
                    foreach (var step in Build(side, true)) yield return step;
                    foreach (var step in Build(side, false)) yield return step;
                }

                IEnumerable<string> Build(int side, bool high)
                {
                    yield return "Shoulder bridge";
                    int sign = side == 0 ? -1 : 1, bone = side == 0 ? 5 : 8;
                    var centre = rig.Bind[bone];
                    var upper = rig.Bind[bone + 1] - centre;
                    var shaft = Quaternion.Euler(0, 0, 90 * sign) * upper;
                    var arm = new Vector3(sign * .68f, high ? .50f : -.36f, .60f).normalized;
                    var turn = Quaternion.AngleAxis(-sign * (high ? 20 : 28), arm)
                        * Quaternion.FromToRotation(shaft, arm);
                    var rotation = Matrix4x4.Rotate(turn);
                    float lift = high ? .027f : .003f;
                    var shift = new Vector3(high ? -sign * .006f : 0, lift, high ? .004f : -.003f) * rig.Dims.Height;
                    var signal = ArmCorrectives.EvaluateShoulder(side, arm, high ? 55 : 110,
                        centre.x + shift.x, lift, lift, rig.Dims.Height, rig.ArmGirth, 0, upper.magnitude);

                    for (int i = 0; i < count; i++)
                    {
                        posed[i] = points[vertex[i]];
                        carried[i] = normals[vertex[i]];
                        glide[i] = surface[i] = average[i] = Vector3.zero;
                        offset[i] = 0;
                    }
                    // The scapula follows the finished oblique shoulder. Bake
                    // the residual against that surface to include the change
                    // of skinning weights across the posterior fold.
                    for (int j = 0; j <= ArmCorrectives.ShoulderChannels; j++)
                        Accumulate(ArmCorrectives.ChannelName(side, j), .01f * signal.Get(j),
                            !scapula && high && j == ArmCorrectives.ShoulderChannels);
                    if (scapula) Accumulate(ArmCorrectives.BridgeName(side, high), 1, false);

                    void Accumulate(string name, float amount, bool subtractLift)
                    {
                        if (amount == 0) return;
                        int channel = mesh.GetBlendShapeIndex(name);
                        if (channel < 0) return;
                        mesh.GetBlendShapeFrameVertices(channel, 0, moved, turned, null);
                        for (int i = 0; i < count; i++)
                        {
                            int k = vertex[i];
                            if (subtractLift)
                            {
                                // The overhead target lifts this strip too.
                                float share = ArmShare(influences[k]);
                                float transfer = Smooth(.16f, .45f, share) * Smooth(.96f, .50f, share);
                                glide[i] = -.55f * transfer * moved[k] * amount * mask[k];
                            }
                            posed[i] += moved[k] * amount;
                            carried[i] += turned[k] * amount;
                        }
                    }

                    System.Array.Clear(moved, 0, points.Length);
                    System.Array.Clear(turned, 0, points.Length);
                    if (!scapula && high && section[side] > 0) CentreSection(bone, centre, shaft, section[side]);
                    for (int i = 0; i < count; i++)
                    {
                        int k = vertex[i];
                        float w = ArmShare(influences[k]);
                        if (scapula && points[k].x * sign > 0 && mask[k] > 0)
                            moved[k] = mask[k] * ScapularWrap(points[k], sign, tone, high);
                        moved[k] += glide[i];
                        var p = posed[i] + moved[k] - centre;
                        posed[i] = Vector3.Lerp(p, turn * p + shift, w);
                        if (mask[k] == 0) continue;
                        var m = Matrix4x4.identity;
                        for (int u = 0; u < 3; u++)
                            for (int v = 0; v < 3; v++) m[u, v] = Mathf.Lerp(m[u, v], rotation[u, v], w);
                        inverse[i] = m.inverse;
                    }

                    foreach (var (a, b, c) in faces)
                    {
                        var n = Vector3.Cross(posed[b] - posed[a], posed[c] - posed[a]);
                        surface[a] += n;
                        surface[b] += n;
                        surface[c] += n;
                    }
                    for (int i = 0; i < count; i++) surface[i] = surface[i].normalized;
                    int pairs = 0;
                    foreach (var (i, j, w) in neighbours)
                    {
                        if ((pairs++ & 8191) == 0) yield return "Shoulder bridge";
                        average[i] += surface[j] * w;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        float blend = scapula ? .88f * fold[i] : high ? .94f : .56f;
                        average[i] = Vector3.Lerp(surface[i], average[i].normalized, blend).normalized;
                    }

                    // For a circular section the chord is perpendicular to the
                    // sum of the normals. Remove the deviation from this relation
                    // instead of pulling each vertex towards the ring centre.
                    foreach (var (i, j, w) in neighbours)
                    {
                        if ((pairs++ & 8191) == 0) yield return "Shoulder bridge";
                        offset[i] += .5f * w * Vector3.Dot(posed[j] - posed[i], average[i] + average[j]);
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int k = vertex[i];
                        if (points[k].x * sign <= 0 || weight[i] <= 0) continue;
                        var d = average[i] * (offset[i] / weight[i]);
                        if (scapula) d *= fold[i];
                        moved[k] += inverse[i].MultiplyVector(d) * mask[k];
                        var normal = inverse[i].MultiplyVector(average[i]) - carried[i];
                        float share = scapula ? Smooth(.17f, .48f, Mathf.Abs(points[k].x) / rig.Bind[8].x) : 1;
                        turned[k] = Vector3.Lerp(turned[k], normal, mask[k] * share);
                    }
                    foreach (var pair in twins)
                    {
                        if (pair.x >= points.Length || pair.y >= points.Length) continue;
                        moved[pair.x] = moved[pair.y];
                        turned[pair.x] = turned[pair.y];
                    }
                    string name = scapula ? ArmCorrectives.ScapulaName(side, high) : ArmCorrectives.BridgeName(side, high);
                    mesh.AddBlendShapeFrame(name, 100, moved, turned, null);
                }

                // As flexion releases, return the entire off-centre section
                // towards the shaft. Carry its normals through the same shear.
                void CentreSection(int bone, Vector3 centre, Vector3 shaft, float bias)
                {
                    var axis = shaft / shaft.sqrMagnitude;
                    float Travel(float t) => .87f * bias * Smooth(.06f, .37f, t) * Smooth(.90f, .43f, t);
                    foreach (int k in remap.Values)
                    {
                        if (k < seam || influences[k].boneIndex0 != bone) continue;
                        float t = Vector3.Dot(points[k] - centre, axis);
                        if (t <= .06f || t >= .90f) continue;
                        moved[k].y = -Travel(t);
                        float slope = (Travel(t + .001f) - Travel(t - .001f)) / .002f;
                        var n = normals[k];
                        turned[k] = (n + slope * (n.y * axis - axis.y * n)).normalized - n;
                    }
                }
            }
        }
    }
}
