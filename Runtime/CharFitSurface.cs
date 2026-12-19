using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    // Closest points and triangle intersections for fitted clothing.
    internal sealed partial class CharFitSurface
    {
        struct Triangle
        {
            public Vector3 a,b,c,n,centre,lo,hi;
            public float area;
            public int index;
        }
        struct Node
        {
            public Vector3 lo,hi;
            public int start,end,left,right;
            public float Distance2(Vector3 p)
            {
                float x=p.x<lo.x?lo.x-p.x:p.x>hi.x?p.x-hi.x:0;
                float y=p.y<lo.y?lo.y-p.y:p.y>hi.y?p.y-hi.y:0;
                float z=p.z<lo.z?lo.z-p.z:p.z>hi.z?p.z-hi.z:0;
                return x*x+y*y+z*z;
            }
        }

        readonly Triangle[] faces;
        readonly Node[] tree;
        int count;
        public readonly Vector3[] points;
        public readonly int[] indices;
        public CharFitSurface(Vector3[] p,int[] t)
        {
            points=p;indices=t;faces=new Triangle[t.Length/3];tree=new Node[2*faces.Length];
            for(int i=0;i<faces.Length;i++)
            {
                Vector3 a=p[t[3*i]],b=p[t[3*i+1]],c=p[t[3*i+2]];
                Vector3 n=Vector3.Cross(b-a,c-a);
                float m=n.magnitude;
                faces[i]=new Triangle{a=a,b=b,c=c,n=m>0?n/m:Vector3.zero,area=.5f*m,centre=(a+b+c)/3,index=i,
                    lo=Vector3.Min(a,Vector3.Min(b,c)),hi=Vector3.Max(a,Vector3.Max(b,c))};
            }
            Split(0,faces.Length);
        }

        int Split(int l,int h)
        {
            int index=count++;
            ref var node=ref tree[index];
            var lo=faces[l].lo;var hi=faces[l].hi;
            for(int i=l;i<h;i++)
            {
                ref var f=ref faces[i];
                if(f.lo.x<lo.x)lo.x=f.lo.x;
                if(f.lo.y<lo.y)lo.y=f.lo.y;
                if(f.lo.z<lo.z)lo.z=f.lo.z;
                if(f.hi.x>hi.x)hi.x=f.hi.x;
                if(f.hi.y>hi.y)hi.y=f.hi.y;
                if(f.hi.z>hi.z)hi.z=f.hi.z;
            }
            node.lo=lo;node.hi=hi;node.start=l;node.end=h;
            if(h-l<=7)return index;
            var size=hi-lo;
            int k=size.x>size.y?0:1;
            if(size.z>size[k])k=2;
            float mid=(hi[k]+lo[k])*.5f;
            int cut=l;
            for(int j=l;j<h;j++)if((k==0?faces[j].centre.x:k==1?faces[j].centre.y:faces[j].centre.z)<mid)
            {
                var tmp=faces[cut];faces[cut++]=faces[j];faces[j]=tmp;
            }
            if(cut==l || cut==h)cut=(l+h)/2;
            node.left=Split(l,cut);node.right=Split(cut,h);
            return index;
        }

        static Vector3 Closest(in Triangle f,Vector3 p)
        {
            Vector3 ab=f.b-f.a,ac=f.c-f.a,ap=p-f.a;
            float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
            if(d1<=0 && d2<=0)return f.a;
            var bp=p-f.b;
            float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
            if(d3>=0 && d4<=d3)return f.b;
            float vc=d1*d4-d3*d2;
            if(vc<=0 && d1>=0 && d3<=0 && d1>d3)return f.a+ab*(d1/(d1-d3));
            var cp=p-f.c;
            float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
            if(d6>=0 && d5<=d6)return f.c;
            float vb=d5*d2-d1*d6;
            if(vb<=0 && d2>=0 && d6<=0 && d2>d6)return f.a+ac*(d2/(d2-d6));
            float va=d3*d6-d5*d4;
            if(va<=0 && d4>=d3 && d5>=d6 && d4-d3+d5-d6>0)
                return f.b+(f.c-f.b)*((d4-d3)/(d4-d3+d5-d6));
            return p-f.n*Vector3.Dot(ap,f.n);
        }

        void Query(int k,Vector3 p,ref float best,ref float dot,ref int face)
        {
            ref Node node=ref tree[k];
            if(node.left!=0)
            {
                float l=tree[node.left].Distance2(p),r=tree[node.right].Distance2(p);
                if(l<r){
                    if(l<=best)Query(node.left,p,ref best,ref dot,ref face);
                    if(r<=best)Query(node.right,p,ref best,ref dot,ref face);
                }else{
                    if(r<=best)Query(node.right,p,ref best,ref dot,ref face);
                    if(l<=best)Query(node.left,p,ref best,ref dot,ref face);
                }
                return;
            }
            for(int i=node.start;i<node.end;i++)
            {
                ref var f=ref faces[i];
                if(f.area==0)continue;
                var v=p-Closest(f,p);
                float d=v.sqrMagnitude;
                if(d>=best)continue;
                best=d;dot=Vector3.Dot(v,f.n);face=i;
            }
        }

        float Nearest(Vector3 p,out int face)
        {
            float best=float.PositiveInfinity,dot=0;face=0;
            Query(0,p,ref best,ref dot,ref face);
            // A point outside a surface's AABB is necessarily outside its
            // volume, even behind the plane of a turned-back open hem.
            return (dot<0 && tree[0].Distance2(p)==0?-1:1)*Mathf.Sqrt(best);
        }

        public float Distance(Vector3 p,out Vector3 normal)
        {
            float d=Nearest(p,out int face);
            normal=faces[face].n;
            return d;
        }
    }
}
