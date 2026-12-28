using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        ArmCorrectives armCorrectives;

        ArmCorrectives GetArmCorrectives() => armCorrectives ??= new ArmCorrectives(root, joint, layers,
            (Rig.Bind[(int)J.WristL] - Rig.Bind[(int)J.ElbowL]).normalized,
            (Rig.Bind[(int)J.WristR] - Rig.Bind[(int)J.ElbowR]).normalized, clothing, Rig, Field);

        /// <summary>Update arm, shoulder, elbow, wrist and sleeve blend shapes from the
        /// current skeleton pose without modifying joint transforms or allocating memory
        /// after setup. Called automatically in LateUpdate when driven by an Animator.</summary>
        public void RefreshArms() => RefreshArms(false);

        internal void RefreshArms(bool externalAnimation)
        {
            if (!root || Kit == null) return;
            GetArmCorrectives().Refresh(externalAnimation);
        }

        /// <summary>Complete a tracked pose with supported arms, then refresh
        /// the skin. Call once after assigning each new pose, before rendering.
        /// The elbow and everything distal to it keep their world transforms.
        /// Use RefreshArms instead for fully authored shoulder translations.</summary>
        public void SolveSupportedArms()
        {
            if (!root || Kit == null) return;
            float lift = BodySurface.ShoulderLift(Rig);
            Solve(-1, ref leftSupport);
            Solve(1, ref rightSupport);
            RefreshArms();

            void Solve(int side, ref SupportedPose solved)
            {
                // Work entirely in chest space, even when the trunk pitches.
                int index = (int)Shoulder(side);
                var socket = joint[index];
                var elbow = joint[index + 1];
                if (solved.Matches(socket, elbow)) return;
                Vector3 upper = socket.localRotation * elbow.localPosition;
                float length = upper.magnitude;
                if (length < 1e-5f) return;
                Vector3 arm = upper / length;
                float lateral = side * arm.x;
                // When the raised humerus runs close to the head, further
                // adduction would fold the medial edge of the socket.
                float room = ArmCorrectives.ScapularClearance(lateral);
                float weight = Smooth(-.88f, -.48f, arm.y) * room;
                if (weight <= 0) return;

                // As the arm rises the socket rolls up and in. Blend the
                // elevation estimate with each side's own tracked height.
                float rise = Smooth(-.30f, .84f, arm.y);
                float up = lift * (1.1f * rise - .06f);
                float rest = Rig.Bind[index].y - Rig.Bind[(int)J.Chest].y;
                float slide = socket.localPosition.y - rest;
                float vertical = .15f * (up - slide);
                float overhead = Smooth(.26f, .72f, arm.y);
                float across = length * (.018f * (1 - rise) - .022f * overhead);
                // With the humerus forward the scapula wraps around the
                // chest. Let the socket travel medially with it, retaining
                // clearance at full elevation and on narrow girdles.
                float span = Mathf.Abs(socket.localPosition.x);
                float wrap = Smooth(.28f, .62f, arm.z) * Smooth(.16f, -.30f, arm.y);
                float free = Smooth(.080f, .112f, span / Rig.Dims.Height);
                across -= .112f * span * free * wrap * ArmCorrectives.SocketRoom(Rig.Bind[8].x, Rig.Dims.Height);
                Vector3 travel = new Vector3(side * across, vertical, 0) * weight;

                // Project onto the sphere about the fixed elbow. Prefer
                // accommodating the radial component in depth, but stay
                // well conditioned as the arm approaches the frontal plane.
                var normal = new Vector3(arm.x, arm.y, 4 * arm.z);
                travel -= normal * (Vector3.Dot(arm, travel) / Vector3.Dot(arm, normal));
                var turn = Quaternion.FromToRotation(upper, upper - travel);
                var forearm = socket.localRotation * elbow.localRotation;
                socket.localPosition += upper - turn * upper;
                socket.localRotation = turn * socket.localRotation;
                elbow.localRotation = Quaternion.Inverse(socket.localRotation) * forearm;
                solved.Record(socket, elbow);
            }
        }

        // Re-evaluating the same input must not move the socket a second time.
        // All inputs to the support correction are local to the chest.
        SupportedPose leftSupport, rightSupport;
        struct SupportedPose
        {
            Vector3 position, offset;
            Quaternion rotation;

            internal bool Matches(Transform shoulder, Transform elbow) =>
                position.Equals(shoulder.localPosition) && rotation.Equals(shoulder.localRotation)
                && offset.Equals(elbow.localPosition);

            internal void Record(Transform shoulder, Transform elbow)
            {
                position = shoulder.localPosition;
                rotation = shoulder.localRotation;
                offset = elbow.localPosition;
            }
        }

        // Drive the hanging-arm correctives (BodySurface.ArmDown) from the
        // posed upper arm: full when it hangs as in the idle stance, then
        // transfer to the rising girdle above shoulder height.
        void ShapeShoulders()
        {
            var chest=joint[(int)J.Chest];
            var d=Rig.Dims;
            float full=Smooth(21.5f,29,d.Mass/(d.Height*d.Height));
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                int a=(int)Shoulder(s);
                var shoulder=joint[a];
                var arm=chest.InverseTransformDirection(joint[a+1].position-shoulder.position).normalized;
                float drop=90-Vector3.Angle(arm,Vector3.down);
                float forward=Smooth(.22f,.95f,arm.z);
                float reach=Smooth(65,133,90-drop)*(1f-.65f*forward);
                var offset=Rig.Bind[a]-Rig.Bind[(int)J.Chest];
                float lift=BodySurface.ShoulderLift(Rig);
                float slide=0;
                float swing=0;
                {
                    float close=Smooth(.145f+full*(.18f-.11f*d.Sex),.016f,s*arm.x);
                    float narrow=.0059f*(1-d.Sex)*(1-full);
                    slide=Mathf.Lerp(-narrow,.012f+.007f*full,close)*Smooth(53,15,90-drop);
                    // For a hanging female arm keep the shoulder at its
                    // socket. Obtain clearance by swinging the humerus.
                    float hanging=d.Sex*Smooth(38,21,90-drop);
                    slide*=1-hanging;
                    float clearance=.105f+.11f*full;
                    swing=hanging*Mathf.Clamp(clearance-s*arm.x,0,.18f);
                }
                var incoming=shoulder.localPosition;
                shoulder.localPosition=offset+new Vector3(s*(slide-.005f*reach)*d.Height,lift*reach,0);
                GetArmCorrectives().RecordFit(i,shoulder,incoming,offset);
            }
            // Compute arm down/up/forward and _LimbLift before swing/ClearFlank
            // so Pose(0) trunk blendshape weights match baseline exactly.
            RefreshArms();
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                int a=(int)Shoulder(s);
                var shoulder=joint[a];
                var arm=chest.InverseTransformDirection(joint[a+1].position-shoulder.position).normalized;
                float drop=90-Vector3.Angle(arm,Vector3.down);
                float hanging=d.Sex*Smooth(38,21,90-drop);
                float clearance=.105f+.11f*full;
                float swing=hanging*Mathf.Clamp(clearance-s*arm.x,0,.18f);
                if(swing>0)shoulder.rotation=Quaternion.AngleAxis(s*swing*Mathf.Rad2Deg,chest.forward)*shoulder.rotation;
                if(drop>45)ClearFlank(s,shoulder,Smooth(45,65,drop));
            }
            RestWrists();
            GetArmCorrectives().RefreshElbowsAndWrists();
        }

        // The moving wrist can pass the hip even when the elbow clears
        // the ribs. Use the free arm chain only, never a solved hand.
        void ClearFlank(int side,Transform shoulder,float weight)
        {
            var pelvis=joint[(int)J.Pelvis];
            int a=(int)Shoulder(side);
            // Limit the carrying angle of a relaxed arm. Measure the
            // lateral component relative to the humerus, not the torso:
            // abduction at the shoulder must not bend the elbow.
            var middle=joint[a+1];
            var humerus=pelvis.InverseTransformDirection(middle.position-shoulder.position).normalized;
            var forearm=pelvis.InverseTransformDirection(joint[a+2].position-middle.position).normalized;
            float lateral=side*Vector3.Cross(humerus,forearm).z;
            float carry=Mathf.Lerp(.055f,.183f,Rig.Dims.Sex);
            float relax=Smooth(-.55f,-.84f,forearm.y)*Smooth(.72f,.92f,Vector3.Dot(humerus,forearm));
            if(lateral>carry && relax>0){
                float turnIn=weight*relax*Mathf.Min(.158f,lateral-carry);
                middle.rotation=Quaternion.AngleAxis(-side*turnIn*Mathf.Rad2Deg,pelvis.forward)*middle.rotation;
            }
            var elbow=pelvis.InverseTransformPoint(joint[a+1].position);
            var wrist=pelvis.InverseTransformPoint(joint[a+2].position);
            float top=pelvis.InverseTransformPoint(shoulder.position).y;
            float turn=0;
            void Clearance(Vector3 p,float width,float radius)
            {
                float depth=.125f*Rig.HipScale+radius;
                float z=p.z/depth;
                float edge=(width+radius)*Mathf.Sqrt(Mathf.Max(0,1-z*z));
                turn=Mathf.Max(turn,(edge-side*p.x)/Mathf.Max(.18f,top-p.y));
            }
            Clearance(wrist,.18f*Rig.HipScale,.041f*Rig.ArmGirth);
            Clearance(Vector3.Lerp(elbow,wrist,.4f),.181f*Rig.HipScale,.050f*Rig.ArmGirth);
            if(turn>0)shoulder.rotation=Quaternion.AngleAxis(weight*side*Mathf.Min(.16f,turn)*Mathf.Rad2Deg,pelvis.forward)*shoulder.rotation;
        }

        // Muscle relief scale of the skin: the trained show it,
        // fat hides it.
        internal static float Tone(Dims d)=>
            (.35f+.65f*d.Muscle)*(1-.64f*Smooth(19,35,d.Mass/(d.Height*d.Height)));

        internal static float ArmShare(BoneWeight w)=>
            (BodyRig.ArmSide(w.boneIndex0)!=0?w.weight0:0)+(BodyRig.ArmSide(w.boneIndex1)!=0?w.weight1:0);

        internal sealed partial class Tailor
        {
            // The imported wrist and the generated forearm have different
            // UVs but share a physical border. Keep both UV sets and use one
            // shading normal on each matching pair, before pose deltas.
            void SmoothCuffs(Mesh mesh,Vector3[] points,Vector3[] normals)
            {
                var border=new System.Collections.Generic.Dictionary<Vector3,int>();
                float minX=rig.Bind[8].x+.28f*rig.ArmScale;
                foreach(var pair in remap){
                    int i=pair.Value;
                    if(Mathf.Abs(points[i].x)>minX)
                        border[points[i]]=i;
                }
                if(border.Count==0)return;
                for(int i=0;i<points.Length;i++){
                    if(detail[i].z!=5 || !border.TryGetValue(points[i],out int k))continue;
                    normals[i]=normals[k]=(normals[i]+normals[k]).normalized;
                    twins.Add(new Vector2Int(i,k));
                }
                mesh.SetNormals(normals);
            }

            // Only the visible body chart. Some cuts also use the remap
            // table while constructing the garment and its lining.
            bool ShoulderSkin(int k) => k >= seam && detail[k].z == 0 && !concealed.Contains(k);

            // Grade the resting surface itself before applying any pose.
            // The registered arm and the collar have independent scales:
            // a low section over the pivot leaves the crown out on the shaft.
            // Keep the original spread coordinates as the construction frame
            // for the existing pose deltas, especially the full elevation fit.
            void FitShoulderCrests(Mesh mesh, Vector3[] points, Vector3[] normals,
                Vector3[] moved, Vector3[] turned)
            {
                float neck = seam > 0 ? Mathf.Abs(points[0].x) : 0;
                var fitted = mesh.vertices;
                bool changed = false;
                for (int side = -1; side <= 1; side += 2)
                {
                    var socket = rig.Bind[side < 0 ? 5 : 8];
                    float span = Mathf.Abs(socket.x) - neck;
                    if (span <= 0 || rig.ArmGirth <= 0) continue;
                    float radius = Mathf.Min(.060f * rig.ArmGirth, .45f * span);
                    float level = 0;
                    // Discount points away from the socket without relying on
                    // a particular edge ring or on the number of vertices.
                    foreach (int k in remap.Values)
                    {
                        if (!ShoulderSkin(k)) continue;
                        var q = points[k] - socket;
                        level = Mathf.Max(level, q.y - (q.x * q.x + q.z * q.z) / radius);
                    }
                    float gap = rig.Bind[3].y - socket.y;
                    float lift = Mathf.Clamp(.50f * radius + .48f * gap - level, 0, .22f * radius);
                    if (lift <= 0) continue;
                    float centre = -.15f * span;
                    foreach (int k in remap.Values)
                    {
                        if (!ShoulderSkin(k)) continue;
                        var q = points[k] - socket;
                        float x = side * q.x;
                        if (x <= -.83f * span || x >= radius || q.y <= 0) continue;
                        float arch = Smooth(-.83f * span, centre, x) * Smooth(radius, centre, x);
                        float crest = Smooth(0, .48f * radius, q.y) * Smooth(1.45f * gap, gap, q.y);
                        // Towards the neck the anterior fold runs close
                        // to the moving arm. Keep its sliding surface free.
                        float front = Mathf.Lerp(.36f, .60f, Smooth(-.40f * span, centre, x));
                        float cap = Smooth(-1.6f * radius, -.48f * radius, q.z)
                            * Smooth(front * radius, -.44f * radius, q.z);
                        if (crest * cap <= 0) continue;
                        fitted[k] += new Vector3(-side * .42f, 1, -.16f) * (lift * arch * crest * cap);
                        changed = true;
                    }
                }
                // Store the open shoulder as an intermediate shape. Fit the
                // actual base in the hanging frame, accounting for skinning
                // between the collar and the rotating humerus.
                var openNormals = changed
                    ? SetCrestSurface(mesh, fitted, points, normals, moved, turned, "crest release")
                    : normals;
                var resting = mesh.vertices;
                bool seated = false;
                for (int side = -1; side <= 1; side += 2)
                {
                    var socket = rig.Bind[side < 0 ? 5 : 8];
                    float span = Mathf.Abs(socket.x) - neck;
                    float radius = Mathf.Min(.060f * rig.ArmGirth, .45f * span);
                    if (radius <= 0) continue;
                    var turn = Matrix4x4.Rotate(BodySurface.Hanging(side));
                    foreach (var node in remap)
                    {
                        int k = node.Value;
                        if (!ShoulderSkin(k)) continue;
                        var q = points[k] - socket;
                        if (q.y <= 0 || side * q.x < -.78f * span || side * q.x > 1.65f * radius) continue;
                        float share = ArmShare(influences[k]);
                        var blend = Matrix4x4.identity;
                        for (int r = 0; r < 3; r++)
                            for (int c = 0; c < 3; c++)
                                blend[r, c] = Mathf.Lerp(blend[r, c], turn[r, c], share);

                        var hanging = blend.MultiplyVector(q + field.Surface.down[node.Key]);
                        float along = side * hanging.x;
                        float height = hanging.y / radius;
                        float arch = Smooth(-.76f * span, -.22f * span, along)
                            * Smooth(1.36f * radius, .22f * radius, along);
                        float top = Smooth(-1.18f, .48f, height) * Smooth(1.60f, 1.05f, height);
                        float wrap = Smooth(-1.48f, -.55f, hanging.z / radius)
                            * Smooth(.50f, -.12f, hanging.z / radius);
                        float mask = arch * top * wrap * Smooth(1.65f * radius, .76f * radius, side * q.x)
                            * Smooth(0, .45f * radius, q.y);
                        if (mask <= 0) continue;

                        // A raised point on the spread mesh rolls outward on
                        // descent. Lay the crest along the collar instead.
                        var rise = blend.MultiplyVector(fitted[k] - points[k]);
                        float inset = .14f * radius * mask;
                        float roll = Mathf.Max(0, side * rise.x) * Smooth(0, .5f, mask);
                        // Return part of that roll to height over the
                        // joint so the lateral arc stays convex.
                        var shift = new Vector3(-side * (inset + roll), .28f * inset + .42f * roll, 0);
                        resting[k] += blend.inverse.MultiplyVector(shift);
                        seated = true;
                    }
                }
                if (seated) SetCrestSurface(mesh, resting, fitted, openNormals, moved, turned, "crest turn");
            }

            Vector3[] SetCrestSurface(Mesh mesh, Vector3[] fitted, Vector3[] points,
                Vector3[] normals, Vector3[] moved, Vector3[] turned, string channel)
            {
                foreach (var pair in twins)
                    if (pair.x < fitted.Length && pair.y < fitted.Length && !fitted[pair.y].Equals(points[pair.y]))
                        fitted[pair.x] = fitted[pair.y];
                mesh.SetVertices(fitted);
                mesh.RecalculateNormals();
                var rest = mesh.normals;
                // Preserve joined normals outside the cap (notably the cuff).
                for (int k = 0; k < rest.Length; k++)
                    if (fitted[k].Equals(points[k])) rest[k] = normals[k];
                mesh.SetNormals(rest);
                for (int side = -1; side <= 1; side += 2)
                {
                    bool any = false;
                    for (int k = 0; k < points.Length; k++)
                    {
                        bool active = side * points[k].x > 0 && !fitted[k].Equals(points[k]);
                        moved[k] = active ? points[k] - fitted[k] : Vector3.zero;
                        turned[k] = active ? normals[k] - rest[k] : Vector3.zero;
                        any |= active;
                    }
                    if (any) mesh.AddBlendShapeFrame((side < 0 ? "Left " : "Right ") + channel,
                        100, moved, turned, null);
                }
                return rest;
            }

            IEnumerable<string> ShoulderShapes(Mesh mesh)
            {
                var surface=field.Surface;
                if(surface.down==null || remap.Count==0)yield break;
                var points=mesh.vertices;var normals=mesh.normals;
                SmoothCuffs(mesh,points,normals);
                var moved=new Vector3[points.Length];var turned=new Vector3[points.Length];
                FitShoulderCrests(mesh,points,normals,moved,turned);
                yield return "Shoulder crests";
                if(rig.Dims.Sex>0 && !outfit.Has(Slot.Shoes))
                    ToeShapes(mesh,points,normals,moved,turned);
                HipShapes(mesh,normals,moved,turned);
                ElbowShapes(mesh,points,normals,moved,turned);
                WristShapes(mesh,points,normals,moved,turned);
                yield return "Elbow and wrist";
                AddSides(surface.down,surface.downNormal,"Left arm down","Right arm down");
                AddSides(surface.raised,surface.raisedNormal,"Left arm up","Right arm up");
                AddSides(surface.forward,surface.forwardNormal,"Left arm forward","Right arm forward");
                yield return "Arm lift";
                foreach(var step in AddPullShapes(mesh,points,normals,moved,turned))yield return step;

                void AddSides(Vector3[] delta,Vector3[] target,string left,string right)
                {
                    for(int side=0;side<2;side++){
                        System.Array.Clear(moved,0,moved.Length);System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        foreach(var kv in remap){
                            // Leave the neck seam to the head's ring normals.
                            if(kv.Value<seam || (side==0)!=(points[kv.Value].x<0))continue;
                            moved[kv.Value]=delta[kv.Key];
                            var n=target[kv.Key];
                            if(n.sqrMagnitude>0)turned[kv.Value]=n-normals[kv.Value];
                            any|=moved[kv.Value].sqrMagnitude>0;
                        }
                        // Vertices split along a crease follow their source.
                        foreach(var t in twins){
                            if(t.y>=points.Length || t.x>=points.Length)continue;
                            moved[t.x]=moved[t.y];
                            if(turned[t.y].sqrMagnitude>0)turned[t.x]=turned[t.y]+normals[t.y]-normals[t.x];
                        }
                        if(!any)continue;
                        mesh.AddBlendShapeFrame(side==0?left:right,100,moved,turned,null);
                    }
                }
            }

            // Flex around the metatarsal heads at toe-off. A broad transition
            // across the ball avoids hinging a single row of the foot mesh.
            void ToeShapes(Mesh mesh,Vector3[] points,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                float h=rig.Dims.Height;
                var turn=Quaternion.Euler(-28*rig.Dims.Sex,0,0);
                for(int side=0;side<2;side++){
                    System.Array.Clear(moved,0,moved.Length);
                    System.Array.Clear(turned,0,turned.Length);
                    bool any=false;
                    foreach(var kv in remap){
                        int i=kv.Value;
                        var p=points[i]/h;
                        if(p.y>.065f || p.z<.048f || (side==0)!=(p.x<0))continue;
                        var offset=new Vector3(0,p.y-.016f,p.z-.062f);
                        float flex=Smooth(.048f,.079f,p.z);
                        moved[i]=(turn*offset-offset)*(h*flex);
                        turned[i]=(turn*normals[i]-normals[i])*flex;
                        any=true;
                    }
                    foreach(var pair in twins){
                        if(pair.x>=points.Length || pair.y>=points.Length)continue;
                        moved[pair.x]=moved[pair.y];
                        if(moved[pair.y].sqrMagnitude>0)
                            turned[pair.x]=(turn*normals[pair.x]-normals[pair.x])*Smooth(.048f,.079f,points[pair.x].z/h);
                    }
                    if(any)mesh.AddBlendShapeFrame(side==0?"Left toe roll":"Right toe roll",100,moved,turned,null);
                }
            }
        }
    }
}
