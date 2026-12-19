using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // How far fat folds a body: none to a BMI near 25, full at 35; a
        // trained body carries the same mass with less fat.
        internal static float Fullness(Dims d)=>
            Smooth(25.5f,35,d.Mass/(d.Height*d.Height)-8*(d.Muscle-.5f));

        // Carry the sloping trapezius past the medial shoulder. In the
        // hanging pose the deltoid used to stand above the yoke, especially
        // on shorter torsos. Keep the full base of the neck above C7.
        void ShapeYoke(Vector3[] normal)
        {
            float heavy=Smooth(.5f,1,d.Muscle)*Smooth(24,34,d.Mass/(d.Height*d.Height));
            if(!Figure.UseAssetHead && heavy<=0)return;
            float drop=.010f*heavy*Mathf.Sqrt(d.Height/1.78f);
            // A narrow girdle already has a lower shoulder contour in HM08.
            float shoulderDrop=.015f+.005f*d.Muscle-.010f*d.Sex*rig.NeckSlenderness;
            var asset=Anatomy.data;
            var seen=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<asset.count;i++){
                int k=native[asset.source[i]];
                if(!seen.Add(k))continue;
                var v=nodes[k];
                bool arm=v.part==Region.ArmL || v.part==Region.ArmR;
                if(v.part!=Region.Trunk && v.part!=Region.Neck && !arm || normal[k].sqrMagnitude==0)continue;
                // In the rest pose the arm lies sideways: its top faces up.
                float x=Mathf.Abs(v.p.x)/Mathf.Max(rig.Bind[8].x,.1f),y=rig.PatternY(v.p.y);
                float up=Smooth(.15f,.6f,normal[k].normalized.y);
                float w=up*Smooth(.15f,.35f,x)*Smooth(1.7f,1.0f,x)*Smooth(1.36f,1.42f,y)*Smooth(1.60f,1.56f,y);
                float slope=Figure.UseAssetHead?
                    shoulderDrop*Smooth(.39f,1.02f,x)-.004f*Bell(x-.48f,.18f):0;
                if(w<=0)continue;
                v.p.y-=(drop+slope)*w;
                nodes[k]=v;
            }
        }

        // Soft tissue of a full body. The registered forms swell
        // evenly, like a shell blown up from inside. Fat is heavy: it settles
        // into the lower belly, which hangs over a fold above the pubis, it
        // rolls over the iliac crests at the flanks and, on a woman, folds
        // below the shoulder blades. Works on the skin before the garments
        // are fitted, in the cutting chart (x over the hip scale, standard
        // height), along each node's outward normal.
        void ShapeTorso()
        {
            var normal=new Vector3[nodes.Count];
            foreach(var f in skin){
                var n=Vector3.Cross(nodes[f.b].p-nodes[f.a].p,nodes[f.c].p-nodes[f.a].p);
                normal[f.a]+=n;normal[f.b]+=n;normal[f.c]+=n;
            }
            ShapeYoke(normal);
            float fat=Fullness(d);
            if(fat<=0)return;
            float size=Mathf.Sqrt(d.Height/1.78f)*fat;
            var asset=Anatomy.data;
            var seen=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<asset.count;i++){
                int k=native[asset.source[i]];
                if(!seen.Add(k))continue;
                var v=nodes[k];
                if(v.part!=Region.Trunk && v.part!=Region.LegL && v.part!=Region.LegR)continue;
                float x=Mathf.Abs(v.pattern.x),y=v.pattern.y;
                if(y<.86f || y>1.34f || normal[k].sqrMagnitude==0)continue;
                var n=normal[k].normalized;
                // Around the trunk: 0 in front, 90 at the side, 180 behind.
                float around=Mathf.Atan2(Mathf.Abs(n.x),n.z)*Mathf.Rad2Deg;
                float front=Smooth(70,35,around);
                // Belly: the upper part flattens, the lower part fills and
                // slides down over the pannus fold, which curves up towards
                // the hips.
                float centre=Smooth(.17f,.06f,x);
                float fold=.94f+1.5f*x*x;
                float h=front*centre*(-.007f*Bell(y-1.17f,.05f)+.008f*Bell(y-1.0f,.035f))
                    -.013f*front*Smooth(.20f,.12f,x)*Bell(y-fold,y<fold?.03f:.02f);
                float drop=-.018f*front*centre*Bell(y-1.0f,.05f);
                // Flank rolls over the iliac crest at the side. They end
                // before the lumbar furrow instead of crossing the back.
                float flank=Bell((around-105)/30,1);
                h+=flank*(.010f*Bell(y-1.085f,.035f)-.005f*Bell(y-1.035f,.02f));
                // The bra-line roll below the shoulder blades on a woman.
                float back=Smooth(125,155,around)*Smooth(.03f,.07f,x)*Smooth(.16f,.11f,x);
                h+=d.Sex*back*(.005f*Bell(y-1.19f,.03f)-.004f*Bell(y-1.235f,.016f));
                v.p+=size*(h*n+drop*Vector3.up);
                nodes[k]=v;
            }
        }
    }
}
