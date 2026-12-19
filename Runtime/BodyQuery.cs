using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        static Vector3 Unit(Vector3 a,Vector3 b)
        {
            var n=Vector3.Cross(a,b);
            return n/Mathf.Max(1e-15f,n.magnitude);
        }

        // Ray through a named cross-section. Return a point on a real triangle
        // and its geometric normal, including the sloping shoulder and temples.
        internal Vector3 Sample(Region r,float t,float angle,out Vector3 normal,out BoneWeight weight)
        {
            float y=BodyField.Y(r,t);
            Vector3 origin=new Vector3(0,y,0);
            int side=r==Region.ArmL || r==Region.FootL || r==Region.LegL?-1:1;
            bool arm=r==Region.ArmL || r==Region.ArmR;
            if(arm)origin.x=side*.205f;
            else if(r==Region.LegL || r==Region.LegR || r==Region.FootL || r==Region.FootR)origin.x=side*.095f;
            origin=rig.Map(r,origin);
            var ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            if(arm){
                origin=rig.Spread(r,origin);
                ray=Quaternion.Euler(0,0,side*90)*ray;
            }
            float best=float.PositiveInfinity;
            Vector3 result=default;
            normal=default;weight=default;
            // Torso, legs and feet are entirely in the registered rings.
            // The hand, head and seam blocks contain no such panels.
            int end=r==Region.Trunk || r==Region.LegL || r==Region.LegR ||
                r==Region.FootL || r==Region.FootR?trunkEnd:panels.Count;
            for(int i=r==Region.Head?trunkEnd:0;i<end;i++)
            {
                var f=panels[i];
                if(f.part!=r && !(r==Region.Neck && f.part==Region.Head))continue;
                var a=nodes[f.a];var b=nodes[f.b];var c=nodes[f.c];
                var ab=b.p-a.p;var ac=c.p-a.p;
                var h=Vector3.Cross(ray,ac);
                float det=Vector3.Dot(ab,h);
                if(Mathf.Abs(det)<1e-12f)continue;
                var ap=origin-a.p;
                float u=Vector3.Dot(ap,h)/det;
                if(u<-.0001f || u>1.0001f)continue;
                var q=Vector3.Cross(ap,ab);
                float v=Vector3.Dot(ray,q)/det;
                if(v<-.0001f || u+v>1.0001f)continue;
                float distance=Vector3.Dot(ac,q)/det;
                if(distance<0 || distance>=best)continue;
                best=distance;normal=Unit(ab,ac);
                result=origin+distance*ray;
                weight=u>v && u>1-u-v?b.weight:v>1-u-v?c.weight:a.weight;
            }
            if(float.IsPositiveInfinity(best)){
                // Outside a closed ring, use the nearest sample in the chart.
                Vector3 guide=rig.Map(r,BodyField.Pattern(r,t,angle));
                if(arm)guide=rig.Spread(r,guide);
                // At a branching seam the section has more than one arc.
                // Keep its elevation and choose the closest point on the cloth
                // chart, including the front and back of an open armscye.
                for(int i=r==Region.Head?trunkEnd:0;i<end;i++){
                    var f=panels[i];
                    if(f.part!=r && !(r==Region.Neck && f.part==Region.Head))continue;
                    var a=nodes[f.a];var b=nodes[f.b];var c=nodes[f.c];
                    Vector3 q=(a.p+b.p+c.p)/3;
                    if(r==Region.Trunk){
                        // Choose the point on a seam edge at this elevation.
                        Vector3 u=a.p,v=b.p,w=c.p;
                        if(u.y>v.y)(u,v)=(v,u);
                        if(v.y>w.y)(v,w)=(w,v);
                        if(u.y>v.y)(u,v)=(v,u);
                        if(origin.y<u.y || origin.y>w.y)continue;
                        var left=Vector3.Lerp(u,w,Mathf.InverseLerp(u.y,w.y,origin.y));
                        var right=origin.y<v.y?Vector3.Lerp(u,v,Mathf.InverseLerp(u.y,v.y,origin.y)):
                            Vector3.Lerp(v,w,Mathf.InverseLerp(v.y,w.y,origin.y));
                        var edge=right-left;
                        q=Vector3.Lerp(left,right,Vector3.Dot(guide-left,edge)/Mathf.Max(1e-10f,edge.sqrMagnitude));
                    }
                    float distance=(q-guide).sqrMagnitude;
                    if(distance>=best)continue;
                    best=distance;normal=Unit(b.p-a.p,c.p-a.p);result=q;weight=a.weight;
                }
            }
            return result;
        }
    }
}
