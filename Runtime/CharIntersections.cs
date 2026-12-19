using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class CharFitSurface
    {
        static bool Disjoint(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            =>a.x>d.x || a.y>d.y || a.z>d.z || b.x<c.x || b.y<c.y || b.z<c.z;

        // Separating axis test for two triangles. Also test in-plane edge
        // normals for the coplanar case. Inclusive of touching surfaces.
        static bool Separate(in Triangle a,in Triangle b,Vector3 axis)
        {
            float x=Vector3.Dot(axis,a.b-a.a),y=Vector3.Dot(axis,a.c-a.a);
            float p=Vector3.Dot(axis,b.a-a.a),q=Vector3.Dot(axis,b.b-a.a),r=Vector3.Dot(axis,b.c-a.a);
            return Mathf.Max(0,Mathf.Max(x,y))<Mathf.Min(p,Mathf.Min(q,r)) ||
                   Mathf.Min(0,Mathf.Min(x,y))>Mathf.Max(p,Mathf.Max(q,r));
        }

        static bool EdgesApart(in Triangle a,in Triangle b,Vector3 edge)
        {
            return Separate(a,b,Vector3.Cross(edge,b.b-b.a)) || Separate(a,b,Vector3.Cross(edge,b.c-b.b)) ||
                Separate(a,b,Vector3.Cross(edge,b.a-b.c)) || Separate(a,b,Vector3.Cross(edge,a.n));
        }

        static bool Crosses(in Triangle a,in Triangle b)
        {
            if(Separate(a,b,a.n)||Separate(a,b,b.n))return false;
            if(EdgesApart(a,b,a.b-a.a)||EdgesApart(a,b,a.c-a.b)||EdgesApart(a,b,a.a-a.c))return false;
            return !Separate(a,b,Vector3.Cross(b.b-b.a,b.n)) && !Separate(a,b,Vector3.Cross(b.c-b.b,b.n)) &&
                !Separate(a,b,Vector3.Cross(b.a-b.c,b.n));
        }

        bool Neighbours(int i,int j)
        {
            for(int a=i*3;a<i*3+3;a++)
                for(int b=j*3;b<j*3+3;b++)if(indices[a]==indices[b])return true;
            return false;
        }
        public int Intersections(CharFitSurface other,Action<int,int> hit=null)
        {
            int total=0;
            bool self=other==this;
            void Visit(int i,int j)
            {
                ref readonly var a=ref tree[i];
                ref readonly var b=ref other.tree[j];
                if(self && a.start>=b.end)return;
                if(Disjoint(a.lo,a.hi,b.lo,b.hi))return;
                if(a.left!=0 && (b.left==0 || a.end-a.start>=b.end-b.start)){
                    Visit(a.left,j);Visit(a.right,j);return;
                }
                if(b.left!=0){Visit(i,b.left);Visit(i,b.right);return;}
                for(int k=a.start;k<a.end;k++)
                for(int l=b.start;l<b.end;l++){
                    ref readonly var x=ref faces[k];
                    ref readonly var y=ref other.faces[l];
                    if(self && k>=l)continue;
                    if(Disjoint(x.lo,x.hi,y.lo,y.hi))continue;
                    if(self && Neighbours(x.index,y.index))continue;
                    if(!Crosses(x,y))continue;
                    hit?.Invoke(x.index,y.index);total++;
                }
            }
            Visit(0,0);
            return total;
        }
    }
}
