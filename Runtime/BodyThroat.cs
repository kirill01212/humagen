using UnityEngine;

namespace PapaNov.Humagen
{
    // Both halves of HM08 use the same 52 columns, ordered from +X towards +Z.
    // The shoulder end is fixed in thorax space. The other end is expressed
    // in the unscaled skull chart before the face is generated.
    internal sealed partial class BodySurface
    {
        internal const int ThroatSides=52;
        const float BorderY=1.526f;
        // Rigid translation of the head into this figure (Figure.HeadLift).
        internal Vector3 lift;
        internal readonly int[] throat=new int[ThroatSides];
        internal readonly Vector3[] throatNormal=new Vector3[ThroatSides];

        // Tips of the modelled HM08 v1 nipples, right and left: the most
        // anterior chest vertices of the female base and on the male pectoral
        // at 73 % of stature, 0.20 m apart. Rest positions after Register.
        const int NippleRight=8454,NippleLeft=1782;
        internal Vector3 NippleTip(int side)=>nodes[native[side>0?NippleRight:NippleLeft]].p;

        // Width of the actual neck and its material transition. The facial
        // sculpt uses a fixed reference collar before joining this surface.
        internal float NeckSize=>Mathf.Clamp(.93f*d.NeckWidth,.76f,1.16f);

        // y is relative to the head (1.58), in metres. The axis inclines
        // towards the mastoids. Depth is asymmetric, with a deeper nape.
        const float AxisY=1.52f;
        float AxisZ=>Mathf.Lerp(.010f,.003f,d.Sex);
        float AxisSlope=>Mathf.Lerp(.27f,.10f,d.Sex);
        float Axis(float y)=>AxisZ+AxisSlope*(y-AxisY);
        // Keep the shader's muscle relief centred on these same sections.
        internal Vector4 NeckProfile=>new Vector4(NeckSize,AxisZ,AxisSlope,AxisY);

        Vector3 NeckSection(float a,float y)
        {
            float s=Mathf.Sin(a),c=Mathf.Cos(a),k=NeckSize;
            float baseFlare=Mathf.Clamp01((1.543f-y)/.093f);
            baseFlare*=baseFlare;
            float nape=Smooth(.10f,-.90f,s);
            float returnArc=Mathf.Max(0,(y-1.515f)/.044f);
            returnArc*=returnArc;
            float wide=(.055f+.030f*baseFlare+.004f*Fullness(d))*(1-.03f*d.Sex);
            // The occipital line and the angle behind the ear follow skull
            // size, even on a small skull above a heavy, muscular neck.
            float upper=Smooth(1.483f,1.56f,y);
            float ear=(.051f-.005f*d.Sex)*d.HeadSize+.002f*Fullness(d);
            wide=Mathf.Lerp(wide,ear/k,.75f*upper);
            // A shallow taper continues across the shared row and under
            // the ear. Keep the back broad where the trapezius inserts.
            wide-=.0029f*Smooth(1.508f,1.582f,y)*(1-nape);
            float depth=.0525f+.018f*baseFlare+nape*(.008f+.010f*baseFlare+.0048f*returnArc);
            // The broad posterior slip fans out along the trapezius.
            float rear=Smooth(.15f,-.62f,s)*Smooth(1.55f,1.455f,y);
            wide+=.012f*rear;
            float front=Smooth(.12f,.72f,s);
            // The throat curves under the jaw above the larynx.
            depth+=.0035f*front*d.Sex*returnArc;
            float x=wide*c;
            float tone=Figure.Tone(d);
            float scm=BellW(Mathf.Abs(x)-(.013f+.32f*(y-1.45f)),.010f);
            float relief=(.0026f+.0019f*tone)*scm
                *front*Smooth(1.451f,1.49f,y);
            float z=Axis(y)+k*(depth*s+relief);
            // Posterior crest of the two HM08 bases is 67 / 57 mm
            // behind the chart origin. Curve forward just below that line.
            float target=rig.Bind[4].z-(.074f-.010f*d.Sex)*d.HeadSize;
            float end=Axis(1.559f)-k*(.0525f+.008f+.0048f);
            z+=nape*Smooth(1.464f,1.559f,y)*(target-end);
            return new Vector3(k*x,y+lift.y,z);
        }

