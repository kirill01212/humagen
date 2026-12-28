using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    // The contact model is built from the same registered hand vertices and
    // joints as the rendered mesh. All calculations use a mirrored wrist
    // frame in metres (negative X towards the palm, positive Z towards the thumb).
    internal sealed class HandContact
    {
        internal sealed class Gesture
        {
            internal readonly FingerPose[] fingers = new FingerPose[5];
            internal readonly float[] tilt = new float[5];
            internal readonly Quaternion[] thumb = new Quaternion[3];
            internal Vector3 web;
        }

        struct Vertex
        {
            internal Vector3 point;
            internal BoneWeight weight;
            internal int finger;
            internal float along;
            internal float dorsal;
        }

        struct Capsule
        {
            internal Vector3 a, b;
            internal float radius;
        }

        struct Triangle
        {
            internal int a, b, c;
            internal Triangle(int a, int b, int c) { this.a = a; this.b = b; this.c = c; }
        }

        internal sealed class Side
        {
            readonly int firstBone;
            readonly float sign;
            readonly Vector3[,] bind = new Vector3[5,4];
            readonly Capsule[,] phalanges = new Capsule[5,3];
            readonly Capsule[] palm = new Capsule[4];
            readonly Vertex[] vertices;
            readonly Triangle[] triangles;
            readonly Triangle[] palmTriangles;
            readonly int[] palmVertices;
            readonly (int,int)[] faceEdges;
            readonly int[][] adjacent;
            readonly float[] webMask;
            readonly Vector3[] laplacian;
            Vector3[] restNormals,restFaceNormals;
            readonly Vector3[][] webDelta = new Vector3[3][];
            readonly Vector3[][] webNormal = new Vector3[3][];
            readonly Vector3[,][] bendDelta = new Vector3[4,3][];
            readonly Vector3[,][] bendNormal = new Vector3[4,3][];
            readonly Dictionary<Vector3,int> byPattern = new Dictionary<Vector3,int>();
            readonly Matrix4x4 toSpread;
            internal readonly Gesture[] poses = new Gesture[4];
            internal readonly Quaternion[] clear = new Quaternion[3];
            internal readonly Quaternion[] fistApproach = new Quaternion[3];
            internal readonly float littleSeparation;
            Vector3 fistRouteAxis;
            float fistRouteDegrees;
            float closedRelease=.35f;
            Side canonical;
            RouteSurface retargetSurface;
            Gesture retargetPose;
            object commandOwner;
            ApproachCache approaches;
            SurfaceSampler retargetSampler;
            FingerPose[] previousRetargetFingers;
            float[] previousRetargetTilts;
            Vector3 previousRetargetWeb;
            float previousRetargetSeparation,previousRetargetRelease;
            HandPosePreset previousRetargetFrom,previousRetargetTarget;
            bool previousRetargetValid,previousRetargetSafe;

            Vector3 Canonical(Vector3 p) => new Vector3(sign*p.x,p.y,p.z);
            internal Quaternion Mirror(Quaternion q) => sign > 0 ? q : new Quaternion(q.x,-q.y,-q.z,q.w);

            internal Side(BodyRig rig, BodySurface surface, int side)
            {
                sign=side==0?-1:1;
                firstBone=21+side*15;
                int wrist=side==0?7:10;
                toSpread=rig.Inverse[wrist].inverse;
                for(int f=0;f<5;f++){
                    for(int k=0;k<3;k++)bind[f,k]=Canonical(rig.Bind[firstBone+3*f+k]-rig.Bind[wrist]);
                    var d=rig.Dims;
                    var raw=HandRigData.GetJoint(side,f+1,1,d.Sex);
                    var t=HandRigData.ShapePalm(d,raw)+(HandRigData.GetTip(side,f+1,d.Sex)-raw)*HandRigData.FingerLengthScale(d,f+1);
                    if(f==4)t.z+=.0035f;
                    bind[f,3]=Canonical(rig.Map(side==0?Region.ArmL:Region.ArmR,t)-rig.Bind[wrist]);
                }

                var list=new List<Vertex>(1700);
                var map=new int[HandRigData.MaxVertex];
                Array.Fill(map,-1);
                for(int source=0;source<map.Length;source++){
                    if(!HandRigData.TryGetFinger(source,out int finger,out int hand,out Vector4 coords) || hand!=side)continue;
                    int n=surface.lookup[source];
                    if(n<0)continue;
                    var v=surface.nodes[n];
                    map[source]=list.Count;
                    byPattern[v.pattern]=list.Count;
                    list.Add(new Vertex{point=Canonical(rig.Inverse[wrist].MultiplyPoint3x4(v.p)),weight=v.weight,finger=finger,along=coords.x,dorsal=coords.z});
                }
                vertices=list.ToArray();
                var faces=new List<Triangle>(3400);
                var palmFaces=new List<Triangle>();
                var neighbours=new List<int>[vertices.Length];
                for(int i=0;i<neighbours.Length;i++)neighbours[i]=new List<int>(8);
                void Link(int a,int b){if(!neighbours[a].Contains(b))neighbours[a].Add(b);if(!neighbours[b].Contains(a))neighbours[b].Add(a);}
                void Face(int a,int b,int c){
                    if(a<0||b<0||c<0)return;
                    var t=new Triangle(a,b,c);faces.Add(t);Link(a,b);Link(b,c);Link(c,a);
                    int palmCount=(vertices[a].finger==0?1:0)+(vertices[b].finger==0?1:0)+(vertices[c].finger==0?1:0);
                    if(palmCount>=2)palmFaces.Add(t);
                }
                var quads=BodyHuman.Data.quads;
                for(int i=0;i<quads.Length;i+=4){
                    int a=map[quads[i]],b=map[quads[i+1]],c=map[quads[i+2]],e=map[quads[i+3]];
                    if(a<0||b<0||c<0||e<0)continue;
                    Face(a,b,c);Face(a,c,e);
                }
                triangles=faces.ToArray();palmTriangles=palmFaces.ToArray();
                restNormals=new Vector3[vertices.Length];
                restFaceNormals=new Vector3[triangles.Length];
                for(int i=0;i<triangles.Length;i++){
                    var t=triangles[i];
                    Vector3 n=Vector3.Cross(vertices[t.b].point-vertices[t.a].point,vertices[t.c].point-vertices[t.a].point);
                    restFaceNormals[i]=n;
                    restNormals[t.a]+=n;restNormals[t.b]+=n;restNormals[t.c]+=n;
                }
                for(int i=0;i<restNormals.Length;i++)restNormals[i]=restNormals[i].normalized;
                var palmSet=new HashSet<int>();
                foreach(var t in palmTriangles){palmSet.Add(t.a);palmSet.Add(t.b);palmSet.Add(t.c);}
                palmVertices=new int[palmSet.Count];palmSet.CopyTo(palmVertices);
                var edges=new Dictionary<(int,int),int>();
                var pairs=new List<(int,int)>();
                for(int i=0;i<triangles.Length;i++){
                    var t=triangles[i];
                    void Edge(int a,int b){
                        var key=(Mathf.Min(a,b),Mathf.Max(a,b));
                        if(edges.TryGetValue(key,out int j))pairs.Add((j,i));
                        else edges.Add(key,i);
                    }
                    Edge(t.a,t.b);Edge(t.b,t.c);Edge(t.c,t.a);
                }
                faceEdges=pairs.ToArray();
                adjacent=new int[vertices.Length][];
                laplacian=new Vector3[vertices.Length];webMask=new float[vertices.Length];
                for(int i=0;i<vertices.Length;i++){
                    adjacent[i]=neighbours[i].ToArray();
                    var p=vertices[i].point;float distance=float.MaxValue;
                    for(int f=1;f<5;f++)distance=Mathf.Min(distance,(p-bind[f,0]).magnitude/Mathf.Max(.001f,Distance(f,0)));
                    if(vertices[i].finger!=1)webMask[i]=Figure.Smooth(.85f,.27f,distance);
                    if(adjacent[i].Length>0){
                        Vector3 sum=Vector3.zero;foreach(int j in adjacent[i])sum+=vertices[j].point;
                        laplacian[i]=sum/adjacent[i].Length-p;
                    }
                }
                FitCapsules();
                littleSeparation=LittleSeparation();
            }

            // The chart is private until both the contact corrections and the
            // motion tables are complete. Checkpoints never change solver inputs.
            internal IEnumerable<string> Solve()
            {
                yield return "Hand chart";
                BuildGestures();
                yield return "Hand gestures";
                foreach(var step in BuildBendFrames())yield return step;
                foreach(var step in BuildWeb(HandPosePreset.Grip,2))yield return step;
                var fist=poses[(int)HandPosePreset.Fist];
                var point=poses[(int)HandPosePreset.Point];
                CloseFinger(fist,2);CloseFinger(fist,3);
                SolveLittleContact(fist);
                for(int f=2;f<5;f++){
                    point.fingers[f]=fist.fingers[f];
                    point.tilt[f]=fist.tilt[f];
                }
                yield return "Finger contact";
                foreach(var step in BuildWeb(HandPosePreset.Fist,0))yield return step;
                SeatThumb(fist);
                Array.Copy(fist.thumb,point.thumb,3);
                yield return "Thumb contact";
                foreach(var step in BuildWeb(HandPosePreset.Point,1))yield return step;
                SeatThumb(point,true);
                yield return "Thumb contact";
                foreach(var step in FitIndexPad())yield return step;
                foreach(var step in ResolveThumbRoute())yield return step;
                foreach(var step in PlanMovingRoutes())yield return step;
                yield return "Hand routes";
                speed=new HandSpeed(this);
                restNormals=null;restFaceNormals=null;
            }

            // The registered hand charts, skin anchors and finger skeletons
            // are mirror pairs. Grade and solve once, then transform the same
            // corrections through the other wrist's own bind matrix.
            internal Side(BodyRig rig,Side right)
            {
                firstBone=21;sign=-1;toSpread=rig.Inverse[7].inverse;
                canonical=right;
                speed=right.speed;
                bind=right.bind;phalanges=right.phalanges;palm=right.palm;
                vertices=right.vertices;triangles=right.triangles;palmTriangles=right.palmTriangles;palmVertices=right.palmVertices;faceEdges=right.faceEdges;
                adjacent=right.adjacent;webMask=right.webMask;laplacian=right.laplacian;
                webDelta=right.webDelta;webNormal=right.webNormal;bendDelta=right.bendDelta;bendNormal=right.bendNormal;
                byPattern=right.byPattern;poses=right.poses;clear=right.clear;fistApproach=right.fistApproach;littleSeparation=right.littleSeparation;
                fistRouteAxis=right.fistRouteAxis;fistRouteDegrees=right.fistRouteDegrees;closedRelease=right.closedRelease;
            }

            float Distance(int f,int k)=>(bind[f,k+1]-bind[f,k]).magnitude;
            static float SegmentParameter(Vector3 p,Vector3 a,Vector3 b){
                var d=b-a;return Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(1e-12f,d.sqrMagnitude));
            }
            static float SegmentDistance(Vector3 p,Vector3 a,Vector3 b)=>(p-Vector3.LerpUnclamped(a,b,SegmentParameter(p,a,b))).magnitude;

            void FitCapsules()
            {
                for(int f=0;f<5;f++)for(int k=0;k<3;k++){
                    var a=bind[f,k];var b=bind[f,k+1];
                    float lo=k==0?.03f:k==1?.43f:.75f,hi=k==0?.37f:k==1?.69f:.97f;
                    float radius=0;
                    foreach(var v in vertices)if(v.finger==f+1 && v.along>=lo && v.along<=hi)
                        radius=Mathf.Max(radius,SegmentDistance(v.point,a,b));
                    phalanges[f,k]=new Capsule{a=a,b=b,radius=radius};
                }
                // Four longitudinal capsules cover the palm. Their radii
                // enclose the assigned real vertices and are used for broad contact.
                for(int f=0;f<4;f++){
                    Vector3 root=bind[f+1,0];
                    palm[f]=new Capsule{a=Vector3.Lerp(Vector3.zero,root,.15f),b=Vector3.Lerp(Vector3.zero,root,.83f)};
                }
                foreach(var v in vertices){
                    if(v.finger!=0)continue;
                    int nearest=0;float d=float.MaxValue;
                    for(int f=0;f<4;f++){
                        float x=SegmentDistance(v.point,palm[f].a,palm[f].b);
                        if(x<d){nearest=f;d=x;}
                    }
                    palm[nearest].radius=Mathf.Max(palm[nearest].radius,d);
                }
            }

            float LittleSeparation()
            {
                // The two narrowest adjacent metacarpal heads can crowd
                // the proximal pads in small, full hands. Read their lateral
                // supports directly, rather than using a sex/size threshold.
                float ring=float.MaxValue,little=float.MinValue;
                foreach(var v in vertices){
                    if(v.along<=.12f||v.along>=.32f||(v.finger!=4&&v.finger!=5))continue;
                    int f=v.finger-1;var c=phalanges[f,0];
                    float lateral=v.point.z-Vector3.LerpUnclamped(c.a,c.b,SegmentParameter(v.point,c.a,c.b)).z;
                    if(f==3)ring=Mathf.Min(ring,lateral);else little=Mathf.Max(little,lateral);
                }
                float gap=bind[3,0].z-bind[4,0].z+ring-little;
                float length=Distance(4,0);
                return Mathf.Min(10,Mathf.Atan2(Mathf.Max(0,.025f*length-gap),.3f*length)*Mathf.Rad2Deg);
            }

            void BuildGestures()
            {
                for(int p=0;p<4;p++){
                    var preset=(HandPosePreset)p;
                    var pose=poses[p]=new Gesture();
                    for(int f=0;f<5;f++){
                        pose.fingers[f]=Figure.PresetPose(preset,f);
                        pose.tilt[f]=Figure.FingerFlexTiltDeg[f];
                    }
                    // Distribute the same total flexion between the three
                    // joints, leaving room for the palmar crease at the MCP.
                    if(preset==HandPosePreset.Fist){
                        var a=pose.fingers[1];a.proximal-=4;a.intermediate+=4;a.spread-=4;pose.fingers[1]=a;pose.tilt[1]-=8;
                    }
                    if(preset==HandPosePreset.Fist||preset==HandPosePreset.Point){
                        var a=pose.fingers[2];a.proximal-=4;a.distal+=4;pose.fingers[2]=a;
                        a=pose.fingers[3];a.proximal-=8;a.distal+=8;pose.fingers[3]=a;
                        pose.web=preset==HandPosePreset.Fist?Vector3.right:Vector3.up;
                        if(preset==HandPosePreset.Fist)SolveLittleContact(pose);
                        else pose.tilt[4]=poses[(int)HandPosePreset.Fist].tilt[4];
                    }
                    if(preset==HandPosePreset.Grip)pose.web=Vector3.forward;
                    if(preset==HandPosePreset.Relaxed){
                        Quaternion r=Quaternion.identity;
                        for(int k=0;k<3;k++){r*=Figure.FingerRotation(1,0,pose.fingers[0],0,k);pose.thumb[k]=r;}
                    }else{
                        SolveThumb(preset,pose,pose.thumb,false);
                        if(preset==HandPosePreset.Fist)SolveThumb(preset,pose,fistApproach,true);
                    }
                }
                // Abduct the thumb before moving the other fingers. The
                // wide opening provides a clear route to the opposite pose.
                var rest=poses[(int)HandPosePreset.Relaxed].thumb;
                for(int k=0;k<3;k++){
                    Vector3 desired=k==0?new Vector3(-.45f,-.45f,.77f):k==1?new Vector3(-.43f,-.38f,.82f):new Vector3(-.42f,-.32f,.85f);
                    clear[k]=Quaternion.FromToRotation(rest[k]*(bind[0,k+1]-bind[0,k]),desired)*rest[k];
                }
            }

            void FingerChain(Gesture pose,int f,Vector3[,] joints,Quaternion[,] turns)
            {
                joints[f,0]=bind[f,0];Quaternion r=Quaternion.identity;
                for(int k=0;k<3;k++){
                    r=f==0?pose.thumb[k]:r*Figure.FingerRotation(1,f,pose.fingers[f],pose.tilt[f],k);
                    turns[f,k]=r;
                    joints[f,k+1]=joints[f,k]+r*(bind[f,k+1]-bind[f,k]);
                }
            }

            internal HandSpeed speed { get; private set; }

            // Canonical (right-handed) wrist coordinates, including the
            // same index seating used when the gesture is applied.
            internal Vector3 MotionTip(Gesture pose,int f)
            {
                var finger=pose.fingers[f];
                float tilt=pose.tilt[f];
                if(f==1)SeatIndex(ref finger,ref tilt);
                Vector3 tip=bind[f,0];
                Quaternion r=Quaternion.identity;
                for(int k=0;k<3;k++){
                    r=f==0?pose.thumb[k]:r*Figure.FingerRotation(1,f,finger,tilt,k);
                    tip+=r*(bind[f,k+1]-bind[f,k]);
                }
                return tip;
            }

            void SolveThumb(HandPosePreset preset,Gesture pose,Quaternion[] result,bool approach,float outward=0)
            {
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                for(int f=1;f<5;f++)FingerChain(pose,f,points,turns);
                float length=Distance(0,0);
                bool grasp=preset==HandPosePreset.Grip;
                var baseAim=grasp?new Vector3(-.76f,-.54f,.35f):new Vector3(-.85f,-.42f,.32f);
                var baseJoint=bind[0,0]+baseAim.normalized*length;
                Vector3 target;
                // Place the distal thumb outside the folded phalanges.
                // The proportions establish the opposition direction, and
                // the measured pad radii account for unusually broad fingers.
                float pad=phalanges[0,2].radius+phalanges[2,1].radius;
                if(!grasp){
                    // Lay the thumb across the index towards the middle
                    // phalanx of the middle finger. First approach its
                    // palmar side from outside, then settle the pad.
                    target=Vector3.Lerp(points[2,1],points[2,2],.65f);
                    target.x=points[2,2].x-Mathf.Max((approach?.70f:.45f)*length,.85f*pad);
                }else{
                    target=.70f*points[1,2]+.30f*points[2,2];
                    target.x=Mathf.Min(points[1,2].x,points[2,2].x)-Mathf.Max(.28f*length,.5f*pad);
                    target.y+=.24f*length;
                }
                target.x-=outward;
                // Two-link solution for the thumb MCP/IP chain, with the
                // bend on the outside of the hand. Bone lengths stay fixed.
                Vector3 aim=target-baseJoint;
                float l1=Distance(0,1),l2=Distance(0,2);
                float d=Mathf.Clamp(aim.magnitude,Mathf.Abs(l1-l2)+.00001f,l1+l2-.00001f);
                Vector3 axis=aim.normalized;
                Vector3 pole=Vector3.ProjectOnPlane(new Vector3(-.55f,.55f,.63f),axis).normalized;
                float along=(d*d+l1*l1-l2*l2)/(2*d);
                var middle=baseJoint+axis*along+pole*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
                target=baseJoint+axis*d;
                result[0]=ThumbFrame(0,baseJoint-bind[0,0],new Vector3(-1,0,1));
                result[1]=ThumbFrame(1,middle-baseJoint,Vector3.left);
                result[2]=ThumbFrame(2,target-middle,Vector3.left);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static Vector3 Min(Vector3 a,Vector3 b)=>new Vector3(a.x<b.x?a.x:b.x,a.y<b.y?a.y:b.y,a.z<b.z?a.z:b.z);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static Vector3 Max(Vector3 a,Vector3 b)=>new Vector3(a.x>b.x?a.x:b.x,a.y>b.y?a.y:b.y,a.z>b.z?a.z:b.z);

            struct ContactFace
            {
                internal Vector3 a,b,c,lo,hi;
                internal ContactFace(Triangle indices,Vector3[] p)
                {
                    a=p[indices.a];b=p[indices.b];c=p[indices.c];
                    lo=Min(a,Min(b,c));hi=Max(a,Max(b,c));
                }
            }

            int FingerOf(Triangle t)
            {
                int a=vertices[t.a].finger,b=vertices[t.b].finger,c=vertices[t.c].finger;
                return a==b||a==c?a:b==c?b:0;
            }

            Vector3 CorrectedPoint(Gesture pose,int i)
            {
                var v=vertices[i];
                Vector3 p=v.point;
                for(int g=0;g<3;g++)if(pose.web[g]>0)p+=pose.web[g]*webDelta[g][i];
                int f=v.finger-1;
                if(f<1)return p;
                float neutral=Figure.PresetPose(HandPosePreset.Relaxed,f).intermediate;
                float angle=Mathf.Clamp(pose.fingers[f].intermediate,neutral,f==2||f==3?100:90);
                // Unity interpolates the two PIP frames in degrees above
                // Relaxed, the same way as ApplyHandPose and HandContactShapes.
                if(angle>90)return p+Vector3.Lerp(bendDelta[f-1,1][i],bendDelta[f-1,2][i],(angle-90)/10);
                return p+(angle<45?((angle-neutral)/(45-neutral))*bendDelta[f-1,0][i]
                    :Vector3.Lerp(bendDelta[f-1,0][i],bendDelta[f-1,1][i],(angle-45)/45));
            }

            static float CrossYZ(Vector3 a,Vector3 b)=>a.y*b.z-a.z*b.y;

            readonly struct ProjectedFace
            {
                internal readonly ContactFace face;
                internal readonly Vector3 ab,ac,bc,ca;
                internal readonly float det;

                internal ProjectedFace(Triangle t,Vector3[] surface)
                {
                    face=new ContactFace(t,surface);
                    ab=face.b-face.a;ac=face.c-face.a;bc=face.c-face.b;ca=face.a-face.c;
                    det=CrossYZ(ab,ac);
                }
            }

            static void PointGap(Vector3 point,in ProjectedFace p,bool pointIsOuter,ref float gap)
            {
                var q=point-p.face.a;
                float det=p.det;
                if(Mathf.Abs(det)<1e-12f)return;
                float u=CrossYZ(q,p.ac)/det,v=CrossYZ(p.ab,q)/det;
                if(u<0||v<0||u+v>1)return;
                float x=p.face.a.x+u*p.ab.x+v*p.ac.x;
                gap=Mathf.Min(gap,pointIsOuter?x-point.x:point.x-x);
            }

            static void EdgeGap(Vector3 a0,Vector3 a,Vector3 b0,Vector3 b,ref float gap)
            {
                var q=b0-a0;
                float det=CrossYZ(a,b);
                if(Mathf.Abs(det)<1e-12f)return;
                float u=CrossYZ(q,b)/det,v=CrossYZ(q,a)/det;
                if(u<0||u>1||v<0||v>1)return;
                gap=Mathf.Min(gap,b0.x+v*b.x-a0.x-u*a.x);
            }

            // The palmar thumb must remain on the outside of the folded
            // middle finger. In the shared YZ projection, both triangular
            // surfaces are linear. Their closest signed X separation occurs
            // at a projected vertex or an intersection of projected edges.
            static void PrepareProjection(ProjectedFace[] inner,float[] prefixHi)
            {
                Array.Sort(inner,(a,b)=>a.face.lo.y.CompareTo(b.face.lo.y));
                float maximum=float.MinValue;
                for(int i=0;i<inner.Length;i++){
                    maximum=Mathf.Max(maximum,inner[i].face.hi.y);
                    prefixHi[i]=maximum;
                }
            }

            static float ProjectedGap(ProjectedFace[] outer,ProjectedFace[] inner,float[] prefixHi,float stopBelow)
            {
                float gap=float.MaxValue;
                for(int j=0;j<outer.Length;j++){
                    ref var a=ref outer[j];
                    int lo=0,hi=inner.Length;
                    while(lo<hi){int mid=(lo+hi)/2;if(prefixHi[mid]<a.face.lo.y)lo=mid+1;else hi=mid;}
                    for(int i=lo;i<inner.Length;i++){
                        ref var b=ref inner[i];
                        if(a.face.hi.y<b.face.lo.y)break;
                        if(b.face.hi.y<a.face.lo.y||a.face.hi.z<b.face.lo.z||
                            b.face.hi.z<a.face.lo.z||b.face.lo.x-a.face.hi.x>=gap)continue;
                        PointGap(a.face.a,b,true,ref gap);PointGap(a.face.b,b,true,ref gap);PointGap(a.face.c,b,true,ref gap);
                        PointGap(b.face.a,a,false,ref gap);PointGap(b.face.b,a,false,ref gap);PointGap(b.face.c,a,false,ref gap);
                        EdgeGap(a.face.a,a.ab,b.face.a,b.ab,ref gap);
                        EdgeGap(a.face.a,a.ab,b.face.b,b.bc,ref gap);
                        EdgeGap(a.face.a,a.ab,b.face.c,b.ca,ref gap);
                        EdgeGap(a.face.b,a.bc,b.face.a,b.ab,ref gap);
                        EdgeGap(a.face.b,a.bc,b.face.b,b.bc,ref gap);
                        EdgeGap(a.face.b,a.bc,b.face.c,b.ca,ref gap);
                        EdgeGap(a.face.c,a.ca,b.face.a,b.ab,ref gap);
                        EdgeGap(a.face.c,a.ca,b.face.b,b.bc,ref gap);
                        EdgeGap(a.face.c,a.ca,b.face.c,b.ca,ref gap);
                        // A bisection only needs to know which side of the
                        // threshold the true minimum lies on. An observed
                        // vertex or edge witness suffices for the negative side.
                        if(gap<stopBelow)return gap;
                    }
                }
                return gap;
            }

            static Quaternion RouteArc(Vector3 axis,float degrees,float progress)
            {
                return degrees==0?Quaternion.identity:Quaternion.AngleAxis(degrees*4*progress*(1-progress),axis);
            }

            static bool Closed(HandPosePreset p)=>p==HandPosePreset.Fist||p==HandPosePreset.Point;

            // Shared closed endpoints use only the excursion required for
            // the index finger to pass. Other gestures meet at the clear pose.
            internal float ReleasePeak(HandPosePreset from,HandPosePreset to)
            {
                return Closed(from)&&Closed(to)?closedRelease:1f;
            }

            // Measure a route by the actual articulated fingertip path.
            // The maximum per-finger arc keeps the timing meaningful when
            // the thumb stays seated during a change of index gesture.
            internal float RouteLength(HandPosePreset from,HandPosePreset to,float start,float end)
            {
                int ai=(int)from,bi=(int)to;
                var a=poses[ai>=0&&ai<poses.Length?ai:0];var b=poses[bi>=0&&bi<poses.Length?bi:0];
                float peak=ReleasePeak(from,to),maximum=0;
                for(int f=0;f<5;f++){
                    Vector3 previous=Vector3.zero;float length=0;
                    for(int j=0;j<=8;j++){
                        float t=Mathf.Lerp(start,end,j/8f),u=Figure.Smooth(.26f,.74f,t);
                        Vector3 point=bind[f,0];Quaternion rotation=Quaternion.identity;
                        var finger=FingerPose.Lerp(a.fingers[f],b.fingers[f],u);
                        float tilt=Mathf.Lerp(a.tilt[f],b.tilt[f],u);
                        bool first=t<=.5f;
                        float release=peak*(first?Figure.Smooth(0,.5f,t):Figure.Smooth(1,.5f,t));
                        for(int k=0;k<3;k++){
                            rotation=f==0?RouteTurn(first?from:to,k,release,fistRouteAxis,fistRouteDegrees)
                                :rotation*Figure.FingerRotation(1,f,finger,tilt,k);
                            point+=rotation*(bind[f,k+1]-bind[f,k]);
                        }
                        if(j>0)length+=Vector3.Distance(point,previous);
                        previous=point;
                    }
                    maximum=Mathf.Max(maximum,length);
                }
                return maximum;
            }

            Quaternion RouteTurn(HandPosePreset preset,int k,float u,Vector3 axis,float degrees)
            {
                int index=(int)preset;
                var from=poses[index>=0&&index<poses.Length?index:0].thumb;
                if(!Closed(preset))return Quaternion.Slerp(from[k],clear[k],u);
                // A spherical quadratic uses the palmar approach as a
                // control orientation, with no velocity break at that point.
                var a=Quaternion.Slerp(from[k],fistApproach[k],u);
                var b=Quaternion.Slerp(fistApproach[k],clear[k],u);
                return RouteArc(axis,degrees,u)*Quaternion.Slerp(a,b,u);
            }

            internal void ThumbRoute(HandPosePreset preset,float release,out Quaternion a,out Quaternion b,out Quaternion c)
            {
                a=RouteTurn(preset,0,release,fistRouteAxis,fistRouteDegrees);
                b=RouteTurn(preset,1,release,fistRouteAxis,fistRouteDegrees);
                c=RouteTurn(preset,2,release,fistRouteAxis,fistRouteDegrees);
            }

            // Reuse the relative triangle vertices for every separating axis.
            // The products and comparisons match the original SAT exactly.
            readonly struct FacePair
            {
                readonly Vector3 ab,ac,p,q,r;
                readonly float marginSquared;
                internal FacePair(in ContactFace a,in ContactFace b,float margin)
                {
                    ab=a.b-a.a;ac=a.c-a.a;
                    p=b.a-a.a;q=b.b-a.a;r=b.c-a.a;
                    marginSquared=margin*margin;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal bool Separates(Vector3 axis)
                {
                    float x=Vector3.Dot(axis,ab),y=Vector3.Dot(axis,ac);
                    float u=Vector3.Dot(axis,p),v=Vector3.Dot(axis,q),w=Vector3.Dot(axis,r);
                    float gap=Mathf.Max(Mathf.Min(u,Mathf.Min(v,w))-Mathf.Max(0,Mathf.Max(x,y)),
                        Mathf.Min(0,Mathf.Min(x,y))-Mathf.Max(u,Mathf.Max(v,w)));
                    return gap>0&&gap*gap>marginSquared*axis.sqrMagnitude;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal bool EdgeSeparates(Vector3 edge,Vector3 normal,Vector3 ab,Vector3 bc,Vector3 ca)
                {
                    return Separates(Vector3.Cross(edge,ab))||Separates(Vector3.Cross(edge,bc))||
                        Separates(Vector3.Cross(edge,ca))||Separates(Vector3.Cross(edge,normal));
                }
            }

            static bool FacesNear(in ContactFace a,in ContactFace b,float margin)
            {
                if(a.hi.x+margin<b.lo.x||b.hi.x+margin<a.lo.x||
                    a.hi.y+margin<b.lo.y||b.hi.y+margin<a.lo.y||
                    a.hi.z+margin<b.lo.z||b.hi.z+margin<a.lo.z)return false;
                var ab=b.b-b.a;var bc=b.c-b.b;var ca=b.a-b.c;
                var n=Vector3.Cross(a.b-a.a,a.c-a.a);
                var m=Vector3.Cross(ab,b.c-b.a);
                var pair=new FacePair(a,b,margin);
                return !pair.Separates(n)&&!pair.Separates(m)&&
                    !pair.EdgeSeparates(a.b-a.a,n,ab,bc,ca)&&
                    !pair.EdgeSeparates(a.c-a.b,n,ab,bc,ca)&&
                    !pair.EdgeSeparates(a.a-a.c,n,ab,bc,ca)&&
                    !pair.Separates(Vector3.Cross(ab,m))&&
                    !pair.Separates(Vector3.Cross(bc,m))&&
                    !pair.Separates(Vector3.Cross(ca,m));
            }

            bool ThumbWeight(int v)
            {
                var w=vertices[v].weight;
                return (w.weight0>0&&w.boneIndex0>=firstBone&&w.boneIndex0<firstBone+3)||
                    (w.weight1>0&&w.boneIndex1>=firstBone&&w.boneIndex1<firstBone+3);
            }

            static bool StrictOverlap(in ContactFace a,in ContactFace b)
            {
                if(a.hi.x<b.lo.x||b.hi.x<a.lo.x||a.hi.y<b.lo.y||b.hi.y<a.lo.y||
                    a.hi.z<b.lo.z||b.hi.z<a.lo.z)return false;
                bool Straddles(in ContactFace p,in ContactFace q){
                    var n=Vector3.Cross(p.b-p.a,p.c-p.a);
                    float x=Vector3.Dot(n,q.a-p.a),y=Vector3.Dot(n,q.b-p.a),z=Vector3.Dot(n,q.c-p.a);
                    return Mathf.Min(x,Mathf.Min(y,z))<0&&Mathf.Max(x,Mathf.Max(y,z))>0;
                }
                return Straddles(a,b)&&Straddles(b,a)&&FacesNear(a,b,0);
            }

            static bool SharedVertex(Triangle a,Triangle b)
            {
                return a.a==b.a||a.a==b.b||a.a==b.c||
                    a.b==b.a||a.b==b.b||a.b==b.c||
                    a.c==b.a||a.c==b.b||a.c==b.c;
            }

            IEnumerable<string> ResolveThumbRoute()
            {
                var moving=new List<Triangle>(550);
                var index=new List<Triangle>(240);
                var used=new bool[vertices.Length];
                var dynamicVertices=new List<int>(260);
                void Track(int v){if(!used[v]&&ThumbWeight(v)){used[v]=true;dynamicVertices.Add(v);}}
                foreach(var t in triangles){
                    int f=FingerOf(t);
                    if((f==0||f==1)&&(ThumbWeight(t.a)||ThumbWeight(t.b)||ThumbWeight(t.c))){
                        moving.Add(t);
                        // Each candidate only reskins the thumb and thenar
                        // vertices whose actual bone matrices can change.
                        Track(t.a);Track(t.b);Track(t.c);
                    }else if(f==2&&Mathf.Max(vertices[t.a].along,Mathf.Max(vertices[t.b].along,vertices[t.c].along))>=.70f)
                        index.Add(t);
                }
                var pose=poses[(int)HandPosePreset.Fist];
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                var corrected=new Vector3[vertices.Length];var surface=new Vector3[vertices.Length];
                for(int f=0;f<5;f++)FingerChain(pose,f,points,turns);
                for(int i=0;i<corrected.Length;i++){
                    corrected[i]=CorrectedPoint(pose,i);
                    surface[i]=Blend(vertices[i],corrected[i],points,turns);
                }
                var indexFaces=new ContactFace[index.Count];
                Vector3 lo=Vector3.one*float.MaxValue,hi=Vector3.one*float.MinValue;
                for(int i=0;i<index.Count;i++){
                    indexFaces[i]=new ContactFace(index[i],surface);
                    lo=Min(lo,indexFaces[i].lo);hi=Max(hi,indexFaces[i].hi);
                }
                var indexOrder=new int[indexFaces.Length];
                for(int i=0;i<indexOrder.Length;i++)indexOrder[i]=i;
                Array.Sort(indexOrder,(a,b)=>indexFaces[a].lo.x.CompareTo(indexFaces[b].lo.x));
                var prefixHi=new float[indexOrder.Length];
                float maximum=float.MinValue;
                for(int i=0;i<indexOrder.Length;i++){
                    maximum=Mathf.Max(maximum,indexFaces[indexOrder[i]].hi.x);
                    prefixHi[i]=maximum;
                }
                float margin=.018f*phalanges[0,2].radius;
                bool SafeRoute(Vector3 axis,float angle,int steps)
                {
                    for(int j=0;j<=steps;j++){
                        float u=j/(float)steps;
                        points[0,0]=bind[0,0];
                        for(int k=0;k<3;k++){
                            turns[0,k]=RouteTurn(HandPosePreset.Fist,k,u,axis,angle);
                            points[0,k+1]=points[0,k]+turns[0,k]*(bind[0,k+1]-bind[0,k]);
                        }
                        foreach(int i in dynamicVertices)surface[i]=Blend(vertices[i],corrected[i],points,turns);
                        // The fixed curled index is broad-phased before the
                        // triangle distance test. Stop at the first contact.
                        foreach(var t in moving){
                            var face=new ContactFace(t,surface);
                            if(face.hi.x+margin<lo.x||hi.x+margin<face.lo.x||
                                face.hi.y+margin<lo.y||hi.y+margin<face.lo.y||
                                face.hi.z+margin<lo.z||hi.z+margin<face.lo.z)continue;
                            // Prefix maxima discard only faces that fail
                            // the original X-axis bounds test. The complete
                            // narrow-phase predicate is unchanged.
                            int l=0,h=indexOrder.Length;
                            while(l<h){int mid=(l+h)/2;if(prefixHi[mid]+margin<face.lo.x)l=mid+1;else h=mid;}
                            for(int candidate=l;candidate<indexOrder.Length;candidate++){
                                int i=indexOrder[candidate];
                                if(face.hi.x+margin<indexFaces[i].lo.x)break;
                                if(FacesNear(face,indexFaces[i],margin)&&!SharedVertex(t,index[i]))return false;
                            }
                        }
                    }
                    return true;
                }

                yield return "Thumb route";
                if(SafeRoute(Vector3.zero,0,24))yield break;
                // Choose the smallest continuous CMC detour in the wrist
                // frame. A global turn of the complete chain preserves MCP
                // and IP angles while the thenar pad clears the index tip.
                Vector3[] axes={Vector3.back,Vector3.forward,Vector3.right,Vector3.left,Vector3.up,Vector3.down,
                    new Vector3(1,1,0).normalized,new Vector3(1,-1,0).normalized,
                    new Vector3(-1,1,0).normalized,new Vector3(-1,-1,0).normalized,
                    new Vector3(0,1,1).normalized,new Vector3(0,1,-1).normalized,
                    new Vector3(0,-1,1).normalized,new Vector3(0,-1,-1).normalized};
                float previous=0;
                foreach(float angle in new[]{1f,2f,4f,8f,12f}){
                    foreach(var axis in axes){
                        yield return "Thumb route";
                        if(!SafeRoute(axis,angle,40)||!SafeRoute(axis,angle,80))continue;
                        float a=previous,b=angle;
                        for(int i=0;i<4;i++){
                            float mid=(a+b)*.5f;
                            yield return "Thumb route";
                            if(SafeRoute(axis,mid,80))b=mid;else a=mid;
                        }
                        fistRouteAxis=axis;fistRouteDegrees=b;
                        yield break;
                    }
                    previous=angle;
                }
                // Keep the ordinary release if no bounded geometric detour
                // clears the tip; the complete mesh check reports any residual.
            }

            const uint WebDependency=1u<<20;
            static int RelativeBone(int bone,int first){
                int r=bone-first;
                return r<0||r>=15?15:r;
            }
            // Zero correction fields leave every nonzero coordinate exactly
            // unchanged. Keep the full dependencies for points on an axis
            // so that signed zero follows the original arithmetic as well.
            uint VertexDependencies(int index){
                ref var v=ref vertices[index];
                int f=v.finger-1;
                uint mask=(1u<<RelativeBone(v.weight.boneIndex0,firstBone))|
                    (1u<<RelativeBone(v.weight.boneIndex1,firstBone));
                bool onAxis=v.point.x==0||v.point.y==0||v.point.z==0;
                bool hasWeb=onAxis;
                for(int g=0;g<3&&!hasWeb;g++)hasWeb=!webDelta[g][index].Equals(Vector3.zero);
                if(v.finger==1)mask|=WebDependency;
                if(hasWeb)mask|=WebDependency;
                if(f>=1){
                    bool hasBend=hasWeb;
                    for(int frame=0;frame<(f==2||f==3?3:2)&&!hasBend;frame++)
                        hasBend=!bendDelta[f-1,frame][index].Equals(Vector3.zero);
                    if(hasBend)mask|=1u<<(15+f);
                }
                return mask;
            }

            // Both parts of the contact surface have fixed topology.
            // Refit their bounds from the posed vertices, then visit pairs
            // of overlapping nodes. Faces are materialized only in the
            // leaves reached by the query.
            sealed class RouteSurface
            {
                struct Node
                {
                    internal int start,count,left,right,vertexStart,vertexCount;
                    internal uint dependencies,groups;
                    internal Vector3 lo,hi;
                }

                readonly Side side;
                readonly int[] order,leafVertices;
                readonly ContactFace[] faces;
                readonly int[] faceGeneration;
                readonly uint[] faceDependencies;
                readonly byte[] faceGroup;
                readonly bool[] changedVertices,changedNodes;
                readonly Vector3[][] cleanPoses=new Vector3[3][];
                bool comparePose;
                readonly Node[] nodes;
                readonly int movingRoot,palmRoot,fingerRoot;
                readonly float baseMargin;
                int generation;
                uint lastChanged=uint.MaxValue;
                uint fingerDirty=uint.MaxValue,palmDirty=uint.MaxValue,webIndexDirty=uint.MaxValue,queryDirty=uint.MaxValue;
                float lastFingerMargin;
                Vector3[] previousSurface;
                float margin;

                internal RouteSurface(Side side,uint[] dependencies)
                {
                    this.side=side;
                    var triangles=side.triangles;
                    var moving=new List<int>();var palm=new List<int>();var fingers=new List<int>();
                    var centre=new Vector3[triangles.Length];
                    for(int i=0;i<triangles.Length;i++){
                        var f=triangles[i];int g=side.FingerOf(f);
                        if(g==1||g==0&&(side.ThumbWeight(f.a)||side.ThumbWeight(f.b)||side.ThumbWeight(f.c)))moving.Add(i);
                        else if(g>=2)fingers.Add(i);
                        else palm.Add(i);
                        centre[i]=(side.vertices[f.a].point+side.vertices[f.b].point+side.vertices[f.c].point)/3;
                    }
                    int movingCount=moving.Count;
                    moving.AddRange(palm);moving.AddRange(fingers);
                    order=moving.ToArray();
                    faces=new ContactFace[triangles.Length];
                    faceGeneration=new int[triangles.Length];
                    faceDependencies=new uint[triangles.Length];
                    faceGroup=new byte[triangles.Length];
                    changedVertices=new bool[side.vertices.Length];
                    for(int i=0;i<triangles.Length;i++){
                        var t=triangles[i];faceDependencies[i]=dependencies[t.a]|dependencies[t.b]|dependencies[t.c];
                        faceGroup[i]=(byte)side.FingerOf(t);
                    }
                    var tree=new List<Node>();
                    var indices=new List<int>();
                    int Build(int start,int length){
                        int i=tree.Count;
                        var node=new Node{start=start,count=length};
                        tree.Add(node);
                        if(length<=8){
                            node.vertexStart=indices.Count;
                            void Add(int v){
                                for(int j=node.vertexStart;j<indices.Count;j++)if(indices[j]==v)return;
                                indices.Add(v);
                            }
                            for(int j=start;j<start+length;j++){
                                var t=triangles[order[j]];
                                Add(t.a);Add(t.b);Add(t.c);
                            }
                            node.vertexCount=indices.Count-node.vertexStart;
                            for(int j=node.vertexStart;j<indices.Count;j++)node.dependencies|=dependencies[indices[j]];
                            for(int j=start;j<start+length;j++)node.groups|=1u<<faceGroup[order[j]];
                        }else{
                            Vector3 lo=centre[order[start]],hi=lo;
                            for(int j=start+1;j<start+length;j++){
                                lo=Min(lo,centre[order[j]]);
                                hi=Max(hi,centre[order[j]]);
                            }
                            var span=hi-lo;
                            int axis=span.x>span.y?0:1;if(span.z>span[axis])axis=2;
                            Array.Sort(order,start,length,Comparer<int>.Create((a,b)=>centre[a][axis].CompareTo(centre[b][axis])));
                            int split=length/2;
                            node.left=Build(start,split);
                            node.right=Build(start+split,length-split);
                            node.dependencies=tree[node.left].dependencies|tree[node.right].dependencies;
                            node.groups=tree[node.left].groups|tree[node.right].groups;
                        }
                        tree[i]=node;
                        return i;
                    }
                    movingRoot=Build(0,movingCount);
                    palmRoot=Build(movingCount,palm.Count);
                    fingerRoot=Build(movingCount+palm.Count,fingers.Count);
                    nodes=tree.ToArray();changedNodes=new bool[nodes.Length];
                    leafVertices=indices.ToArray();
                    baseMargin=.018f*side.phalanges[0,2].radius;
                }

                void Refit(int index,Vector3[] surface,uint changed)
                {
                    ref var node=ref nodes[index];
                    if((node.dependencies&changed)==0)return;
                    if(node.left!=0){
                        Refit(node.left,surface,changed);
                        Refit(node.right,surface,changed);
                        ref var a=ref nodes[node.left];ref var b=ref nodes[node.right];
                        node.lo=Min(a.lo,b.lo);
                        node.hi=Max(a.hi,b.hi);
                    }else{
                        Vector3 lo=surface[leafVertices[node.vertexStart]],hi=lo;
                        int end=node.vertexStart+node.vertexCount;
                        for(int j=node.vertexStart+1;j<end;j++){
                            var p=surface[leafVertices[j]];
                            lo.x=lo.x<p.x?lo.x:p.x;hi.x=hi.x>p.x?hi.x:p.x;
                            lo.y=lo.y<p.y?lo.y:p.y;hi.y=hi.y>p.y?hi.y:p.y;
                            lo.z=lo.z<p.z?lo.z:p.z;hi.z=hi.z>p.z?hi.z:p.z;
                        }
                        node.lo=lo;node.hi=hi;
                    }
                }

                ref ContactFace Face(int index,Vector3[] surface)
                {
                    if(faceGeneration[index]!=generation){
                        // The preceding sample's triangle remains exact if none
                        // of its vertex dependencies changed. A skipped sample
                        // is rematerialized, since it may have changed earlier.
                        if(faceGeneration[index]!=generation-1||generation==1||(faceDependencies[index]&lastChanged)!=0)
                            faces[index]=new ContactFace(side.triangles[index],surface);
                        faceGeneration[index]=generation;
                    }
                    return ref faces[index];
                }

                bool Overlap(int first,int second,Vector3[] surface,bool strict,uint firstGroups=uint.MaxValue,uint secondGroups=uint.MaxValue)
                {
                    ref var a=ref nodes[first];
                    ref var b=ref nodes[second];
                    if(firstGroups!=uint.MaxValue&&(a.groups&firstGroups)==0||secondGroups!=uint.MaxValue&&(b.groups&secondGroups)==0)return false;
                    if(comparePose?!changedNodes[first]&&!changedNodes[second]:((a.dependencies|b.dependencies)&queryDirty)==0)return false;
                    if(a.hi.x+margin<b.lo.x||b.hi.x+margin<a.lo.x||
                        a.hi.y+margin<b.lo.y||b.hi.y+margin<a.lo.y||
                        a.hi.z+margin<b.lo.z||b.hi.z+margin<a.lo.z)return false;
                    if(a.left!=0&&(b.left==0||a.count>=b.count))
                        return Overlap(a.left,second,surface,strict,firstGroups,secondGroups)||Overlap(a.right,second,surface,strict,firstGroups,secondGroups);
                    if(b.left!=0)return Overlap(first,b.left,surface,strict,firstGroups,secondGroups)||Overlap(first,b.right,surface,strict,firstGroups,secondGroups);
                    for(int j=a.start;j<a.start+a.count;j++){
                        int moving=order[j];
                        if(firstGroups!=uint.MaxValue&&(firstGroups&(1u<<faceGroup[moving]))==0)continue;
                        ref var f=ref Face(moving,surface);
                        if(f.hi.x+margin<b.lo.x||b.hi.x+margin<f.lo.x||
                            f.hi.y+margin<b.lo.y||b.hi.y+margin<f.lo.y||
                            f.hi.z+margin<b.lo.z||b.hi.z+margin<f.lo.z)continue;
                        for(int k=b.start;k<b.start+b.count;k++){
                            int other=order[k];
                            if(secondGroups!=uint.MaxValue&&(secondGroups&(1u<<faceGroup[other]))==0)continue;
                            if(comparePose?!FaceChanged(moving)&&!FaceChanged(other):((faceDependencies[moving]|faceDependencies[other])&queryDirty)==0)continue;
                            if(SharedVertex(side.triangles[moving],side.triangles[other]))continue;
                            ref var g=ref Face(other,surface);
                            if(strict?StrictOverlap(f,g):FacesNear(f,g,margin))return true;
                        }
                    }
                    return false;
                }

                bool FaceChanged(int index)
                {
                    var t=side.triangles[index];return changedVertices[t.a]||changedVertices[t.b]||changedVertices[t.c];
                }

                bool SelfOverlap(int index,Vector3[] surface)
                {
                    if(comparePose&&!changedNodes[index])return false;
                    ref var node=ref nodes[index];
                    if(node.left!=0)return SelfOverlap(node.left,surface)||SelfOverlap(node.right,surface)||Overlap(node.left,node.right,surface,true);
                    for(int i=node.start;i<node.start+node.count;i++)for(int j=i+1;j<node.start+node.count;j++){
                        int a=order[i],b=order[j];
                        if(comparePose&&!FaceChanged(a)&&!FaceChanged(b))continue;
                        if(SharedVertex(side.triangles[a],side.triangles[b]))continue;
                        if(StrictOverlap(Face(a,surface),Face(b,surface)))return true;
                    }
                    return false;
                }

                // The moving thenar web is part of the thumb-weighted
                // surface. A closer index must keep its established release
                // corridor clear at the same margin as an interrupted command.
                internal bool WebIndexSafe(Vector3[] surface,uint changed)
                {
                    Prepare(surface,changed);
                    margin=baseMargin*2.25f;queryDirty=webIndexDirty;
                    bool safe=!Overlap(movingRoot,fingerRoot,surface,false,1u,1u<<2);
                    if(safe)webIndexDirty=0;
                    queryDirty=uint.MaxValue;margin=0;
                    return safe;
                }

                internal void EndPoseChecks()=>Array.Clear(cleanPoses,0,cleanPoses.Length);

                internal bool PoseSafe(Vector3[] surface,uint changed,int reference)
                {
                    Prepare(surface,changed,true);
                    // Each reference was checked against every triangle pair.
                    // A pair of exactly unchanged triangles retains that proof,
                    // even if Fist and Point have different web blend weights.
                    var clean=cleanPoses[reference];comparePose=clean!=null;
                    if(comparePose){
                        for(int i=0;i<surface.Length;i++)changedVertices[i]=!surface[i].Equals(clean[i]);
                        for(int i=nodes.Length-1;i>=0;i--){
                            ref var node=ref nodes[i];
                            bool dirty=false;
                            if(node.left!=0)dirty=changedNodes[node.left]||changedNodes[node.right];
                            else for(int j=node.vertexStart;j<node.vertexStart+node.vertexCount&&!dirty;j++)dirty=changedVertices[leafVertices[j]];
                            changedNodes[i]=dirty;
                        }
                    }
                    margin=0;queryDirty=uint.MaxValue;
                    bool safe=!Overlap(movingRoot,palmRoot,surface,true)&&!Overlap(movingRoot,fingerRoot,surface,true)&&
                        !Overlap(palmRoot,fingerRoot,surface,true)&&!SelfOverlap(movingRoot,surface)&&!SelfOverlap(palmRoot,surface)&&!SelfOverlap(fingerRoot,surface);
                    comparePose=false;
                    if(safe){if(clean==null)cleanPoses[reference]=(Vector3[])surface.Clone();else Array.Copy(surface,clean,surface.Length);}
                    return safe;
                }

                static float BoxDistance(in Vector3 p,in Node n)
                {
                    float d=0,v=n.lo.x-p.x;if(v>0)d=v*v;else{v=p.x-n.hi.x;if(v>0)d=v*v;}
                    v=n.lo.y-p.y;if(v>0)d+=v*v;else{v=p.y-n.hi.y;if(v>0)d+=v*v;}
                    v=n.lo.z-p.z;if(v>0)d+=v*v;else{v=p.z-n.hi.z;if(v>0)d+=v*v;}
                    return d;
                }

                static float TriangleDistance(Vector3 p,in ContactFace t)
                {
                    var ab=t.b-t.a;var ac=t.c-t.a;var ap=p-t.a;
                    float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
                    if(d1<=0&&d2<=0)return ap.sqrMagnitude;
                    var bp=p-t.b;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
                    if(d3>=0&&d4<=d3)return bp.sqrMagnitude;
                    float vc=d1*d4-d3*d2;
                    if(vc<=0&&d1>=0&&d3<=0)return (ap-ab*(d1/(d1-d3))).sqrMagnitude;
                    var cp=p-t.c;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
                    if(d6>=0&&d5<=d6)return cp.sqrMagnitude;
                    float vb=d5*d2-d1*d6;
                    if(vb<=0&&d2>=0&&d6<=0)return (ap-ac*(d2/(d2-d6))).sqrMagnitude;
                    float va=d3*d6-d5*d4;
                    if(va<=0&&d4-d3>=0&&d5-d6>=0)
                        return (bp-(t.c-t.b)*((d4-d3)/((d4-d3)+(d5-d6)))).sqrMagnitude;
                    float sum=va+vb+vc;
                    if(sum==0)return Mathf.Min(ap.sqrMagnitude,Mathf.Min(bp.sqrMagnitude,cp.sqrMagnitude));
                    return (ap-ab*(vb/sum)-ac*(vc/sum)).sqrMagnitude;
                }

                void Nearest(int index,Vector3 p,Vector3[] surface,int group,int otherGroup,
                    ref float best,ref Vector3 normal)
                {
                    ref var node=ref nodes[index];
                    if((node.groups&(1u<<group|1u<<otherGroup))==0||BoxDistance(p,node)>best)return;
                    if(node.left!=0){
                        int a=node.left,b=node.right;uint groups=1u<<group|1u<<otherGroup;
                        if((nodes[a].groups&groups)==0){Nearest(b,p,surface,group,otherGroup,ref best,ref normal);return;}
                        if((nodes[b].groups&groups)==0){Nearest(a,p,surface,group,otherGroup,ref best,ref normal);return;}
                        if(BoxDistance(p,nodes[a])>BoxDistance(p,nodes[b]))(a,b)=(b,a);
                        Nearest(a,p,surface,group,otherGroup,ref best,ref normal);
                        Nearest(b,p,surface,group,otherGroup,ref best,ref normal);
                        return;
                    }
                    for(int j=node.start;j<node.start+node.count;j++){
                        int idx=order[j];int g=faceGroup[idx];
                        if(g!=group&&g!=otherGroup)continue;
                        ref var face=ref Face(idx,surface);
                        float box=0,v=face.lo.x-p.x;if(v>0)box=v*v;else{v=p.x-face.hi.x;if(v>0)box=v*v;}
                        v=face.lo.y-p.y;if(v>0)box+=v*v;else{v=p.y-face.hi.y;if(v>0)box+=v*v;}
                        v=face.lo.z-p.z;if(v>0)box+=v*v;else{v=p.z-face.hi.z;if(v>0)box+=v*v;}
                        if(box>best)continue;
                        float d=TriangleDistance(p,face);
                        if(d<best){
                            best=d;
                            var n=Vector3.Cross(face.b-face.a,face.c-face.a);
                            float length=n.magnitude;
                            normal=length>0?n/length:Vector3.zero;
                        }
                    }
                }

                // Integrate the portion of the distal skin facing the
                // opposing surface. A smaller average gap alone can leave
                // the actual pad unsupported.
                internal float Support(int[] patch,Vector3[] surface,Vector3 palmar,float winding)
                {
                    float total=0,held=0;
                    foreach(int i in patch){
                        ref var face=ref Face(i,surface);
                        var n=Vector3.Cross(face.b-face.a,face.c-face.a);
                        float area=n.magnitude;
                        if(area==0)continue;
                        n*=winding/area;
                        if(Vector3.Dot(n,palmar)<=.5f)continue;
                        total+=area;
                        var centre=(face.a+face.b+face.c)/3;
                        void Sample(Vector3 p){
                            float best=.003f*.003f;
                            var normal=Vector3.zero;
                            Nearest(palmRoot,p,surface,0,0,ref best,ref normal);
                            Nearest(movingRoot,p,surface,0,0,ref best,ref normal);
                            if(Vector3.Dot(n,normal)*winding<-.3f)held+=area/3;
                        }
                        Sample((centre+face.a)*.5f);
                        Sample((centre+face.b)*.5f);
                        Sample((centre+face.c)*.5f);
                    }
                    return total>0?held/total:0;
                }

                // Area-weighted distance and opposing orientation of the
                // anatomical pad/side patch, instead of one closest tip.
                internal float PatchGap(int[] patch,Vector3[] surface,int group,int otherGroup,float radius)
                {
                    float total=0,weight=0;Vector3 last=Vector3.zero;float lastDistance=float.MaxValue;
                    foreach(int i in patch){
                        ref var face=ref Face(i,surface);
                        var n=Vector3.Cross(face.b-face.a,face.c-face.a);
                        float area=n.magnitude;if(area==0)continue;
                        float best=float.MaxValue;Vector3 other=Vector3.zero;var centre=(face.a+face.b+face.c)/3;
                        // The neighbouring face bounds the distance from above.
                        if(lastDistance<1){float bound=(lastDistance+(centre-last).magnitude)*1.0005f+1e-6f;best=bound*bound;}
                        Nearest(group==0?palmRoot:fingerRoot,centre,surface,group,otherGroup,ref best,ref other);
                        if(best!=float.MaxValue){last=centre;lastDistance=Mathf.Sqrt(best);}
                        if(best==float.MaxValue)continue;
                        total+=area*(Mathf.Sqrt(best)+.15f*radius*Mathf.Max(0,Vector3.Dot(n/area,other)+.3f));
                        weight+=area;
                    }
                    return weight==0?float.MaxValue:total/weight;
                }

                // Refine the minimum on both surfaces. Comparing just the
                // centroids biases the gap toward the coarser triangulation.
                internal float PalmGap(int[] patch,Vector3[] surface,float radius)
                {
                    float best=radius*radius;
                    foreach(int i in patch){
                        ref var a=ref Face(i,surface);
                        // Thumb-weighted web faces are also part of the palm.
                        GridDistance(palmRoot,a,surface,0,ref best);
                        GridDistance(movingRoot,a,surface,0,ref best);
                    }
                    return Mathf.Sqrt(best);
                }
                void GridDistance(int index,ContactFace a,Vector3[] surface,int group,ref float best)
                {
                    ref var node=ref nodes[index];
                    if((node.groups&(1u<<group))==0)return;
                    float x=Mathf.Max(0,Mathf.Max(a.lo.x-node.hi.x,node.lo.x-a.hi.x));
                    float y=Mathf.Max(0,Mathf.Max(a.lo.y-node.hi.y,node.lo.y-a.hi.y));
                    float z=Mathf.Max(0,Mathf.Max(a.lo.z-node.hi.z,node.lo.z-a.hi.z));
                    if(x*x+y*y+z*z>=best)return;
                    if(node.left!=0){
                        GridDistance(node.left,a,surface,group,ref best);
                        GridDistance(node.right,a,surface,group,ref best);return;
                    }
                    for(int j=node.start;j<node.start+node.count;j++){
                        int id=order[j];if(faceGroup[id]!=group)continue;
                        ref var b=ref Face(id,surface);
                        for(int k=0;k<=6;k++)for(int l=0;l<=6-k;l++){
                            var q=a.a+((a.b-a.a)*k+(a.c-a.a)*l)/6f;
                            if(TriangleDistance(q,b)>=best)continue;
                            for(int m=0;m<=6;m++)for(int n=0;n<=6-m;n++){
                                var p=b.a+((b.b-b.a)*m+(b.c-b.a)*n)/6f;
                                best=Mathf.Min(best,(p-q).sqrMagnitude);
                            }
                        }
                    }
                }

                internal bool PatchChanges(int[] patch,int group,uint changes)
                {
                    foreach(int i in patch)if((faceDependencies[i]&changes)!=0)return true;
                    for(int i=0;i<faceGroup.Length;i++)if(faceGroup[i]==group&&(faceDependencies[i]&changes)!=0)return true;
                    return false;
                }

                internal void Prepare(Vector3[] surface,uint changed,bool sampled=false)
                {
                    // A different surface buffer has no shared sampling
                    // history. Initialize all bounds, including the wrist.
                    if(!sampled&&!ReferenceEquals(surface,previousSurface))changed=uint.MaxValue;
                    previousSurface=surface;lastChanged=changed;
                    fingerDirty|=changed;palmDirty|=changed;webIndexDirty|=changed;
                    if(++generation==0){Array.Clear(faceGeneration,0,faceGeneration.Length);generation=1;}
                    Refit(movingRoot,surface,changed);
                    Refit(palmRoot,surface,changed);
                    Refit(fingerRoot,surface,changed);
                }

                internal bool Safe(Vector3[] surface,uint changed,float safety=1)
                {
                    Prepare(surface,changed);
                    // Only a fully cleared pair of surfaces establishes a
                    // reusable proof. Changes accumulate even after a failed
                    // or short-circuited query. Margin changes invalidate the
                    // finger proof, while the palm always uses zero margin.
                    margin=baseMargin*safety;
                    if(margin!=lastFingerMargin)fingerDirty=uint.MaxValue;
                    queryDirty=fingerDirty;
                    bool fingerHit=Overlap(movingRoot,fingerRoot,surface,false);
                    queryDirty=uint.MaxValue;
                    if(fingerHit)return false;
                    fingerDirty=0;lastFingerMargin=margin;
                    margin=0;queryDirty=palmDirty;
                    bool palmHit=Overlap(movingRoot,palmRoot,surface,true);
                    queryDirty=uint.MaxValue;
                    if(!palmHit)palmDirty=0;
                    return !palmHit;
                }
            }

            // Move flexion from the knuckle towards the pad. Try the mild
            // changes first, scaled by the difference from the middle DIP.
            static readonly (float mcp,float pip,float dip)[] IndexBends={
                (-.65f,0,1.4f),(-.6f,0,1.4f),(-.65f,-.2f,1.7f),
                (-.9f,-.2f,2f),(-1f,0,1f)
            };
            // Fine corrections in degrees. Partial alignment keeps the
            // thenar side open where full convergence crowds the pad.
            static readonly (float mcp,float pip,float dip,float alignment)[] PadBends={
                (-3,-2,10,.75f),(-2.5f,-1,7,.65f),(-3,0,6,.75f),(-3,0,8,.75f),
                (-7,-4,20,1),(-8,-6,18,1)
            };
            // Keep the original curl as the route coordinate. Replacing the
            // planning endpoint would also change the return path and its
            // duration for the other four fingers on a second interruption.
            FingerPose indexOffset;
            float tiltOffset, indexTiltSpan;
            internal void SeatIndex(ref FingerPose p,ref float tilt)
            {
                if(canonical!=null){canonical.SeatIndex(ref p,ref tilt);return;}
                if(indexTiltSpan==0)return;
                // Fist alone differs from the resting index tilt. Its linear
                // blend survives cuts, reversals and compound commands.
                float fraction=Mathf.Clamp01((tilt-Figure.FingerFlexTiltDeg[1])/indexTiltSpan);
                if(fraction==0)return;
                p.proximal+=indexOffset.proximal*fraction;
                p.intermediate+=indexOffset.intermediate*fraction;
                p.distal+=indexOffset.distal*fraction;
                tilt+=tiltOffset*fraction;
            }
            IEnumerable<string> FitIndexPad()
            {
                var dependency=new uint[vertices.Length];
                for(int i=0;i<dependency.Length;i++)dependency[i]=VertexDependencies(i);
                var sampler=new SurfaceSampler(this,dependency);
                var query=new RouteSurface(this,dependency);
                retargetSurface=query;retargetSampler=sampler;
                var fist=poses[(int)HandPosePreset.Fist];
                var point=poses[(int)HandPosePreset.Point];
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                int[] Patch(int finger,int neighbour=-1){
                    var result=new List<int>();
                    for(int i=0;i<triangles.Length;i++){
                        var t=triangles[i];
                        if(FingerOf(t)!=finger+1)continue;
                        var a=vertices[t.a];var b=vertices[t.b];var c=vertices[t.c];
                        float along=(a.along+b.along+c.along)/3;
                        if(neighbour<0){
                            if(along>.68f&&(a.dorsal+b.dorsal+c.dorsal)/3<-.05f)result.Add(i);
                        }else{
                            if(along<.37f||along>.95f)continue;
                            var centre=(a.point+b.point+c.point)/3;
                            int k=along<.70f?1:2;
                            var root=bind[finger,k];var tip=bind[finger,k+1];
                            var radial=centre-Vector3.LerpUnclamped(root,tip,SegmentParameter(centre,root,tip));
                            if(radial.z*(bind[neighbour,0].z-bind[finger,0].z)>0)result.Add(i);
                        }
                    }
                    return result.ToArray();
                }
                void Chain(Gesture pose){
                    for(int f=0;f<5;f++)FingerChain(pose,f,points,turns);
                }
                var pads=new int[5][];
                var tips=new int[5];
                var palmarRest=poses[(int)HandPosePreset.Relaxed];
                Chain(palmarRest);
                float winding=0;
                for(int i=0;i<triangles.Length;i++)
                    winding+=Vector3.Dot(restFaceNormals[i],vertices[triangles[i].a].point);
                winding=Mathf.Sign(winding);
                foreach(int f in new[]{1,4}){
                    int bone=firstBone+3*f+2;
                    var pad=new List<int>();
                    float padFarthest=-1;
                    for(int i=0;i<triangles.Length;i++){
                        var t=triangles[i];
                        if(vertices[t.a].weight.boneIndex0!=bone||FingerOf(t)!=f+1)continue;
                        pad.Add(i);
                        void Consider(int j){
                            if(vertices[j].finger!=f+1) return;
                            var v=Blend(vertices[j],CorrectedPoint(palmarRest,j),points,turns);
                            float dist=(v-points[f,2]).sqrMagnitude;
                            if(dist>padFarthest){padFarthest=dist;tips[f]=j;}
                        }
                        Consider(t.a);Consider(t.b);Consider(t.c);
                    }
                    pads[f]=pad.ToArray();
                }
                float Support(Gesture pose,int f,Vector3[] surface){
                    FingerChain(pose,f,points,turns);
                    var axis=(surface[tips[f]]-points[f,2]).normalized;
                    var palmar=Vector3.Cross(Vector3.Cross(points[f,2]-points[f,1],axis),axis).normalized;
                    return query.Support(pads[f],surface,palmar,winding);
                }
                uint foldDirty=uint.MaxValue;var faceBits=new uint[triangles.Length];
                for(int i=0;i<faceBits.Length;i++){var t=triangles[i];faceBits[i]=dependency[t.a]|dependency[t.b]|dependency[t.c];}
                uint Take(Gesture pose){uint c=sampler.Sample(pose);foldDirty|=c;return c;}
                uint pending=0;int reference=2;
                void Posed(Gesture pose){reference=pose==fist?0:pose==point?1:2;pending|=Take(pose);}
                bool Clean(){uint changed=pending;pending=0;return query.PoseSafe(sampler.Surface,changed,reference);}
                bool Surface(Gesture pose){
                    Posed(pose);return Clean();
                }
                var guardPose=new Gesture();
                // Sample the closed hand's physical release arc with the
                // four fingers held in the chosen pose. Keep every portion
                // of the pre-existing index/web clearance corridor.
                uint WebCorridor(Gesture pose,HandPosePreset preset,uint required=31,bool all=true){
                    guardPose.web=pose.web;
                    Array.Copy(pose.fingers,guardPose.fingers,5);Array.Copy(pose.tilt,guardPose.tilt,5);
                    uint safe=0;
                    for(int i=0;i<5;i++){
                        if((required&(1u<<i))==0)continue;
                        float r=i==0?0:i==1?.0625f:i==2?.125f:i==3?.25f:.5f;
                        for(int k=0;k<3;k++)guardPose.thumb[k]=RouteTurn(preset,k,r,fistRouteAxis,fistRouteDegrees);
                        uint changed=pending|Take(guardPose);
                        pending=0;
                        if(query.WebIndexSafe(sampler.Surface,changed))safe|=1u<<i;else if(!all)return safe;
                    }
                    return safe;
                }
                bool KeepsWebCorridor(Gesture pose,HandPosePreset preset,uint established)=>
                    established==0||WebCorridor(pose,preset,established,false)==established;

                var faceNormals=new Vector3[triangles.Length];
                var edgeGroups=new byte[faceEdges.Length];for(int i=0;i<edgeGroups.Length;i++)edgeGroups[i]=(byte)(1<<FingerOf(triangles[faceEdges[i].Item1])|1<<FingerOf(triangles[faceEdges[i].Item2]));
                int Folds(){
                    uint refresh=foldDirty;
                    foldDirty=0;
                    var surface=sampler.Surface;
                    for(int i=0;i<triangles.Length;i++){
                        if(refresh!=uint.MaxValue&&(faceBits[i]&refresh)==0)continue;
                        var t=triangles[i];
                        var n=Vector3.Cross(surface[t.b]-surface[t.a],surface[t.c]-surface[t.a]);
                        float length=n.magnitude;
                        faceNormals[i]=length>0?n/length:Vector3.zero;
                    }
                    int count=0;
                    foreach(var (a,b) in faceEdges)if(Vector3.Dot(faceNormals[a],faceNormals[b])<-.2f)count++;
                    return count;
                }
                float WorstFold(int group){
                    // Folds() was evaluated on the same surface immediately before.
                    float worst=1;for(int i=0;i<edgeGroups.Length;i++)if((edgeGroups[i]>>group&1)!=0){var (a,b)=faceEdges[i];worst=Mathf.Min(worst,Vector3.Dot(faceNormals[a],faceNormals[b]));}
                    return worst;
                }
                float Fan(Gesture pose,int f,int neighbour){
                    FingerChain(pose,f,points,turns);
                    FingerChain(pose,neighbour,points,turns);
                    var a=Vector3.ProjectOnPlane(points[f,2]-points[f,1],Vector3.right);
                    var b=Vector3.ProjectOnPlane(points[neighbour,2]-points[neighbour,1],Vector3.right);
                    return Vector3.SignedAngle(a,b,Vector3.right);
                }
                var between=new Gesture();
                void Mix(HandPosePreset from,Gesture b,float t){
                    var a=poses[(int)from];float u=Figure.Smooth(.26f,.74f,t);
                    for(int f=0;f<5;f++){between.fingers[f]=FingerPose.Lerp(a.fingers[f],b.fingers[f],u);between.tilt[f]=Mathf.Lerp(a.tilt[f],b.tilt[f],u);}
                    float w=u;if(from==HandPosePreset.Relaxed)w=Figure.Smooth(.18f,.90f,u);
                    between.web=Vector3.Lerp(a.web,b.web,w);
                    for(int k=0;k<3;k++)between.thumb[k]=from==HandPosePreset.Relaxed?Quaternion.Slerp(b.thumb[k],a.thumb[k],1-u):b.thumb[k];
                }
                // Fist and Point share a seated thumb: the moving index must clear it with the command's own margin.
                bool ClosedRoute(){
                    for(int n=1;n<16;n++){
                        Mix(HandPosePreset.Point,fist,n/16f);
                        uint changed=pending|Take(between);
                        pending=0;
                        if(!query.Safe(sampler.Surface,changed))return false;
                    }
                    return true;
                }
                bool IndexArrival(){
                    foreach(float t in new[]{.62f,.66f,.70f}){
                        Mix(HandPosePreset.Relaxed,fist,t);
                        Array.Copy(clear,between.thumb,3);
                        if(!Surface(between))return false;
                    }
                    return true;
                }

                var originalIndexPose=fist.fingers[1];
                float initialIndexTilt=fist.tilt[1];
                int indexTip=-1;float farthest=0;
                var relaxed=palmarRest;
                for(int i=0;i<vertices.Length;i++)if(vertices[i].weight.boneIndex0==firstBone+5){
                    float distance=(Blend(vertices[i],CorrectedPoint(relaxed,i),points,turns)-points[1,2]).sqrMagnitude;
                    if(distance>farthest){farthest=distance;indexTip=i;}
                }
                var travelPose=new Gesture();
                (float arc,float step) IndexTravel(FingerPose end,float endTilt){
                    if(indexTip<0)return (0,0);
                    float maxArc=0,maxStep=0;
                    foreach(var preset in new[]{HandPosePreset.Relaxed,HandPosePreset.Grip,HandPosePreset.Point}){
                        var from=poses[(int)preset];Vector3 previous=Vector3.zero;float arc=0;
                        for(int n=0;n<=16;n++){
                            float u=n/16f;travelPose.fingers[1]=FingerPose.Lerp(from.fingers[1],end,u);travelPose.tilt[1]=Mathf.Lerp(from.tilt[1],endTilt,u);
                            float aw=from.web.x+from.web.y+from.web.z,bw=fist.web.x+fist.web.y+fist.web.z;
                            float w=bw>aw?Figure.Smooth(.18f,.90f,u):bw<aw?1-Figure.Smooth(.18f,.90f,1-u):u;
                            travelPose.web=Vector3.Lerp(from.web,fist.web,w);FingerChain(travelPose,1,points,turns);
                            var p=Blend(vertices[indexTip],CorrectedPoint(travelPose,indexTip),points,turns);
                            if(n>0){float step=Vector3.Distance(p,previous);arc+=step;maxStep=Mathf.Max(maxStep,step);}previous=p;
                        }
                        maxArc=Mathf.Max(maxArc,arc);
                    }
                    return (maxArc,maxStep);
                }

                IEnumerable<string> ImproveIndex(){
                    var pad=Patch(1);var sidePatch=Patch(1,2);var thumbPad=Patch(0);
                    var original=originalIndexPose;float originalTilt=initialIndexTilt;
                    float radius=phalanges[1,2].radius,thumbRadius=phalanges[0,2].radius;
                    if(!Surface(fist))yield break;
                    int initialFolds=Folds();
                    float initialWorst=WorstFold(2),initialThumbWorst=WorstFold(1);
                    float originalSupport=Support(fist,1,sampler.Surface),littleSupport=Support(fist,4,sampler.Surface);
                    float startGap=query.PalmGap(pads[1],sampler.Surface,radius);
                    float initialPad=query.PatchGap(pad,sampler.Surface,0,0,radius);
                    float initialSide=query.PatchGap(sidePatch,sampler.Surface,3,3,phalanges[1,1].radius);
                    bool thumbAffected=query.PatchChanges(thumbPad,3,0x38u|1u<<16);
                    float initialThumb=thumbAffected?query.PatchGap(thumbPad,sampler.Surface,3,3,thumbRadius):0;
                    uint indexCorridor=WebCorridor(fist,HandPosePreset.Fist);
                    // Point is unchanged by the Fist-only index candidates.
                    // If it is already obstructed, none of these candidates
                    // can satisfy the original two-pose test.
                    if(!Surface(point))yield break;
                    var indexBudget=IndexTravel(originalIndexPose,initialIndexTilt);
                    float fan=Fan(fist,1,2);fist.tilt[1]=originalTilt+1;
                    float slope=Mathf.DeltaAngle(fan,Fan(fist,1,2));fist.tilt[1]=originalTilt;
                    float tilt=originalTilt+(Mathf.Abs(slope)>.1f?Mathf.Clamp(-fan/slope,-18,18):0);
                    float delta=Mathf.Max(4,(fist.fingers[2].distal-original.distal)*.45f);
                    FingerChain(fist,2,points,turns);
                    float middle=Vector3.Angle(bind[2,0],points[2,1]-points[2,0]);
                    float aligned=tilt;
                    int scaledCount=IndexBends.Length;
                    for(int i=0;i<scaledCount+PadBends.Length;i++){
                        yield return "Index pad";
                        float mcp,pip,dip;
                        if(i<scaledCount){
                            (mcp,pip,dip)=IndexBends[i];
                            mcp*=delta;pip*=delta;dip*=delta;
                        }else{
                            float alignment;
                            (mcp,pip,dip,alignment)=PadBends[i-scaledCount];
                            tilt=Mathf.Lerp(originalTilt,aligned,alignment);
                        }
                        var p=original;
                        p.proximal+=mcp;
                        p.intermediate=Mathf.Min(100,p.intermediate+pip);
                        p.distal+=dip;
                        fist.fingers[1]=p;fist.tilt[1]=tilt;
                        FingerChain(fist,1,points,turns);
                        if(middle-Vector3.Angle(bind[1,0],points[1,1]-points[1,0])>12.49f)continue;
                        // Prepare the surface once. Reject weak contact before
                        // the more expensive path, fold and collision tests.
                        Posed(fist);
                        query.Prepare(sampler.Surface,pending,true);
                        float held=Support(fist,1,sampler.Surface);
                        if(held<originalSupport+.015f)continue;
                        var travel=IndexTravel(p,tilt);
                        if(travel.arc>indexBudget.arc||travel.step>indexBudget.step)continue;
                        if(Folds()>initialFolds||WorstFold(2)<initialWorst||WorstFold(1)<initialThumbWorst)continue;
                        if(!Clean()||Support(fist,4,sampler.Surface)<littleSupport)continue;
                        if(query.PatchGap(pad,sampler.Surface,0,0,radius)>initialPad)continue;
                        if(query.PatchGap(sidePatch,sampler.Surface,3,3,phalanges[1,1].radius)>initialSide)continue;
                        if(thumbAffected&&query.PatchGap(thumbPad,sampler.Surface,3,3,thumbRadius)>initialThumb+.1f*thumbRadius)continue;
                        if(query.PalmGap(pads[1],sampler.Surface,radius)>=startGap-1e-6f)continue;
                        if(KeepsWebCorridor(fist,HandPosePreset.Fist,indexCorridor))yield break;
                    }
                    fist.fingers[1]=original;
                    fist.tilt[1]=originalTilt;
                }
                yield return "Index pad";
                foreach(var step in ImproveIndex())yield return step;
                yield return "Index pad";
                if(fist.tilt[1]!=initialIndexTilt&&ClosedRoute()&&IndexArrival()){
                    var p=fist.fingers[1];
                    indexOffset=new FingerPose(p.proximal-originalIndexPose.proximal,p.intermediate-originalIndexPose.intermediate,p.distal-originalIndexPose.distal);
                    indexTiltSpan=initialIndexTilt-Figure.FingerFlexTiltDeg[1];
                    tiltOffset=fist.tilt[1]-initialIndexTilt;
                }
                fist.fingers[1]=originalIndexPose;
                fist.tilt[1]=initialIndexTilt;
                query.EndPoseChecks();
            }

            IEnumerable<string> PlanMovingRoutes()
            {
                var collision=retargetSurface;
                var sample=new Gesture();
                retargetPose=sample;
                approaches=new ApproachCache();
                previousRetargetFingers=new FingerPose[5];
                previousRetargetTilts=new float[5];
                var wide=(Quaternion[])clear.Clone();
                var rest=poses[(int)HandPosePreset.Relaxed].thumb;
                bool Safe(HandPosePreset from,HandPosePreset to,float peak,int steps,bool seated=false)
                {
                    var a=poses[(int)from];var b=poses[(int)to];
                    for(int n=1;n<steps;n++){
                        float t=n/(float)steps;
                        float u=Figure.Smooth(.26f,.74f,t);
                        for(int f=0;f<5;f++){
                            sample.fingers[f]=FingerPose.Lerp(a.fingers[f],b.fingers[f],u);
                            sample.tilt[f]=Mathf.Lerp(a.tilt[f],b.tilt[f],u);
                        }
                        var little=sample.fingers[4];
                        little.spread-=littleSeparation*Figure.Smooth(0,.02f,t)*Figure.Smooth(1,.98f,t)*
                            (1-Figure.Smooth(28,65,little.proximal));
                        sample.fingers[4]=little;
                        float weight=u;
                        float aw=a.web.x+a.web.y+a.web.z,bw=b.web.x+b.web.y+b.web.z;
                        if(bw>aw)weight=Figure.Smooth(.18f,.90f,u);
                        else if(bw<aw)weight=1-Figure.Smooth(.18f,.90f,1-u);
                        sample.web=Vector3.Lerp(a.web,b.web,weight);
                        bool first=t<=.5f;
                        float release=peak*(first?Figure.Smooth(0,.5f,t):Figure.Smooth(1,.5f,t));
                        for(int k=0;k<3;k++)sample.thumb[k]=RouteTurn(first?from:to,k,release,fistRouteAxis,fistRouteDegrees);
                        if(seated)SeatIndex(ref sample.fingers[1],ref sample.tilt[1]);
                        uint changed=retargetSampler.Sample(sample);
                        if(!collision.Safe(retargetSampler.Surface,changed))return false;
                    }
                    return true;
                }
                bool safe=false;
                IEnumerable<string> AllDifferent(int steps)
                {
                    safe=false;
                    for(int a=0;a<4;a++)for(int b=a+1;b<4;b++){
                        if(Closed((HandPosePreset)a)&&Closed((HandPosePreset)b))continue;
                        yield return "Hand routes";
                        if(!Safe((HandPosePreset)a,(HandPosePreset)b,1,steps))yield break;
                    }
                    safe=true;
                }
                // Choose the smallest common release that admits movement
                // of all four fingers. The wide path remains the fallback
                // when a narrower physical route cannot be established.
                float chosen=1;
                bool found=false;
                for(int pass=0;pass<2&&!found;pass++){
                    foreach(float fraction in new[]{.25f,.5f,.75f,1f}){
                        for(int k=0;k<3;k++)clear[k]=Quaternion.Slerp(rest[k],wide[k],fraction);
                        // A hand requiring a thenar detour has a narrower corridor.
                        // Refine its moving-surface check before accepting clearance.
                        foreach(var step in AllDifferent(fistRouteDegrees==0?5:16))yield return step;
                        if(safe&&fistRouteDegrees!=0)
                            foreach(var step in AllDifferent(32))yield return step;
                        if(safe){chosen=fraction;found=true;break;}
                    }
                    if(!found&&pass==0)
                        foreach(var step in ResolveThumbRoute())yield return step;
                }
                for(int k=0;k<3;k++)clear[k]=Quaternion.Slerp(rest[k],wide[k],chosen);
                closedRelease=1;
                foreach(float peak in new[]{0f,.125f,.25f,.375f,.5f,.75f,1f}){
                    yield return "Hand routes";
                    if(Safe(HandPosePreset.Fist,HandPosePreset.Point,peak,8)){
                        closedRelease=peak;break;
                    }
                }
                // The finger fit is optional. Keep the planned thumb path
                // only with a fit that also clears its physical samples.
                if(indexTiltSpan!=0){
                    IEnumerable<string> Clear(int steps){
                        yield return "Hand routes";
                        safe=Safe(HandPosePreset.Relaxed,HandPosePreset.Fist,1,steps,true);
                        if(!safe)yield break;
                        yield return "Hand routes";
                        safe=Safe(HandPosePreset.Fist,HandPosePreset.Grip,1,steps,true);
                    }
                    foreach(var step in Clear(fistRouteDegrees==0?5:16))yield return step;
                    if(safe&&fistRouteDegrees!=0)
                        foreach(var step in Clear(32))yield return step;
                    yield return "Hand routes";
                    if(!safe||!Safe(HandPosePreset.Fist,HandPosePreset.Point,closedRelease,8,true))
                        indexTiltSpan=0;
                }

            }

            // Group the vertices by their skin influences and PIP correction.
            // During the release and seating portions of a route, most of
            // these groups have exactly the same input as the preceding sample.
            sealed class SurfaceSampler
            {
                struct Batch
                {
                    internal int first,second,finger;
                    internal bool web;
                    internal uint dependencies;
                    internal int[] indices;
                }

                readonly Side side;
                readonly Batch[] batches;
                readonly Matrix4x4[] matrices=new Matrix4x4[16];
                readonly Vector3[,] points=new Vector3[5,4];
                readonly Quaternion[,] turns=new Quaternion[5,3];
                readonly FingerPose[] previousFingers=new FingerPose[5];
                readonly float[] previousTilts=new float[5];
                readonly Quaternion[] previousThumb=new Quaternion[3];
                readonly float[] previousAngles=new float[5],blend=new float[5];
                readonly int[] frame=new int[5];
                readonly float[] neutral=new float[5];
                readonly Vector3[] corrected;
                internal readonly Vector3[] Surface;
                Vector3 previousWeb;
                bool valid;

                internal SurfaceSampler(Side side,uint[] dependencies)
                {
                    this.side=side;
                    corrected=new Vector3[side.vertices.Length];
                    Surface=new Vector3[side.vertices.Length];
                    var byInfluence=new Dictionary<(int,int,int,bool),List<int>>();
                    for(int i=0;i<side.vertices.Length;i++){
                        var v=side.vertices[i];
                        int f=Mathf.Max(0,v.finger-1);
                        if(f!=0&&(dependencies[i]&(1u<<(15+f)))==0)f=0;
                        var key=(RelativeBone(v.weight.boneIndex0,side.firstBone),RelativeBone(v.weight.boneIndex1,side.firstBone),f,(dependencies[i]&WebDependency)!=0);
                        if(!byInfluence.TryGetValue(key,out var list)){
                            list=new List<int>();byInfluence.Add(key,list);
                        }
                        list.Add(i);
                    }
                    batches=new Batch[byInfluence.Count];int index=0;
                    foreach(var entry in byInfluence){
                        var (a,b,f,web)=entry.Key;
                        batches[index++]=new Batch{first=a,second=b,finger=f,web=web,
                            dependencies=dependencies[entry.Value[0]],indices=entry.Value.ToArray()};
                    }
                    for(int f=1;f<5;f++)neutral[f]=Figure.PresetPose(HandPosePreset.Relaxed,f).intermediate;
                }

                internal uint Sample(Gesture pose)
                {
                    // The first sample initializes every leaf, including
                    // wrist-only vertices whose transform never changes.
                    uint changed=valid?0:uint.MaxValue;
                    for(int f=0;f<5;f++){
                        bool same=valid;
                        if(f==0){
                            for(int k=0;k<3;k++){
                                same&=previousThumb[k].Equals(pose.thumb[k]);
                                previousThumb[k]=pose.thumb[k];
                            }
                        }else{
                            var a=previousFingers[f];var b=pose.fingers[f];
                            same&=a.proximal==b.proximal&&a.intermediate==b.intermediate&&
                                a.distal==b.distal&&a.spread==b.spread&&a.twist==b.twist&&previousTilts[f]==pose.tilt[f];
                            previousFingers[f]=b;previousTilts[f]=pose.tilt[f];
                        }
                        if(same)continue;
                        side.FingerChain(pose,f,points,turns);
                        for(int k=0;k<3;k++){
                            Quaternion rotation=turns[f,k];
                            int i=3*f+k;
                            Matrix4x4 matrix=Matrix4x4.TRS(points[f,k]-rotation*side.bind[f,k],rotation,Vector3.one);
                            if(!valid||!matrix.Equals(matrices[i]))changed|=1u<<i;
                            matrices[i]=matrix;
                        }
                    }
                    bool webChanged=!valid||!previousWeb.Equals(pose.web);
                    previousWeb=pose.web;
                    if(webChanged)changed|=WebDependency;
                    for(int f=1;f<5;f++){
                        float angle=Mathf.Clamp(pose.fingers[f].intermediate,neutral[f],f==2||f==3?100:90);
                        if(!valid||angle!=previousAngles[f])changed|=1u<<(15+f);
                        previousAngles[f]=angle;
                        frame[f]=angle>90?2:angle<45?0:1;
                        blend[f]=angle>90?(angle-90)/10:angle<45?(angle-neutral[f])/(45-neutral[f]):(angle-45)/45;
                    }
                    Vector3 web=pose.web;
                    foreach(var batch in batches){
                        int f=batch.finger;
                        if(valid&&(batch.dependencies&changed)==0)continue;
                        bool correct=!valid||batch.web&&webChanged||f!=0&&(changed&(1u<<(15+f)))!=0;
                        var a=matrices[batch.first];var b=matrices[batch.second];
                        Vector3[] d0=f==0?null:side.bendDelta[f-1,frame[f]==2?1:0];
                        Vector3[] d1=f==0||frame[f]==0?null:side.bendDelta[f-1,frame[f]];
                        float w=blend[f];
                        foreach(int i in batch.indices){
                            ref var v=ref side.vertices[i];
                            Vector3 value=corrected[i];
                            if(correct){
                                value=v.point;
                                if(batch.web){
                                    if(web.x>0)value+=web.x*side.webDelta[0][i];
                                    if(web.y>0)value+=web.y*side.webDelta[1][i];
                                    if(web.z>0)value+=web.z*side.webDelta[2][i];
                                }
                                if(f!=0)value+=d1==null?w*d0[i]:Vector3.Lerp(d0[i],d1[i],w);
                                corrected[i]=value;
                            }
                            var weights=v.weight;
                            // Preserve the original Unity skinning operations
                            // and their floating-point evaluation order.
                            Surface[i]=weights.weight0*(batch.first==15?value:a.MultiplyPoint3x4(value))+
                                weights.weight1*(batch.second==15?value:b.MultiplyPoint3x4(value));
                        }
                    }
                    valid=true;
                    return changed;
                }
            }

            // Once the thumb is returning, different commands can share
            // part of the same approach. Keep one cleared sample per target
            // and phase. The slot is just a lookup hint. Reuse requires an
            // exact match of all inputs to the skinning and contact query.
            // The hand geometry and the retarget margin are fixed here.
            sealed class ApproachCache
            {
                const int Width=45;
                readonly float[] samples=new float[4*12*Width];
                readonly bool[] cleared=new bool[4*12];

                internal void Clear()=>Array.Clear(cleared,0,cleared.Length);

                internal bool Matches(int slot,Gesture pose)
                {
                    if(!cleared[slot])return false;
                    int n=slot*Width;
                    for(int k=0;k<3;k++){
                        var q=pose.thumb[k];
                        if(samples[n++]!=q.x||samples[n++]!=q.y||samples[n++]!=q.z||samples[n++]!=q.w)return false;
                    }
                    for(int f=0;f<5;f++){
                        var p=pose.fingers[f];
                        if(samples[n++]!=p.proximal||samples[n++]!=p.intermediate||samples[n++]!=p.distal||
                           samples[n++]!=p.spread||samples[n++]!=p.twist||samples[n++]!=pose.tilt[f])return false;
                    }
                    return samples[n++]==pose.web.x&&samples[n++]==pose.web.y&&samples[n]==pose.web.z;
                }

                internal void Save(int slot,Gesture pose)
                {
                    int n=slot*Width;
                    for(int k=0;k<3;k++){
                        var q=pose.thumb[k];
                        samples[n++]=q.x;samples[n++]=q.y;samples[n++]=q.z;samples[n++]=q.w;
                    }
                    for(int f=0;f<5;f++){
                        var p=pose.fingers[f];
                        samples[n++]=p.proximal;samples[n++]=p.intermediate;samples[n++]=p.distal;
                        samples[n++]=p.spread;samples[n++]=p.twist;samples[n++]=pose.tilt[f];
                    }
                    samples[n++]=pose.web.x;samples[n++]=pose.web.y;samples[n]=pose.web.z;
                    cleared[slot]=true;
                }
            }

            // Validate an arbitrary retarget on its current geometry before
            // accepting the shorter mixed route. Buffers and topology were
            // prepared with the hand, so a command does not allocate.
            internal bool CanRetarget(object owner,FingerPose[,] start,float[,] tilt,int side,Vector3 web,float separation,
                HandPosePreset from,float release,HandPosePreset target)
            {
                if(canonical!=null)return canonical.CanRetarget(owner,start,tilt,side,web,separation,from,release,target);
                // A contact model may be shared by multiple figures. Reuse
                // approaches only within one instance's command stream.
                if(!ReferenceEquals(commandOwner,owner)){
                    commandOwner=owner;
                    approaches.Clear();
                    previousRetargetValid=false;
                }
                // Mirror-paired commands often have identical canonical
                // poses. Reuse only an exact geometry/state match.
                bool same=previousRetargetValid&&previousRetargetWeb.Equals(web)&&
                    previousRetargetSeparation==separation&&previousRetargetRelease==release&&
                    previousRetargetFrom==from&&previousRetargetTarget==target;
                for(int f=0;f<5&&same;f++){
                    var a=start[side,f];var previous=previousRetargetFingers[f];
                    same=a.proximal==previous.proximal&&a.intermediate==previous.intermediate&&a.distal==previous.distal&&
                        a.spread==previous.spread&&a.twist==previous.twist&&tilt[side,f]==previousRetargetTilts[f];
                }
                if(same)return previousRetargetSafe;
                previousRetargetValid=true;
                previousRetargetWeb=web;previousRetargetSeparation=separation;previousRetargetRelease=release;
                previousRetargetFrom=from;previousRetargetTarget=target;
                for(int f=0;f<5;f++){
                    previousRetargetFingers[f]=start[side,f];
                    previousRetargetTilts[f]=tilt[side,f];
                }
                int index=(int)target;
                var b=poses[index>=0&&index<poses.Length?index:0];
                float peak=ReleasePeak(from,target);
                if(peak<1){
                    for(int f=2;f<5;f++){
                        var a=start[side,f];var z=b.fingers[f];
                        if(Mathf.Abs(a.proximal-z.proximal)>.01f||Mathf.Abs(a.intermediate-z.intermediate)>.01f||
                            Mathf.Abs(a.distal-z.distal)>.01f){peak=1;break;}
                    }
                }
                peak=Mathf.Max(peak,release);
                var sample=retargetPose;
                for(int i=0;i<23;i++){
                    int n=i<4?(i==0?1:i==1?17:i==2?22:23):i-2+(i>=19?1:0);
                    float t=n/24f,u=Figure.Smooth(.26f,.74f,t);
                    for(int f=0;f<5;f++){
                        var a=start[side,f];
                        if(f==4)a.spread+=separation;
                        sample.fingers[f]=FingerPose.Lerp(a,b.fingers[f],u);
                        sample.tilt[f]=Mathf.Lerp(tilt[side,f],b.tilt[f],u);
                    }
                    var little=sample.fingers[4];
                    float clearance=littleSeparation*Figure.Smooth(0,.02f,t)*Figure.Smooth(1,.98f,t)*
                        (1-Figure.Smooth(28,65,little.proximal));
                    little.spread-=Mathf.Max((1-u)*separation,clearance);
                    sample.fingers[4]=little;
                    float aw=web.x+web.y+web.z,bw=b.web.x+b.web.y+b.web.z,w=u;
                    if(bw>aw)w=Figure.Smooth(.18f,.90f,u);
                    else if(bw<aw)w=1-Figure.Smooth(.18f,.90f,1-u);
                    sample.web=Vector3.Lerp(web,b.web,w);
                    bool first=t<=.5f;
                    float r=first?Mathf.Lerp(release,peak,Figure.Smooth(0,.5f,t)):peak*Figure.Smooth(1,.5f,t);
                    for(int k=0;k<3;k++)sample.thumb[k]=RouteTurn(first?from:target,k,r,fistRouteAxis,fistRouteDegrees);
                    int slot=n>=12&&index>=0&&index<4?index*12+n-12:-1;
                    if(slot>=0&&approaches.Matches(slot,sample))continue;
                    uint changed=retargetSampler.Sample(sample);
                    if(!retargetSurface.Safe(retargetSampler.Surface,changed,2.25f)){previousRetargetSafe=false;return false;}
                    // Keep the established clearance envelope and prove
                    // the seated surface with exactly the same release.
                    if(indexTiltSpan!=0&&sample.tilt[1]!=Figure.FingerFlexTiltDeg[1]){
                        var indexPose=sample.fingers[1];
                        float indexTilt=sample.tilt[1];
                        SeatIndex(ref sample.fingers[1],ref sample.tilt[1]);
                        changed=retargetSampler.Sample(sample);
                        if(!retargetSurface.Safe(retargetSampler.Surface,changed,2.25f)){previousRetargetSafe=false;return false;}
                        sample.fingers[1]=indexPose;
                        sample.tilt[1]=indexTilt;
                    }
                    if(slot>=0)approaches.Save(slot,sample);
                }
                previousRetargetSafe=true;
                return true;
            }

            Quaternion ThumbFrame(int k,Vector3 direction,Vector3 dorsal)
            {
                Vector3 initial=bind[0,k+1]-bind[0,k];
                return Quaternion.LookRotation(direction,Vector3.ProjectOnPlane(dorsal,direction))
                    *Quaternion.Inverse(Quaternion.LookRotation(initial,Vector3.ProjectOnPlane(new Vector3(1,0,2),initial)));
            }

            Vector3 Transform(int bone,Vector3 v,Vector3[,] points,Quaternion[,] turns,bool vector=false)
            {
                int relative=bone-firstBone;
                if(relative<0||relative>=15)return v;
                int f=relative/3,k=relative%3;
                return vector?turns[f,k]*v:points[f,k]+turns[f,k]*(v-bind[f,k]);
            }
            Vector3 Blend(Vertex v,Vector3 p,Vector3[,] points,Quaternion[,] turns,bool vector=false)
            {
                var w=v.weight;
                return w.weight0*Transform(w.boneIndex0,p,points,turns,vector)+w.weight1*Transform(w.boneIndex1,p,points,turns,vector);
            }
            Vector3[] Skin(Vector3[,] points,Quaternion[,] turns)
            {
                var result=new Vector3[vertices.Length];
                for(int i=0;i<result.Length;i++)result[i]=Blend(vertices[i],vertices[i].point,points,turns);
                return result;
            }

            sealed class PalmPadQuery
            {
                readonly Side side;
                readonly int finger;
                readonly Vector3[,] points;
                readonly Quaternion[,] turns;
                readonly Vector3[] surface;
                readonly int[] fixedVertices,movingVertices,pad;
                readonly Triangle[] fixedTriangles,movingTriangles;
                readonly ProjectionIndex fixedIndex,movingIndex;
                bool initialized;

                internal PalmPadQuery(Side side,int finger,Vector3[,] points,Quaternion[,] turns)
                {
                    this.side=side;this.finger=finger;this.points=points;this.turns=turns;
                    surface=new Vector3[side.vertices.Length];
                    int first=side.firstBone+3*finger;
                    bool Moving(int i){
                        var w=side.vertices[i].weight;
                        return w.boneIndex0>=first&&w.boneIndex0<first+3||w.boneIndex1>=first&&w.boneIndex1<first+3;
                    }
                    var fixedV=new List<int>();var movingV=new List<int>();var pads=new List<int>();
                    foreach(int i in side.palmVertices)(Moving(i)?movingV:fixedV).Add(i);
                    for(int i=0;i<side.vertices.Length;i++)
                        if(side.vertices[i].finger==finger+1&&side.vertices[i].along>.55f)pads.Add(i);
                    fixedVertices=fixedV.ToArray();movingVertices=movingV.ToArray();pad=pads.ToArray();
                    var fixedT=new List<Triangle>();var movingT=new List<Triangle>();
                    foreach(var t in side.palmTriangles)
                        (Moving(t.a)||Moving(t.b)||Moving(t.c)?movingT:fixedT).Add(t);
                    fixedTriangles=fixedT.ToArray();movingTriangles=movingT.ToArray();
                    fixedIndex=new ProjectionIndex(fixedTriangles.Length);
                    movingIndex=new ProjectionIndex(movingTriangles.Length);
                }

                internal bool Below(Gesture pose,float clearance,bool includeEqual=false)
                {
                    if(!initialized)
                        for(int f=1;f<5;f++)if(f!=finger)side.FingerChain(pose,f,points,turns);
                    side.FingerChain(pose,finger,points,turns);
                    // The original capsule broad phase is unchanged.
                    bool near=false;
                    float span=(points[finger,3]-points[finger,2]).magnitude;
                    foreach(var p in side.palm){
                        float distance=SegmentDistance((points[finger,2]+points[finger,3])*.5f,p.a,p.b);
                        if(distance<=p.radius+side.phalanges[finger,2].radius+.5f*span){near=true;break;}
                    }
                    if(!near)return false;
                    if(!initialized){
                        foreach(int i in fixedVertices)
                            surface[i]=side.Blend(side.vertices[i],side.vertices[i].point,points,turns);
                        fixedIndex.Build(fixedTriangles,surface);
                        initialized=true;
                    }
                    foreach(int i in movingVertices)
                        surface[i]=side.Blend(side.vertices[i],side.vertices[i].point,points,turns);
                    movingIndex.Build(movingTriangles,surface);
                    // Subtracting the same pad coordinate is monotone:
                    // one projected surface witness below the threshold
                    // determines the comparison of the global minimum.
                    foreach(int i in pad){
                        Vector3 q=side.Blend(side.vertices[i],side.vertices[i].point,points,turns);
                        if(fixedIndex.Below(q,clearance,includeEqual)||movingIndex.Below(q,clearance,includeEqual))
                            return true;
                    }
                    return false;
                }

                sealed class ProjectionIndex
                {
                    static readonly IComparer<PalmProjection> ByHeight=
                        Comparer<PalmProjection>.Create((a,b)=>(a.a.y+a.minY).CompareTo(b.a.y+b.minY));
                    readonly PalmProjection[] projected;
                    int count;
                    float span;

                    internal ProjectionIndex(int length){projected=new PalmProjection[length];}

                    internal void Build(Triangle[] triangles,Vector3[] surface)
                    {
                        count=0;span=0;
                        foreach(var t in triangles){
                            Vector3 a=surface[t.a],b=surface[t.b]-a,c=surface[t.c]-a;
                            float det=b.y*c.z-b.z*c.y;
                            if(Mathf.Abs(det)<1e-12f)continue;
                            var projection=new PalmProjection(a,b,c,det);
                            projected[count++]=projection;
                            span=Mathf.Max(span,projection.maxY-projection.minY);
                        }
                        Array.Sort(projected,0,count,ByHeight);
                    }

                    internal bool Below(Vector3 q,float clearance,bool includeEqual)
                    {
                        float front=float.MaxValue;
                        int lo=0,hi=count;float lower=q.y-span-1e-6f;
                        while(lo<hi){int mid=(lo+hi)/2;var t=projected[mid];if(t.a.y+t.minY<lower)lo=mid+1;else hi=mid;}
                        for(int j=lo;j<count;j++){
                            var t=projected[j];
                            if(t.a.y+t.minY>q.y)break;
                            float y=q.y-t.a.y,z=q.z-t.a.z;
                            if(y<t.minY||y>t.maxY||z<t.minZ||z>t.maxZ)continue;
                            float u=(y*t.c.z-z*t.c.y)/t.det,v=(t.b.y*z-t.b.z*y)/t.det;
                            if(u>=0&&v>=0&&u+v<=1){
                                front=Mathf.Min(front,t.a.x+u*t.b.x+v*t.c.x);
                                float gap=front-q.x;
                                if(gap<clearance||includeEqual&&gap==clearance)return true;
                            }
                        }
                        return false;
                    }
                }
            }

            readonly struct PalmProjection
            {
                internal readonly Vector3 a,b,c;
                internal readonly float det,minY,maxY,minZ,maxZ;
                internal PalmProjection(Vector3 a,Vector3 b,Vector3 c,float det)
                {
                    this.a=a;this.b=b;this.c=c;this.det=det;
                    // Conservative broad phase includes floating-point
                    // round-off at projected triangle edges.
                    const float margin=1e-6f;
                    minY=Mathf.Min(0,Mathf.Min(b.y,c.y))-margin;
                    maxY=Mathf.Max(0,Mathf.Max(b.y,c.y))+margin;
                    minZ=Mathf.Min(0,Mathf.Min(b.z,c.z))-margin;
                    maxZ=Mathf.Max(0,Mathf.Max(b.z,c.z))+margin;
                }
            }

            void CloseFinger(Gesture pose,int finger)
            {
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                for(int k=0;k<3;k++)turns[0,k]=Quaternion.identity;
                for(int k=0;k<4;k++)points[0,k]=bind[0,k];
                var query=new PalmPadQuery(this,finger,points,turns);
                var initial=pose.fingers[finger];
                float clearance=.08f*Distance(finger,2);
                void Set(float fraction){
                    var p=initial;p.proximal+=12*fraction;p.intermediate+=12*fraction;p.distal+=14*fraction;
                    pose.fingers[finger]=p;
                }
                if(query.Below(pose,clearance,true))return;
                float lo=0,hi=1;Set(hi);
                if(!query.Below(pose,clearance))return;
                for(int i=0;i<9;i++){
                    float mid=(lo+hi)*.5f;Set(mid);
                    if(!query.Below(pose,clearance))lo=mid;else hi=mid;
                }
                Set(lo);
            }

            void SeatThumb(Gesture pose,bool onlySeparate=false)
            {
                var thumb=new List<Triangle>();var middle=new List<Triangle>();
                var used=new bool[vertices.Length];var tracked=new List<int>();
                foreach(var t in triangles){
                    int f=FingerOf(t);
                    if(f==1)thumb.Add(t);else if(f==3)middle.Add(t);else continue;
                    void Track(int i){if(!used[i]){used[i]=true;tracked.Add(i);}}
                    Track(t.a);Track(t.b);Track(t.c);
                }
                var outer=new ProjectedFace[thumb.Count];var inner=new ProjectedFace[middle.Count];
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                var samples=new Vector3[vertices.Length];var surface=new Vector3[vertices.Length];
                for(int f=0;f<5;f++)FingerChain(pose,f,points,turns);
                foreach(int i in tracked){samples[i]=CorrectedPoint(pose,i);surface[i]=Blend(vertices[i],samples[i],points,turns);}
                var moving=new List<int>();
                foreach(int i in tracked)if(ThumbWeight(i))moving.Add(i);
                bool movingMiddle=false;
                foreach(var t in middle)if(ThumbWeight(t.a)||ThumbWeight(t.b)||ThumbWeight(t.c)){movingMiddle=true;break;}
                var prefixHi=new float[inner.Length];
                void UpdateMiddle(){
                    for(int i=0;i<inner.Length;i++)inner[i]=new ProjectedFace(middle[i],surface);
                    PrepareProjection(inner,prefixHi);
                }
                if(!movingMiddle)UpdateMiddle();
                var original=(Quaternion[])pose.thumb.Clone();
                var axis=Vector3.Cross(points[0,3]-points[0,0],Vector3.right).normalized;
                void Set(float degrees){
                    var swing=Quaternion.AngleAxis(degrees,axis);
                    for(int k=0;k<3;k++)pose.thumb[k]=swing*original[k];
                }
                float Gap(float degrees,float stopBelow=float.NegativeInfinity)
                {
                    Set(degrees);
                    FingerChain(pose,0,points,turns);
                    foreach(int i in moving)surface[i]=Blend(vertices[i],samples[i],points,turns);
                    for(int i=0;i<outer.Length;i++)outer[i]=new ProjectedFace(thumb[i],surface);
                    if(movingMiddle)UpdateMiddle();
                    return ProjectedGap(outer,inner,prefixHi,stopBelow);
                }
                float clearance=.035f*phalanges[0,2].radius;
                float g=Gap(0),best=0;
                if(onlySeparate&&g>=clearance)return;
                if(g>=clearance){
                    float last=0;
                    foreach(float k in new[]{1f,2f,4f,8f,12f,16f,20f}){
                        float next=Gap(k,clearance);
                        if(next<clearance){
                            float lo=last,hi=k;
                            for(int j=0;j<6;j++){float mid=(lo+hi)*.5f;if(Gap(mid,clearance)>=clearance)lo=mid;else hi=mid;}
                            best=lo;break;
                        }
                        if(next<g){g=next;best=k;}
                        last=k;
                    }
                }else{
                    float last=0;
                    foreach(float k in new[]{1f,2f,4f,8f,12f,16f,20f}){
                        float next=Gap(-k);
                        if(next>g){g=next;best=-k;}
                        if(next>=clearance){
                            float lo=-k,hi=last;
                            for(int j=0;j<6;j++){
                                float mid=(lo+hi)*.5f;
                                if(Gap(mid,clearance)>=clearance)lo=mid;else hi=mid;
                            }
                            best=lo;
                            break;
                        }
                        last=-k;
                    }
                }
                Set(best);
            }

            void SolveLittleContact(Gesture pose)
            {
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                // The thumb has no bearing on the hypothenar pad. Its
                // orientation is irrelevant to the non-thumb contact search.
                for(int k=0;k<3;k++)turns[0,k]=Quaternion.identity;
                for(int k=0;k<4;k++)points[0,k]=bind[0,k];
                var query=new PalmPadQuery(this,4,points,turns);
                float clearance=.08f*Distance(4,2);
                float initial=pose.tilt[4];
                if(!query.Below(pose,clearance))return;
                float lo=0,hi=10;
                for(int i=0;i<10;i++){
                    float mid=(lo+hi)*.5f;pose.tilt[4]=initial+mid;
                    if(query.Below(pose,clearance))lo=mid;else hi=mid;
                }
                pose.tilt[4]=initial+hi;
            }

            // Blend the skin through a finite rotation band rather than
            // collapsing it into the narrow linear-weight crease. The
            // palmar radius bounds the rotation gradient; otherwise the
            // compressed longitudinal rows reverse order at high flexion.
            void FairIndexHinge(int link, Quaternion rotation,Vector3[] corrected)
            {
                int child=firstBone+3+link;
                int parent=link==0?(sign>0?10:7):child-1;
                Vector3 pivot=bind[1,link];
                rotation.ToAngleAxis(out float degrees,out Vector3 axis);
                if(degrees>180){degrees=360-degrees;axis=-axis;}
                if(degrees<.01f)return;
                var length=Distance(1,link);
                Vector3 along=Vector3.ProjectOnPlane(bind[1,link+1]-pivot,axis).normalized;
                Vector3 inward=Vector3.Cross(axis,along);
                float radius=0;
                bool PairOnly(Vertex v)
                {
                    var w=v.weight;
                    return (w.boneIndex0==parent || w.boneIndex0==child)
                        && (w.weight1==0 || w.boneIndex1==parent || w.boneIndex1==child);
                }
                foreach(var v in vertices)
                {
                    if(v.finger!=2 || !PairOnly(v))continue;
                    var d=v.point-pivot;
                    if(Mathf.Abs(Vector3.Dot(d,along))>length*.65f)continue;
                    radius=Mathf.Max(radius,Vector3.Dot(d,inward));
                }
                float width=Mathf.Max(length*.30f,radius*degrees*Mathf.Deg2Rad*1.7f);
                for(int i=0;i<vertices.Length;i++)
                {
                    var v=vertices[i];
                    if(v.finger!=2 || !PairOnly(v))continue;
                    Vector3 d=v.point-pivot;
                    float t=Vector3.Dot(d,along)/width+.5f;
                    if(t<=0||t>=1)continue;
                    // A finite bend band distributes rotation continuously;
                    // the original point retains its distance from the hinge.
                    float weight=Figure.Smooth(0,1,t);
                    float mask=Figure.Smooth(0,.12f,t)*Figure.Smooth(1,.88f,t);
                    Vector3 target=pivot+Quaternion.Slerp(Quaternion.identity,rotation,weight)*d;
                    corrected[i]=Vector3.Lerp(corrected[i],target,mask);
                }
            }

            // Extend the finite rotation band to the three joints of a
            // closed finger, expressed in the actual parent frame.
            void FairClosedHinge(int finger,int link,Vector3[,] points,Quaternion[,] turns,Vector3[] current)
            {
                int child=firstBone+3*finger+link;
                int parent=link==0?(sign>0?10:7):child-1;
                Quaternion parentTurn=link==0?Quaternion.identity:turns[finger,link-1];
                Quaternion turn=Quaternion.Inverse(parentTurn)*turns[finger,link];
                turn.ToAngleAxis(out float degrees,out Vector3 axis);
                if(degrees>180){degrees=360-degrees;axis=-axis;}
                if(degrees<.01f)return;
                var pivot=bind[finger,link];
                float length=Distance(finger,link);
                Vector3 along=Vector3.ProjectOnPlane(bind[finger,link+1]-pivot,axis).normalized;
                Vector3 inward=Vector3.Cross(axis,along);
                bool PairOnly(Vertex v)
                {
                    var w=v.weight;
                    return v.finger==finger+1&&(w.boneIndex0==parent||w.boneIndex0==child)
                        &&(w.weight1==0||w.boneIndex1==parent||w.boneIndex1==child);
                }
                float radius=0;
                foreach(var v in vertices){
                    if(!PairOnly(v))continue;
                    var d=v.point-pivot;
                    if(Mathf.Abs(Vector3.Dot(d,along))>length*.65f)continue;
                    radius=Mathf.Max(radius,Vector3.Dot(d,inward));
                }
                float width=Mathf.Max(length*.30f,radius*degrees*Mathf.Deg2Rad*1.7f);
                var displacement=new Vector3[current.Length];
                for(int i=0;i<vertices.Length;i++){
                    if(!PairOnly(vertices[i]))continue;
                    Vector3 d=vertices[i].point-pivot;
                    float t=Vector3.Dot(d,along)/width+.5f;
                    if(t<=0||t>=1)continue;
                    float weight=Figure.Smooth(0,1,t);
                    float mask=Figure.Smooth(0,.12f,t)*Figure.Smooth(1,.88f,t);
                    Vector3 target=points[finger,link]+parentTurn*(Quaternion.Slerp(Quaternion.identity,turn,weight)*d);
                    displacement[i]=mask*(target-current[i]);
                }
                if(link==0)ChooseFairStep(current,displacement,.35f);
                else for(int i=0;i<current.Length;i++)current[i]+=displacement[i];
            }

            void ChooseFairStep(Vector3[] current,Vector3[] displacement,float maximum)
            {
                var affected=new List<int>();var marked=new bool[current.Length];
                for(int i=0;i<current.Length;i++)if(displacement[i].sqrMagnitude>1e-14f){affected.Add(i);marked[i]=true;}
                if(affected.Count==0)return;
                var local=new List<int>();
                var isLocal=new bool[triangles.Length];
                for(int i=0;i<triangles.Length;i++){
                    var t=triangles[i];
                    if(marked[t.a]||marked[t.b]||marked[t.c]){local.Add(i);isLocal[i]=true;}
                }
                var localEdges=new List<(int,int)>();
                var energyFaces=new List<int>();var included=new bool[triangles.Length];
                void Include(int face){
                    if(included[face])return;
                    included[face]=true;energyFaces.Add(face);
                }
                foreach(var pair in faceEdges)if(isLocal[pair.Item1]||isLocal[pair.Item2]){
                    localEdges.Add(pair);Include(pair.Item1);Include(pair.Item2);
                }
                var energyNormals=new Vector3[triangles.Length];
                // Minimize the sharp, compressed fold while retaining the
                // length and radius of the finite rotation band. A small,
                // continuous regularizer favours the smallest correction.
                (int count,float energy) Energy(float gain){
                    foreach(int f in energyFaces){
                        var t=triangles[f];
                        energyNormals[f]=Vector3.Cross(current[t.b]-current[t.a],current[t.c]-current[t.a]).normalized;
                    }
                    float energy=0;int count=0;
                    foreach(var (a,b) in localEdges){
                        float dot=Vector3.Dot(energyNormals[a],energyNormals[b]);
                        if(dot<0){if(dot<-.2f)count++;energy+=dot*dot;}
                    }
                    return (count,energy+.001f*gain*gain);
                }
                var original=new Vector3[affected.Count];
                for(int i=0;i<affected.Count;i++)original[i]=current[affected[i]];
                void Apply(float gain){
                    for(int i=0;i<affected.Count;i++){int v=affected[i];current[v]=original[i]+gain*displacement[v];}
                }
                float best=0;var score=Energy(0);
                var candidates=new List<(float gain,int count,float energy)>();
                for(int j=1;j<=4;j++){
                    float gain=maximum*j/4;Apply(gain);var e=Energy(gain);
                    if(e.count<score.count||e.count==score.count&&e.energy<score.energy)candidates.Add((gain,e.count,e.energy));
                }
                Apply(0);
                if(candidates.Count==0)return;
                candidates.Sort((a,b)=>a.count!=b.count?a.count.CompareTo(b.count):a.energy.CompareTo(b.energy));
                // Reject any new geometric overlap in the local band. Use
                // actual triangles, with the original surface as reference.
                var before=new ContactFace[triangles.Length];
                for(int i=0;i<triangles.Length;i++)before[i]=new ContactFace(triangles[i],current);
                var pairs=new List<(int,int)>();
                // All candidate gains lie between the same two endpoint
                // surfaces. Bounds of both moving faces may therefore
                // reject a pair before invoking the shared-vertex or SAT
                // tests, while stationary faces use their current bounds.
                var sweptLo=new Vector3[triangles.Length];var sweptHi=new Vector3[triangles.Length];
                foreach(int i in local){
                    var t=triangles[i];
                    sweptLo[i]=Min(before[i].lo,Min(current[t.a]+maximum*displacement[t.a],
                        Min(current[t.b]+maximum*displacement[t.b],current[t.c]+maximum*displacement[t.c])));
                    sweptHi[i]=Max(before[i].hi,Max(current[t.a]+maximum*displacement[t.a],
                        Max(current[t.b]+maximum*displacement[t.b],current[t.c]+maximum*displacement[t.c])));
                }
                foreach(int i in local){
                    var t=triangles[i];var lo=sweptLo[i];var hi=sweptHi[i];
                    for(int j=0;j<triangles.Length;j++){
                        bool moving=isLocal[j];
                        if(i==j||(moving&&j<i))continue;
                        var otherLo=moving?sweptLo[j]:before[j].lo;
                        var otherHi=moving?sweptHi[j]:before[j].hi;
                        if(lo.x>otherHi.x||hi.x<otherLo.x||lo.y>otherHi.y||hi.y<otherLo.y||
                            lo.z>otherHi.z||hi.z<otherLo.z||SharedVertex(t,triangles[j]))continue;
                        pairs.Add((i,j));
                    }
                }
                var after=(ContactFace[])before.Clone();
                foreach(var candidate in candidates){
                    Apply(candidate.gain);
                    foreach(int i in local)after[i]=new ContactFace(triangles[i],current);
                    bool safe=true;
                    foreach(var (i,j) in pairs){
                        if(StrictOverlap(after[i],after[j])&&!StrictOverlap(before[i],before[j])){safe=false;break;}
                    }
                    if(safe){best=candidate.gain;break;}
                }
                Apply(best);
            }

            // Redistribute the compressed rows of the skin around a sharp
            // crease. A local tangent-plane relaxation retains the curved
            // surface and the volume of the pad. The contact line search
            // only accepts an improvement with no new triangle overlap.
            IEnumerable<string> FairCreases(Vector3[] current)
            {
                var displacement=new Vector3[current.Length];
                var mask=new float[current.Length];
                var normals=new Vector3[triangles.Length];
                var vertexNormals=new Vector3[current.Length];
                for(int pass=0;pass<4;pass++){
                    Array.Clear(mask,0,mask.Length);
                    Array.Clear(vertexNormals,0,vertexNormals.Length);
                    for(int i=0;i<triangles.Length;i++){
                        var t=triangles[i];
                        var n=Vector3.Cross(current[t.b]-current[t.a],current[t.c]-current[t.a]);
                        normals[i]=n.normalized;
                        vertexNormals[t.a]+=n;vertexNormals[t.b]+=n;vertexNormals[t.c]+=n;
                    }
                    foreach(var (a,b) in faceEdges){
                        float dot=Vector3.Dot(normals[a],normals[b]);
                        if(dot>=0)continue;
                        float weight=Figure.Smooth(0,.35f,-dot);
                        void Mark(int i){
                            var v=vertices[i];
                            if(v.finger<2||v.along>.88f)return;
                            mask[i]=Mathf.Max(mask[i],weight);
                        }
                        var first=triangles[a];var second=triangles[b];
                        Mark(first.a);Mark(first.b);Mark(first.c);Mark(second.a);Mark(second.b);Mark(second.c);
                    }
                    for(int i=0;i<current.Length;i++){
                        displacement[i]=Vector3.zero;
                        if(mask[i]==0||adjacent[i].Length==0)continue;
                        Vector3 sum=Vector3.zero;float edge=0;
                        foreach(int j in adjacent[i]){sum+=current[j];edge+=(current[j]-current[i]).magnitude;}
                        var delta=sum/adjacent[i].Length-current[i];
                        var normal=vertexNormals[i].normalized;
                        delta-=.35f*Vector3.Dot(delta,normal)*normal;
                        displacement[i]=Vector3.ClampMagnitude(delta,.30f*edge/adjacent[i].Length)*mask[i];
                    }
                    var component=new Vector3[current.Length];
                    var seen=new bool[current.Length];
                    var pending=new List<int>();
                    for(int start=0;start<current.Length;start++){
                        if(seen[start]||displacement[start].sqrMagnitude==0)continue;
                        pending.Clear();pending.Add(start);seen[start]=true;
                        for(int q=0;q<pending.Count;q++){
                            int i=pending[q];component[i]=displacement[i];
                            foreach(int j in adjacent[i]){
                                if(seen[j]||displacement[j].sqrMagnitude==0)continue;
                                seen[j]=true;pending.Add(j);
                            }
                        }
                        ChooseFairStep(current,component,1);
                        yield return "Hand creases";
                        foreach(int i in pending)component[i]=Vector3.zero;
                    }
                }
            }

            // Local differential smoothing of the web at high flexion.
            // The reference laplacian is transported by the actual two-bone
            // skin matrix. Relax only the joined web; leave the shaft, tip
            // and nail intact. Unpose the delta so Unity still owns skinning.
            IEnumerable<string> BuildWeb(HandPosePreset preset,int index)
            {
                var pose=poses[(int)preset];
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                for(int f=0;f<5;f++)FingerChain(pose,f,points,turns);
                var initial=Skin(points,turns);
                var current=RelaxCrease(points,turns,initial,webMask,preset==HandPosePreset.Grip?2:4,preset==HandPosePreset.Grip?.6f:.3f);
                FairIndexHinge(0,turns[1,0],current);
                if(preset==HandPosePreset.Fist||preset==HandPosePreset.Point){
                    var bendContribution=new Vector3[current.Length];
                    for(int i=0;i<current.Length;i++){
                        int f=vertices[i].finger-1;
                        if(f<1)continue;
                        // Real PIP deformation, without any web delta.
                        float neutral=Figure.PresetPose(HandPosePreset.Relaxed,f).intermediate;
                        float angle=Mathf.Clamp(pose.fingers[f].intermediate,neutral,f==2||f==3?100:90);
                        Vector3 d=angle<45?((angle-neutral)/(45-neutral))*bendDelta[f-1,0][i]
                            :angle<=90?Vector3.Lerp(bendDelta[f-1,0][i],bendDelta[f-1,1][i],(angle-45)/45)
                            :Vector3.Lerp(bendDelta[f-1,1][i],bendDelta[f-1,2][i],(angle-90)/10);
                        bendContribution[i]=Blend(vertices[i],d,points,turns,true);
                        current[i]+=bendContribution[i];
                    }
                    for(int f=2;f<=3;f++)for(int link=1;link<3;link++)
                        FairClosedHinge(f,link,points,turns,current);
                    for(int f=2;f<=4;f++){
                        yield return "Hand hinges";
                        FairClosedHinge(f,0,points,turns,current);
                    }
                    foreach(var step in FairCreases(current))yield return step;
                    for(int i=0;i<current.Length;i++)current[i]-=bendContribution[i];
                }
                SaveCorrection(points,turns,initial,current,out webDelta[index],out webNormal[index]);
                yield return "Hand web";
            }

            Vector3[] RelaxCrease(Vector3[,] points,Quaternion[,] turns,Vector3[] initial,float[] mask,int passes,float detail)
            {
                var current=(Vector3[])initial.Clone();var next=(Vector3[])initial.Clone();
                var reference=new Vector3[current.Length];var active=new List<int>();
                for(int i=0;i<current.Length;i++)
                    if(mask[i]!=0&&adjacent[i].Length!=0){
                        reference[i]=detail*Blend(vertices[i],laplacian[i],points,turns,true);
                        active.Add(i);
                    }
                for(int pass=0;pass<passes;pass++){
                    foreach(int i in active){
                        Vector3 sum=Vector3.zero;foreach(int j in adjacent[i])sum+=current[j];
                        next[i]=current[i]+.7f*mask[i]*(sum/adjacent[i].Length-current[i]-reference[i]);
                    }
                    (current,next)=(next,current);
                }
                return current;
            }

            IEnumerable<string> BuildBendFrames()
            {
                var neutral=new Gesture();
                for(int k=0;k<3;k++)neutral.thumb[k]=Quaternion.identity;
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                for(int f=0;f<5;f++)FingerChain(neutral,f,points,turns);
                var initial=Skin(points,turns);
                for(int f=1;f<5;f++){
                    int first=firstBone+3*f;
                    var affected=new List<int>();
                    var mask=new float[vertices.Length];
                    for(int i=0;i<vertices.Length;i++){
                        var v=vertices[i];var w=v.weight;
                        if(w.boneIndex0>=first&&w.boneIndex0<first+3||
                            w.boneIndex1>=first&&w.boneIndex1<first+3)affected.Add(i);
                        if(v.finger!=f+1)continue;
                        // The compressed palmar skin is relaxed around PIP,
                        // keeping both adjacent rigid shafts and the nail.
                        mask[i]=Figure.Smooth(.12f,.32f,v.along)*Figure.Smooth(.70f,.51f,v.along)*Figure.Smooth(.35f,-.4f,v.dorsal);
                    }
                    var driven=affected.ToArray();
                    for(int frame=0;frame<(f==2||f==3?3:2);frame++){
                        BuildBend(f,frame,initial,driven,mask);
                        yield return "Finger bend";
                    }
                }
            }

            void BuildBend(int finger,int frame,Vector3[] neutral,int[] driven,float[] mask)
            {
                float angle=frame==0?45:frame==1?90:100;
                var pose=new Gesture();
                for(int k=0;k<3;k++)pose.thumb[k]=Quaternion.identity;
                pose.fingers[finger]=new FingerPose(0,angle,0);
                pose.tilt[finger]=poses[(int)HandPosePreset.Fist].tilt[finger];
                var points=new Vector3[5,4];var turns=new Quaternion[5,3];
                for(int f=0;f<5;f++)FingerChain(pose,f,points,turns);
                var initial=(Vector3[])neutral.Clone();
                foreach(int i in driven)initial[i]=Blend(vertices[i],vertices[i].point,points,turns);
                var corrected=RelaxCrease(points,turns,initial,mask,finger==1?4:3,.3f);
                int parent=firstBone+3*finger,child=parent+1;
                Vector3 pivot=bind[finger,1];
                for(int i=0;i<corrected.Length;i++){
                    var v=vertices[i];var w=v.weight;
                    if(v.finger!=finger+1 || w.weight1==0 || !(w.boneIndex0==parent&&w.boneIndex1==child || w.boneIndex1==parent&&w.boneIndex0==child))continue;
                    float dorsal=.8f*Figure.Smooth(0,.75f,v.dorsal)*Figure.Smooth(.18f,.32f,v.along)*Figure.Smooth(.66f,.5f,v.along);
                    float share=w.boneIndex0==child?w.weight0:w.weight1;
                    // Circular blending restores the dorsal radius lost
                    // by linear two-bone skinning while the pad can compress.
                    var spherical=pivot+Quaternion.Slerp(Quaternion.identity,turns[finger,1],share)*(v.point-pivot);
                    corrected[i]+=dorsal*(spherical-initial[i]);
                }
                if(finger==1)FairIndexHinge(1,turns[finger,1],corrected);
                SaveCorrection(points,turns,initial,corrected,out bendDelta[finger-1,frame],out bendNormal[finger-1,frame]);
            }

            void SaveCorrection(Vector3[,] points,Quaternion[,] turns,Vector3[] initial,Vector3[] current,out Vector3[] delta,out Vector3[] normals)
            {
                delta=new Vector3[current.Length];
                var changed=new Vector3[current.Length];
                var moved=new bool[current.Length];
                var basis=new Vector3[16,3];
                for(int f=0;f<5;f++)for(int k=0;k<3;k++){
                    var rotation=turns[f,k];int b=3*f+k;
                    basis[b,0]=rotation*Vector3.right;
                    basis[b,1]=rotation*Vector3.up;
                    basis[b,2]=rotation*Vector3.forward;
                }
                basis[15,0]=Vector3.right;basis[15,1]=Vector3.up;basis[15,2]=Vector3.forward;
                for(int i=0;i<current.Length;i++){
                    var v=vertices[i];Vector3 d=current[i]-initial[i];
                    if(d.sqrMagnitude>0){
                        var w=v.weight;
                        int a=RelativeBone(w.boneIndex0,firstBone),b=RelativeBone(w.boneIndex1,firstBone);
                        Vector3 x=w.weight0*basis[a,0]+w.weight1*basis[b,0];
                        Vector3 y=w.weight0*basis[a,1]+w.weight1*basis[b,1];
                        Vector3 z=w.weight0*basis[a,2]+w.weight1*basis[b,2];
                        float det=Vector3.Dot(x,Vector3.Cross(y,z));
                        if(Mathf.Abs(det)>1e-5f)delta[i]=new Vector3(Vector3.Dot(d,Vector3.Cross(y,z)),Vector3.Dot(d,Vector3.Cross(z,x)),Vector3.Dot(d,Vector3.Cross(x,y)))/det;
                    }
                    changed[i]=v.point+delta[i];
                    // Preserve signed-zero arithmetic on the coordinate axes.
                    moved[i]=!delta[i].Equals(Vector3.zero)||v.point.x==0||v.point.y==0||v.point.z==0;
                }
                // Welded normals follow the same correction at UV seams.
                // Keep the original face accumulation order.
                var after=new Vector3[current.Length];
                for(int i=0;i<triangles.Length;i++){
                    var t=triangles[i];
                    Vector3 b=moved[t.a]||moved[t.b]||moved[t.c]?
                        Vector3.Cross(changed[t.b]-changed[t.a],changed[t.c]-changed[t.a]):restFaceNormals[i];
                    after[t.a]+=b;after[t.b]+=b;after[t.c]+=b;
                }
                normals=new Vector3[current.Length];
                for(int i=0;i<normals.Length;i++)normals[i]=sign*(after[i].normalized-restNormals[i]);
            }

            internal int ShapeIndex(Vector3 pattern) =>
                byPattern.TryGetValue(Canonical(pattern),out int index)?index:-1;

            internal bool WebDelta(int shape,int index,out Vector3 position,out Vector3 normal)
            {
                return ShapeDelta(webDelta[shape],webNormal[shape],index,out position,out normal);
            }

            internal bool BendDelta(int finger,int frame,int index,out Vector3 position,out Vector3 normal)
            {
                return ShapeDelta(bendDelta[finger-1,frame],bendNormal[finger-1,frame],index,out position,out normal);
            }

            bool ShapeDelta(Vector3[] delta,Vector3[] normals,int index,out Vector3 position,out Vector3 normal)
            {
                position=toSpread.MultiplyVector(Canonical(delta[index]));
                normal=toSpread.MultiplyVector(Canonical(normals[index]));
                return position.sqrMagnitude>0||normal.sqrMagnitude>0;
            }
        }

        internal readonly Side[] hands;
        internal HandContact(BodyRig rig,Side right)
        {
            hands=new[]{new Side(rig,right),right};
        }
    }
}
