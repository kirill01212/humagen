using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    // The two arms share a clock, but each stops at its own shoulder surface.
    // Fit once per body so that playing and seeking use the same joint angles.
    internal sealed class LateralCurl : IDisposable
    {
        const float MinBend = 108, MaxBend = 158, MaxWrist = 72;
        readonly float[] bend = new float[2];
        readonly float[] wrist = new float[2];
        const float ContourLimit = 120;
        readonly float pressureStart, contourEnd;
        readonly int pressure, contour;
        readonly float fingerPhase, shortHand;
        readonly Figure figure;
        readonly Transform[] joints;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh original, supinated;
        readonly List<(int source, int target, float gain)> channels = new List<(int, int, float)>();
        readonly List<(int source, int target, bool flex)> triceps = new List<(int, int, bool)>();
        // The fitting plane follows the figure, even under a rotated parent.
        Vector3 Position(int bone) => figure.Root.InverseTransformPoint(joints[bone].position);
        Matrix4x4 ToRig(int bone) => figure.Root.worldToLocalMatrix * joints[bone].localToWorldMatrix;

        internal LateralCurl(Figure figure, Transform[] joints, SkinnedMeshRenderer skin)
        {
            this.figure = figure;
            this.joints = joints;
            this.skin = skin;
            var rig = figure.Rig;
            // Longer hands relative to the arm need a rounder finger cascade
            // to land on the shoulder instead of reaching towards the neck.
            float ratio = rig.Dims.Hand / rig.ArmScale;
            shortHand = Mathf.InverseLerp(.8f, .6f, ratio);
            fingerPhase = Mathf.Lerp(.36f, .50f, Mathf.InverseLerp(.8f, 1.25f, ratio)) - .04f * shortHand;

            // Wardrobe can share its mesh between figures. Keep its binding
            // and shape indices intact when returning to the supported grip.
            original = skin.sharedMesh;
            supinated = UnityEngine.Object.Instantiate(original);
            var mesh = new Mesh();
            try
            {
                FitArms();
                skin.sharedMesh = supinated;
                var points = new List<Vector3>(skin.sharedMesh.vertexCount);
                var triangles = skin.sharedMesh.triangles;
                var weights = skin.sharedMesh.boneWeights;
                var toRig = figure.Root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                void Bake(float t = 1)
                {
                    Pose(t);
                    skin.BakeMesh(mesh);
                    mesh.GetVertices(points);
                }

                // Scale a moderate wrist sweep by the relative hand length.
                // Let the elbow close the rest of the distance so that even
                // slender arms meet before the fingers reach the shoulder.
                const float wristSweep = 38;
                for (int side = 0; side < 2; side++)
                {
                    bend[side] = 145;
                    wrist[side] = Mathf.Min(MaxWrist, wristSweep / ratio);
                }
                Bake();
                for (int side = 0; side < 2; side++)
                {
                    float turn = Contact(side, false, toRig, points, triangles, weights);
                    if (!float.IsInfinity(turn)) bend[side] += turn;
                }
                Bake();

                // With each elbow seated, pivot the hand independently. At
                // the limits of wrist travel, finish the reach at the elbow.
                bool retry = false;
                for (int side = 0; side < 2; side++)
                {
                    float angle = wrist[side] + Contact(side, true, toRig, points, triangles, weights);
                    wrist[side] = Mathf.Clamp(angle, 0, MaxWrist);
                    retry |= wrist[side] != angle;
                }
                if (retry)
                {
                    Bake();
                    for (int side = 0; side < 2; side++)
                    {
                        if (wrist[side] > 0 && wrist[side] < MaxWrist) continue;
                        float turn = Contact(side, false, toRig, points, triangles, weights);
                        if (!float.IsInfinity(turn))
                            bend[side] += turn;
                    }
                }

                // Sample the compressed fold once. Playback and random access
                // then use the same interpolation without a per-pose mesh bake.
                pressureStart = 96 / Mathf.Max(bend[0], bend[1]);
                contourEnd = Mathf.Min(1, ContourLimit / Mathf.Min(bend[0], bend[1]));
                var moved = new Vector3[weights.Length];
                var turned = new Vector3[weights.Length];
                var normals = new List<Vector3>(weights.Length);
                var bindposes = supinated.bindposes;
                void Sample(string name, int samples, bool contact)
                {
                    for (int i = 1; i <= samples; i++)
                    {
                        float fraction = (float)i / samples;
                        float t = contact ? Mathf.Lerp(pressureStart, 1, fraction) : contourEnd * fraction;
                        // As the patches meet, only round what still projects
                        // beyond the profile of the already compressed skin.
                        if (!contact) skin.SetBlendShapeWeight(pressure, 100 * Mathf.InverseLerp(pressureStart, 1, t));
                        Bake(t);
                        mesh.GetNormals(normals);
                        Array.Clear(moved, 0, moved.Length);
                        Array.Clear(turned, 0, turned.Length);
                        for (int side = 0; side < 2; side++)
                        {
                            if (contact) Compress(side, t, toRig, points, normals, weights, bindposes, moved, turned);
                            else RoundFlexors(side, t, toRig, points, normals, weights, bindposes, moved, turned);
                        }
                        supinated.AddBlendShapeFrame(name, 100 * fraction, moved, turned, null);
                    }
                }
                pressure = supinated.blendShapeCount;
                Sample("Elbow compression", 14, true);
                contour = supinated.blendShapeCount;
                Sample("Elbow contour", 16, false);
            }
            catch
            {
                Dispose();
                throw;
            }
            finally { Figure.Free(mesh); }
        }

        public void Dispose()
        {
            if (skin && skin.sharedMesh == supinated) skin.sharedMesh = original;
            Figure.Free(supinated);
        }

        internal void Apply(float phase)
        {
            float t = .5f - .5f * Mathf.Cos(2 * Mathf.PI * phase);
            Pose(t);
            skin.SetBlendShapeWeight(pressure, 100 * Mathf.InverseLerp(pressureStart, 1, t));
            skin.SetBlendShapeWeight(contour, 100 * Mathf.Clamp01(t / contourEnd));
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        // In a palms-up bend the broad blend from BodySurface.RebindElbows
        // drags both sides of the ulna back towards the humerus. Narrow only
        // its distal half. Use the straight, supinated pose as the reference
        // so that redistributing the twist does not inflate the resting arm.
        void FitArms()
        {
            Pose(0);
            var points = original.vertices;
            var normals = original.normals;
            var weights = original.boneWeights;
            var bind = original.bindposes;
            var moved = new Vector3[points.Length];
            var turned = new Vector3[points.Length];
            var local = skin.transform.worldToLocalMatrix;
            Matrix4x4 Bone(int index) => local * joints[index].localToWorldMatrix * bind[index];
            for (int side = 0; side < 2; side++)
            {
                int arm = 5 + 3 * side;
                var upper = Bone(arm);
                var lower = Bone(arm + 1);
                var pivot = bind[arm + 1].inverse.MultiplyPoint3x4(Vector3.zero);

                string prefix = side == 0 ? "Left " : "Right ";
                int deep = original.GetBlendShapeIndex(prefix + "deep flex");
                // Covered torsos omit the deep-flex channel even when part
                // of the arm remains visible. Rebind the forearm either way.
                if (deep >= 0) original.GetBlendShapeFrameVertices(deep, 0, moved, turned, null);
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    if (w.boneIndex0 != arm + 1) continue;
                    if (w.boneIndex1 != arm || w.weight1 <= 0)
                    {
                        moved[i] = turned[i] = Vector3.zero;
                        continue;
                    }
                    // The old profile spans the elbow symmetrically. Keep
                    // equal weights at the hinge and a rigid shaft once the
                    // ulna carried 70% of the old blended section.
                    float fore = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.30f, .70f, w.weight0));
                    var reference = Blend(upper, lower, fore).inverse * Blend(upper, lower, w.weight0);
                    var offset = points[i] - pivot;
                    points[i] = reference.MultiplyPoint3x4(points[i]);
                    normals[i] = reference.MultiplyVector(normals[i]).normalized;
                    weights[i].weight0 = fore;
                    weights[i].weight1 = 1 - fore;
                    if (deep < 0) continue;
                    // Squared radial loss in linear skinning scales as w(1-w).
                    // Retain the crest but drop the old flank expansion where
                    // the narrower binding no longer loses that radius.
                    float loss = fore * (1 - fore) / (w.weight0 * w.weight1);
                    moved[i] *= loss;
                    turned[i] *= loss;
                    // Round the broad extensor ridge by sharing its depth
                    // with both flanks. Fade to the original tip and crease.
                    var radial = new Vector2(offset.y, offset.z).normalized;
                    float outside = Mathf.SmoothStep(0, 1, -2 * radial.y);
                    float roll = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, .525f, w.weight0));
                    moved[i].z *= 1 + .125f * outside * roll * (3 * radial.x * radial.x - 1);
                }
                if (deep >= 0)
                {
                    int crest = supinated.blendShapeCount;
                    supinated.AddBlendShapeFrame(prefix + "supinated crest", 100, moved, turned, null);
                    channels.Add((deep, crest, .60f));
                }

                // The humerus stays level and does not roll forward. The
                // loaded shoulder and arm flex both support the same triceps
                // here. Separate that part of each shape on the supinated
                // mesh, leaving the crown, flexors and tendon alone.
                var elbow = Position(arm + 1);
                var shaft = Position(arm) - elbow;
                var posed = ToRig(arm) * bind[arm];
                float girth = figure.Rig.ArmGirth;
                void Relieve(string name, bool flex)
                {
                    int source = original.GetBlendShapeIndex(prefix + name);
                    if (source < 0) return;
                    original.GetBlendShapeFrameVertices(source, 0, moved, turned, null);
                    for (int i = 0; i < weights.Length; i++)
                    {
                        float share = 0;
                        if (weights[i].boneIndex0 == arm)
                        {
                            var p = posed.MultiplyPoint3x4(points[i]) - elbow;
                            float along = Vector3.Dot(p, shaft) / shaft.sqrMagnitude;
                            share = Smooth(.14f, .36f, along) * Smooth(.98f, .76f, along)
                                * Smooth(.010f, -.033f, p.y / girth);
                        }
                        moved[i] *= -share;
                        turned[i] *= -share;
                    }
                    int target = supinated.blendShapeCount;
                    supinated.AddBlendShapeFrame(prefix + name + " relief", 100, moved, turned, null);
                    triceps.Add((source, target, flex));
                }
                Relieve("loaded cap", false);
                Relieve("arm flex", true);

                // The long radial stretch and inner pad were fitted for the
                // wider binding. Keep local elbow relief and leave compression
                // of the opposing surfaces to actual contact.
                for (int i = 0; i < original.blendShapeCount; i++)
                {
                    var name = original.GetBlendShapeName(i);
                    if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    var part = name.Substring(prefix.Length);
                    if (part.StartsWith("forearm ", StringComparison.Ordinal)) channels.Add((i, i, 0));
                    else if (part == "elbow pad" || part == "elbow roll") channels.Add((i, i, .125f));
                    else if (part.StartsWith("elbow ", StringComparison.Ordinal)) channels.Add((i, i, .66f));
                }
            }
            supinated.vertices = points;
            supinated.normals = normals;
            supinated.boneWeights = weights;
        }

        void Pose(float t)
        {
            // The wrist follows the elbow, then folds the fingers down onto
            // the shoulder. Avoid a sudden wrist bend as the arm straightens.
            float rollIn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, t));
            float fold = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, 1, t));
            for (int side = 0; side < 2; side++)
            {
                int a = 5 + 3 * side;
                int sign = side == 0 ? -1 : 1;
                var outwards = sign * Vector3.right;
                var spread = Quaternion.AngleAxis(sign * 90, Vector3.forward);
                // The bind offsets are slightly oblique. Align each actual
                // shaft first, then share supination across the whole chain.
                Quaternion Level(Vector3 offset, float roll) =>
                    Quaternion.AngleAxis(-roll, Vector3.right)
                    * Quaternion.FromToRotation(spread * offset, outwards) * spread;
                float angle = t * bend[side];
                joints[a].rotation = figure.Root.rotation * Level(joints[a + 1].localPosition, 36);
                // A short hand needs more wrist flexion. Keep it closer to
                // the bending plane, carrying the roll through the forearm.
                joints[a + 1].rotation = figure.Root.rotation * Quaternion.AngleAxis(sign * angle, Vector3.forward)
                    * Level(joints[a + 2].localPosition, 113 - 10 * (1 - shortHand) * rollIn);
                // In the hand frame -Y runs along the fingers and -sign*X
                // is the palm normal. At full extension this maps to +Y.
                joints[a + 2].rotation = figure.Root.rotation * Quaternion.AngleAxis(sign * (angle + wrist[side] * fold), Vector3.forward)
                    * Quaternion.AngleAxis(-180 + (20 - 12 * shortHand) * rollIn, Vector3.right) * spread;
                figure.SetHandPose((HandSide)side, HandPosePreset.Fist, Mathf.SmoothStep(0, fingerPhase, t));
            }
            figure.RefreshArms();
            // Replace the wide fold instead of stacking two crest shapes.
            foreach (var channel in channels)
            {
                float value = skin.GetBlendShapeWeight(channel.source);
                if (channel.source != channel.target) skin.SetBlendShapeWeight(channel.source, 0);
                skin.SetBlendShapeWeight(channel.target, value * channel.gain);
            }
            foreach (var channel in triceps)
            {
                float weight = skin.GetBlendShapeWeight(channel.source);
                if (channel.flex)
                {
                    // Keep initial tension. As flexion increases the passive
                    // side fills more slowly than the contracting muscle.
                    float extra = Mathf.Max(0, weight - 20);
                    weight = extra * extra / (30 + extra);
                }
                skin.SetBlendShapeWeight(channel.target, weight);
            }
        }

        static Matrix4x4 Blend(Matrix4x4 upper, Matrix4x4 lower, float t)
        {
            var result = upper;
            for (int column = 0; column < 4; column++)
                result.SetColumn(column, Vector4.Lerp(upper.GetColumn(column), lower.GetColumn(column), t));
            return result;
        }

        // The skin shared by the two bones shortens near the hinge. The
        // first rigid ring can then stand proud of both its neighbours,
        // even with the opposite pad still well clear of the forearm.
        void RoundFlexors(int side, float t, Matrix4x4 toRig, List<Vector3> points, List<Vector3> normals,
            BoneWeight[] weights, Matrix4x4[] bind, Vector3[] moved, Vector3[] turned)
        {
            float angle = bend[side] * t;
            float tension = Smooth(14, 55, angle) * Smooth(ContourLimit, 96, angle);
            if (tension <= 0) return;
            int arm = 5 + 3 * side;
            var elbow = Position(arm + 1);
            var forearm = Position(arm + 2) - elbow;
            float length = forearm.magnitude;
            var axis = forearm.normalized;
            var inner = Vector3.ProjectOnPlane(Position(arm) - elbow, axis).normalized;
            Vector3 Relative(int i) => toRig.MultiplyPoint3x4(points[i]) - elbow;

            // Estimate the inner radii at the tendon and the muscle belly.
            // The quadratic windows allow for irregular spacing of the rings.
            const float near = .09f, far = .29f;
            float tendon = 0, belly = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i].boneIndex0 != arm + 1) continue;
                var p = Relative(i);
                float x = Vector3.Dot(p, axis);
                float y = Vector3.Dot(p, inner);
                float a = x - near * length, b = x - far * length;
                tendon = Mathf.Max(tendon, y - a * a / (.035f * length));
                belly = Mathf.Max(belly, y - b * b / (.20f * length));
            }
            if (belly <= 0 || tendon <= 0) return;
            // A straight ramp to the outermost point just transfers the
            // corner to the next ring. Approach the rounded belly with a
            // horizontal tangent and let its far flank take up some relief.
            float rise = .92f * belly - tendon;
            float Band(float x) => .70f * tension * Smooth(.07f, .15f, x) * Smooth(.43f, far, x);
            float loss = 0, capacity = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i].boneIndex0 != arm + 1) continue;
                var p = Relative(i);
                float x = Vector3.Dot(p, axis) / length;
                float band = Band(x);
                if (band <= 0) continue;
                var radial = p - x * forearm;
                float radius = radial.magnitude;
                if (radius <= 0) continue;
                radial /= radius;
                float facing = Vector3.Dot(radial, inner);
                float blend = band * Smooth(.45f, .95f, facing);
                float u = Mathf.InverseLerp(near, far, x);
                float excess = radius - (tendon + rise * u * (2 - u));
                // Sum radial displacement and the corresponding response
                // to unit transverse stretch, including the side walls.
                capacity += band * p.z * radial.z;
                if (blend <= 0 || excess <= 0) continue;
                loss += excess * blend * facing;
                moved[i] = (.15f * axis - inner) * (excess * blend);
                float slope = 2 * rise * (1 - u) / ((far - near) * length);
                var from = toRig.MultiplyVector(normals[i]);
                var to = (radial - slope * axis).normalized;
                turned[i] = (to - from) * (blend * Smooth(0, .10f * belly, excess));
            }

            // Spread the displaced tissue in depth before converting the
            // offsets back to bind space. Bound the estimate on sparse meshes.
            float stretch = capacity > 0 ? Mathf.Min(.07f, loss / capacity) : 0;
            var upper = ToRig(arm) * bind[arm];
            var lower = ToRig(arm + 1) * bind[arm + 1];
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (w.boneIndex0 != arm + 1) continue;
                var p = Relative(i);
                float band = Band(Vector3.Dot(p, axis) / length);
                if (band <= 0) continue;
                float spread = band * stretch;
                moved[i].z += spread * p.z;
                var from = toRig.MultiplyVector(normals[i]);
                var to = from + turned[i];
                to.z /= 1 + spread;
                var inverse = Blend(upper, lower, w.weight0).inverse;
                moved[i] = inverse.MultiplyVector(moved[i]);
                turned[i] = inverse.MultiplyVector(to.normalized - from);
            }
        }

        // Both pads yield to one oblique plane, so even triangles with
        // different tessellation can lie against one another over an area.
        void Compress(int side, float t, Matrix4x4 toRig, List<Vector3> points, List<Vector3> normals,
            BoneWeight[] weights, Matrix4x4[] bind, Vector3[] moved, Vector3[] turned)
        {
            int arm = 5 + 3 * side;
            float angle = bend[side] * t;
            if (angle <= 96) return;
            var elbow = Position(arm + 1);
            var u = (Position(arm) - elbow).normalized;
            var v = Position(arm + 2) - elbow;
            float length = v.magnitude;
            var along = (u + v.normalized).normalized;
            var normal = (v.normalized - u).normalized;
            // Follow the taper of the supinated forearm and the diagonal
            // crease. The arms mirror across X and have the same depth axis.
            const float taper = .06f, obliquity = .15f;
            var plane = normal - taper * along + obliquity * Vector3.forward;
            var slide = along + taper * normal;
            var crease = Vector3.forward - obliquity * normal;
            Vector3 Relative(int i) => toRig.MultiplyPoint3x4(points[i]) - elbow;
            bool OnArm(int bone) => bone == arm || bone == arm + 1;

            // Estimate opposing support around the proximal muscle bellies.
            // A quadratic falloff keeps the common web and distant shaft from
            // setting the pressure plane as the elbow closes.
            float high = float.NegativeInfinity, low = float.PositiveInfinity;
            for (int i = 0; i < weights.Length; i++)
            {
                int bone = weights[i].boneIndex0;
                if (!OnArm(bone)) continue;
                var p = Relative(i);
                float x = Vector3.Dot(p, along) - .25f * length;
                float penalty = (x * x + p.z * p.z) / (.30f * length);
                float distance = Vector3.Dot(p, plane);
                if (bone == arm) high = Mathf.Max(high, distance - penalty);
                else low = Mathf.Min(low, distance + penalty);
            }
            float offset = .5f * (high + low) * Smooth(96, 138, angle);
            float closing = Smooth(96, 112, angle);
            float girth = figure.Rig.ArmGirth;
            var upper = ToRig(arm) * bind[arm];
            var lower = ToRig(arm + 1) * bind[arm + 1];
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (!OnArm(w.boneIndex0) || (w.weight1 > 0 && !OnArm(w.boneIndex1))) continue;
                var p = Relative(i);
                float sign = w.boneIndex0 == arm ? -1 : 1;
                // Round off the lateral edges of the contact patch. A flat
                // edge cuts into the curved web on short, thick forearms.
                float rim = Smooth(.028f * girth, .043f * girth, Mathf.Abs(p.z));
                float depth = .00006f + .0015f * girth * rim + sign * (offset - Vector3.Dot(p, plane));
                if (depth <= 0) continue;
                float x = Vector3.Dot(p, along);
                depth *= closing * Smooth(0, .011f * girth, x) * Smooth(.72f, .56f, x / length);
                if (depth <= 0) continue;

                // The pads can slide away from the hinge. At the web, where
                // both bones contribute equally, that would roll the short
                // edges over the next row. Let them glide along the crease
                // instead. Both directions are tangent to the contact plane.
                var tangent = Vector3.Lerp(crease, slide, Smooth(.5f, .6f, w.weight0));
                var inverse = Blend(upper, lower, sign > 0 ? w.weight0 : w.weight1).inverse;
                moved[i] = inverse.MultiplyVector((sign * normal + .28f * tangent) * depth);
                var from = toRig.MultiplyVector(normals[i]);
                var to = -sign * plane.normalized;
                float flatten = Mathf.Clamp01(Vector3.Dot(from, to)) * Smooth(0, .012f, depth);
                turned[i] = inverse.MultiplyVector((to - from) * flatten);
            }
        }

        float Contact(int side, bool atWrist, Matrix4x4 toRig, List<Vector3> points, int[] triangles, BoneWeight[] weights)
        {
            int arm = 5 + 3 * side, finger = 21 + 15 * side;
            var pivot = Position(arm + (atWrist ? 2 : 1));
            float length = Vector3.Distance(Position(arm + 1), Position(arm));
            var socket = Position(arm) - pivot;
            if (side == 0) socket.x = -socket.x;
            // Keep only the arc that this joint can sweep. A small negative
            // wrist angle flags a reach that must stop earlier at the elbow.
            float from = atWrist ? wrist[side] : bend[side];
            float minTurn = ((atWrist ? -10 : MinBend) - from) * Mathf.Deg2Rad;
            float maxTurn = ((atWrist ? MaxWrist : MaxBend) - from) * Mathf.Deg2Rad;
            Vector3 Local(int i)
            {
                var p = toRig.MultiplyPoint3x4(points[i]) - pivot;
                if (side == 0) p.x = -p.x;
                return p;
            }
            var hand = new List<Vector3>();
            for (int i = 0; i < points.Count; i++)
            {
                int bone = weights[i].boneIndex0;
                if (bone == arm + 2 || (bone >= finger && bone < finger + 15))
                    hand.Add(Local(i));
            }
            float first = float.PositiveInfinity;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int bone = weights[triangles[i]].boneIndex0;
                if (bone != arm && bone != 2 && bone != 3) continue;
                var a = Local(triangles[i]);
                var b = Local(triangles[i + 1]);
                var c = Local(triangles[i + 2]);
                var low = Vector3.Min(a, Vector3.Min(b, c));
                var high = Vector3.Max(a, Vector3.Max(b, c));
                if (high.y <= socket.y || high.x < socket.x - .4f * length || low.x > socket.x + .4f * length) continue;

                // Each hand vertex traces a circle at constant z. Intersect
                // that circle with the triangle plane, taking the crossing
                // into the upper surface. Retain the earliest point in a face.
                var normal = Vector3.Cross(b - a, c - a);
                float norm = Mathf.Sqrt(normal.x * normal.x + normal.y * normal.y);
                if (norm < 1e-10f) continue;
                var n = normal / (normal.y < 0 ? -norm : norm);
                float offset = Vector3.Dot(n, a);
                foreach (var p in hand)
                {
                    if (p.z < low.z || p.z > high.z) continue;
                    float d = offset - n.z * p.z;
                    float r2 = p.x * p.x + p.y * p.y - d * d;
                    if (r2 <= 0) continue;
                    float r = Mathf.Sqrt(r2);
                    var hit = new Vector3(n.x * d - n.y * r, n.y * d + n.x * r, p.z);
                    if (hit.y <= socket.y || hit.x < low.x || hit.x > high.x) continue;
                    if (Vector3.Dot(Vector3.Cross(b - a, hit - a), normal) < 0 ||
                        Vector3.Dot(Vector3.Cross(c - b, hit - b), normal) < 0 ||
                        Vector3.Dot(Vector3.Cross(a - c, hit - c), normal) < 0) continue;
                    float turn = Mathf.Atan2(p.x * hit.y - p.y * hit.x, p.x * hit.x + p.y * hit.y);
                    if (turn >= minTurn && turn <= maxTurn) first = Mathf.Min(first, turn);
                }
            }
            return first * Mathf.Rad2Deg;
        }
    }
}