        // Transfer rotation over the length of the muscle instead of
        // moving the throat as a rigid pendant of the skull. At the front
        // the jaw starts to carry the tissue earlier than at the nape.
        BoneWeight ThroatBinding(Vector3 p)
        {
            float y=p.y-lift.y;
            float z=p.z-Axis(y);
            float front=Smooth(-.04f,.054f,z);
            // A radial falloff keeps the shoulder girdle on the chest.
            // Without it two adjacent nodes at C7 can rotate 30° apart.
            float radius=new Vector2(p.x,z*.875f).magnitude;
            float falloff=Smooth(.139f,.045f*NeckSize,radius);
            y-=.35f*Mathf.Max(0,radius-.062f*NeckSize);
            float mid=1.524f-.015f*front;
            if(y<mid)return Pair(2,3,falloff*Smooth(1.447f,mid,y));
            return Pair(3,4,Smooth(mid,1.596f-.024f*front,y));
        }

        static float BellW(float x,float w){float t=x/w;return Mathf.Exp(-t*t);}

        static System.Collections.Generic.HashSet<int> loopSources;
        bool AboveLoop(int node)
        {
            var v=nodes[node];
            if(v.part!=Region.Head || v.source<0)return false;
            loopSources??=new System.Collections.Generic.HashSet<int>(Border[2]);
            return !loopSources.Contains(v.source);
        }
        // The body's own pattern coordinates of a figure point (Register).
        Vector3 BodyPattern(Vector3 p)=>new Vector3(p.x/rig.HipScale,rig.PatternY(p.y),p.z);

        Vector3 OnSection(Vector3 p,float at=float.NaN)
        {
            float y=float.IsNaN(at)?p.y-lift.y:at;
            return NeckSection(Mathf.Atan2((p.z-Axis(y))*.90f,p.x),y);
        }

        // Fair the registered shoulder rows onto the inclined sections.
        const float NeckBase=1.44f;
        void HeadThroat()
        {
            // The registered row next to the HM08 loop becomes one clean row on
            // the tube just below it. Its raw heights straddle the loop.
            var loop=new System.Collections.Generic.HashSet<int>(headRing);
            var row=new System.Collections.Generic.HashSet<int>();
            foreach(var f in skin){
                if(!loop.Contains(f.a) && !loop.Contains(f.b) && !loop.Contains(f.c))continue;
                foreach(int i in new[]{f.a,f.b,f.c})
                    if(nodes[i].source<0 && row.Add(i)){
                        var v=nodes[i];v.p=OnSection(v.p,BorderY-.008f);nodes[i]=v;
                    }
            }
            // The rows under it keep their order: their heights relax towards
            // the harmonic field between that row and the trapezius, so no row
            // of the upper neck folds over the one above it.
            var near=new System.Collections.Generic.Dictionary<int,System.Collections.Generic.List<int>>();
            float Rad(Vector3 p)=>new Vector2(p.x,p.z-Axis(p.y-lift.y)).magnitude;
            bool Neck(int i){
                var v=nodes[i];
                return v.source<0 && !row.Contains(i) && v.p.y-lift.y>=NeckBase && Rad(v.p)<=.14f;
            }
            foreach(var f in skin){
                void Edge(int i,int j){
                    if(!Neck(i))return;
                    if(!near.TryGetValue(i,out var list))near.Add(i,list=new System.Collections.Generic.List<int>());
                    if(!list.Contains(j))list.Add(j);
                }
                Edge(f.a,f.b);Edge(f.a,f.c);Edge(f.b,f.a);Edge(f.b,f.c);Edge(f.c,f.a);Edge(f.c,f.b);
            }
            var raw=new System.Collections.Generic.Dictionary<int,float>();
            var height=new System.Collections.Generic.Dictionary<int,float>();
            var follow=new System.Collections.Generic.Dictionary<int,float>();
            foreach(int i in near.Keys){
                float y=nodes[i].p.y-lift.y;
                raw[i]=height[i]=y;
                follow[i]=Smooth(NeckBase,BorderY-.02f,y)*Smooth(.14f,.10f,Rad(nodes[i].p));
            }
            var next=new System.Collections.Generic.Dictionary<int,float>();
            for(int pass=0;pass<400;pass++){
                foreach(var entry in near){
                    float sum=0;
                    foreach(int j in entry.Value)sum+=height.TryGetValue(j,out var h)?h:nodes[j].p.y-lift.y;
                    next[entry.Key]=Mathf.Lerp(raw[entry.Key],sum/entry.Value.Count,follow[entry.Key]);
                }
                foreach(var entry in next)height[entry.Key]=entry.Value;
            }
            // Evaluate the section at the relaxed height.
            var weight=new System.Collections.Generic.Dictionary<int,float>();
            foreach(var entry in height){
                int i=entry.Key;
                var v=nodes[i];
                float r=Rad(v.p);
                v.p.y=entry.Value+lift.y;
                float w=Smooth(NeckBase,BorderY-.006f,entry.Value)*Smooth(.14f,.10f,r);
                v.p=Vector3.Lerp(v.p,OnSection(v.p),w);
                nodes[i]=v;weight[i]=w;
            }
            var linked=new System.Collections.Generic.List<(int,int,int)>();
            foreach(var f in skin){
                void Link(int i,int b,int c){if(weight.ContainsKey(i))linked.Add((i,b,c));}
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var sum4=new System.Collections.Generic.Dictionary<int,Vector4>();
            // Fair the turn from the trapezius into the base of the neck: the
            // coarse HM08 rows otherwise crease where the slope meets the tube.
            for(int j=0;j<12;j++){
                sum4.Clear();
                foreach(var (a,b,c) in linked){
                    sum4.TryGetValue(a,out var p);
                    Vector4 delta=nodes[b].p+nodes[c].p;
                    delta.w=2;sum4[a]=p+delta;
                }
                foreach(var entry in sum4){
                    int i=entry.Key;
                    var v=nodes[i];
                    float w=weight[i];
                    v.p=Vector3.Lerp(v.p,(Vector3)entry.Value/entry.Value.w,2.4f*w*(1-w));
                    nodes[i]=v;
                }
            }
            // Nodes already on the tube stay; the rest of the shoulder line is faired.
            var onTube=new System.Collections.Generic.HashSet<int>(row);
            foreach(var entry in weight)if(entry.Value>.02f)onTube.Add(entry.Key);
            FairTrapezius(onTube);
        }

        // The cut through HM08 is a zigzag, with alternating valence at
        // the serrated edge. Fair across the cut, including the first
        // cervical rows. A fixed outer row preserves the shared tangent.
        void FilletNeck()
        {
            var weight=new System.Collections.Generic.Dictionary<int,float>();
            var linked=new System.Collections.Generic.List<(int,int,int)>();
            foreach(var f in skin){
                void Link(int i,int b,int c){
                    var v=nodes[i];
                    float y=v.p.y-lift.y;
                    if(y<1.426f || Mathf.Abs(v.p.x)>.19f)return;
                    if(!weight.TryGetValue(i,out float w)){
                        float z=v.p.z-Axis(y),r=new Vector2(v.p.x,z).magnitude;
                        float side=Smooth(.79f,.14f,z/Mathf.Max(r,1e-4f));
                        w=Smooth(1.453f,1.507f,y)*Smooth(1.539f,1.521f,y)
                            *Smooth(.15f,.095f,r)*Mathf.Lerp(.32f,1,side);
                        weight.Add(i,w);
                    }
                    if(w>0)linked.Add((i,b,c));
                }
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var sum=new System.Collections.Generic.Dictionary<int,Vector4>();
            for(int j=0;j<9;j++){
                sum.Clear();
                foreach(var (a,b,c) in linked){
                    sum.TryGetValue(a,out var p);
                    Vector4 delta=nodes[b].p+nodes[c].p;
                    delta.w=2;sum[a]=p+delta;
                }
                foreach(var entry in sum){
                    var v=nodes[entry.Key];
                    var target=(Vector3)entry.Value/entry.Value.w;
                    v.p=Vector3.Lerp(v.p,target,.53f*weight[entry.Key]);
                    nodes[entry.Key]=v;
                }
            }
            foreach(int i in weight.Keys){
                var v=nodes[i];
                // Preserve the peak of the thyroid cartilage after fairing.
                // The upper plane returns to the hyoid, the lower plane
                // recedes more gradually towards the trachea.
                float y=v.p.y-lift.y;
                float z=v.p.z-Axis(y);
                float tip=BellW(v.p.x,.011f*NeckSize)*BellW(y-1.507f,y>1.507f?.010f:.018f);
                v.p.z+=.0058f*(1-.88f*d.Sex)*(1-.58f*Fullness(d))*Smooth(.031f,.05f,z)
                    *tip*Smooth(1.535f,1.522f,y);

                float r=new Vector2(v.p.x,z*.875f).magnitude;
                // Medial points in the arm chart also retain humerus
                // influence. Fade it out before the neck takes over.
                float arm=Figure.ArmShare(v.weight);
                if(arm>0 && r>.137f)
                    v.weight=Pair(2,v.p.x<0?5:8,arm*Smooth(.137f,.161f,r));
                else v.weight=ThroatBinding(v.p);
                nodes[i]=v;
            }
        }

        // The top of the trapezius around the faired neck keeps a crease of
        // the registered HM08 rows (40-55 degrees at 0.14-0.18 m from the
        // neck axis), a notch in the profile. Fair that ring of skin alone.
        void FairTrapezius(System.Collections.Generic.HashSet<int> fixedNodes)
        {
            var weight=new System.Collections.Generic.Dictionary<int,float>();
            var linked=new System.Collections.Generic.List<(int,int,int)>();
            foreach(var f in skin){
                void Link(int i,int b,int c){
                    var v=nodes[i];
                    if(v.source>=0 || fixedNodes.Contains(i))return;
                    if(!weight.TryGetValue(i,out float w)){
                        float y=v.p.y-lift.y,r=new Vector2(v.p.x,v.p.z+.004f).magnitude;
                        w=Smooth(1.40f,1.45f,y)*Smooth(.09f,.12f,r)*Smooth(.21f,.17f,r);
                        weight.Add(i,w);
                    }
                    if(w>0)linked.Add((i,b,c));
                }
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var sum=new System.Collections.Generic.Dictionary<int,Vector4>();
            for(int j=0;j<8;j++){
                sum.Clear();
                foreach(var (a,b,c) in linked){
                    sum.TryGetValue(a,out var p);
                    Vector4 delta=nodes[b].p+nodes[c].p;
                    delta.w=2;sum[a]=p+delta;
                }
                foreach(var entry in sum){
                    var v=nodes[entry.Key];
                    v.p=Vector3.Lerp(v.p,(Vector3)entry.Value/entry.Value.w,.5f*weight[entry.Key]);
                    nodes[entry.Key]=v;
                }
            }
        }

        int[] headRing;

        void PlaceHeadBorder()
        {
            headRing=new int[ThroatSides];
            for(int j=0;j<ThroatSides;j++){
                int i=headRing[j]=lookup[Border[2][(j+ThroatSides/2)%ThroatSides]];
                var v=nodes[i];
                v.p=NeckSection(Arc(j,ThroatSides),BorderY);
                v.pattern=BodyPattern(v.p);v.weight=ThroatBinding(v.p);
                nodes[i]=v;
            }
        }

        // Continue each original meridian to the sloping edge below the
        // mandibular arch. Equal angular sampling removes the old triangle
        // fans and provides a common tangent on both skinned surfaces.
        void ThroatBridge()
        {
            if(headRing==null)return;
            var lo=headRing;
            const int steps=4;
            for(int row=1;row<=steps;row++){
                var hi=row==steps?throat:new int[ThroatSides];
                for(int j=0;j<ThroatSides;j++){
                    float a=Arc(j,ThroatSides);
                    float y=Mathf.Lerp(BorderY,1.550f-.009f*Mathf.Sin(a),(float)row/steps);
                    var p=NeckSection(a,y);
                    hi[j]=nodes.Count;
                    nodes.Add(new Node{pattern=BodyPattern(p),p=p,part=Region.Neck,weight=ThroatBinding(p),source=-1});
                    if(row!=steps)continue;
                    var around=NeckSection(a+.005f,y)-NeckSection(a-.005f,y);
                    var up=NeckSection(a,y+.001f)-NeckSection(a,y-.001f);
                    throatNormal[j]=Vector3.Cross(up.normalized,around.normalized).normalized;
                }
                for(int j=0;j<ThroatSides;j++){
                    int k=(j+1)%ThroatSides;
                    float y=nodes[hi[j]].pattern.y;
                    skin.Add(new Panel{a=lo[j],b=hi[j],c=hi[k],part=Region.Neck,height=y});bands.Add(1);
                    skin.Add(new Panel{a=lo[j],b=hi[k],c=lo[k],part=Region.Neck,height=y});bands.Add(1);
                }
                lo=hi;
            }
            FilletNeck();
        }
    }
}
