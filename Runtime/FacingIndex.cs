using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class ClothMembrane
    {
        // A jacket is assembled from the backing outwards. Index a panel only
        // after its last move, so a flap sees the pocket below it in this pose.
        Face[] facingOrder;
        int indexed;
        readonly Dictionary<(int,int,int),List<Face>> panels = new();
        readonly Stack<List<Face>> recycled = new();

        void BeginFacings()
        {
            if (facingOrder == null)
            {
                facingOrder = faces.ToArray();
                Array.Sort(facingOrder, (a,b) => a.a.CompareTo(b.a));
            }
            indexed = 0;
            foreach (var bucket in panels.Values)
            {
                bucket.Clear();
                recycled.Push(bucket);
            }
            panels.Clear();
        }

        static int Bin(float coordinate) => Mathf.FloorToInt(coordinate * 20);

        void IndexBelow(Vector3[] posed, int first)
        {
            // StandOff accepts offsets between -3 and 25 mm along a unit
            // normal. Pad all three axes, including a margin for roundoff.
            const float pad = .0251f;
            while (indexed < facingOrder.Length && facingOrder[indexed].a < first)
            {
                var face = facingOrder[indexed++];
                var a = posed[start+2*face.a];
                var b = posed[start+2*face.b];
                var c = posed[start+2*face.c];
                var lo = Vector3.Min(a,Vector3.Min(b,c));
                var hi = Vector3.Max(a,Vector3.Max(b,c));
                int maxX=Bin(hi.x+pad), maxY=Bin(hi.y+pad), maxZ=Bin(hi.z+pad);
                for (int x=Bin(lo.x-pad);x<=maxX;x++)
                for (int y=Bin(lo.y-pad);y<=maxY;y++)
                for (int z=Bin(lo.z-pad);z<=maxZ;z++)
                {
                    var key = (x,y,z);
                    if (!panels.TryGetValue(key,out var bucket))
                        panels[key] = bucket = recycled.Count>0 ? recycled.Pop() : new List<Face>();
                    bucket.Add(face);
                }
            }
        }

        float CoatOffset(Vector3[] posed, int id, Vector3 n)
        {
            var p = posed[start+2*id+1];
            float rise = -.003f;
            if (!panels.TryGetValue((Bin(p.x),Bin(p.y),Bin(p.z)), out var candidates)) return rise;
            var origin = rest[id];
            foreach (var f in candidates)
            {
                var corner = rest[f.a];
                if (origin.y<=.65f*height && origin.x*corner.x<=0) continue;
                if ((origin-corner).sqrMagnitude>=.0256f) continue;
                var a = posed[start+2*f.a]-p;
                if (a.sqrMagnitude>.0064f) continue;
                var b = posed[start+2*f.b]-p;
                var c = posed[start+2*f.c]-p;
                var normal = Vector3.Cross(b-a,c-a);
                float den = Vector3.Dot(normal,n);
                if (Mathf.Abs(den)<=1e-10f) continue;
                float h = Vector3.Dot(a,normal)/den;
                if (h<rise || h>.025f) continue;
                if (Vector3.Dot(Vector3.Cross(a,b),n)*den>=0 && Vector3.Dot(Vector3.Cross(b,c),n)*den>=0
                    && Vector3.Dot(Vector3.Cross(c,a),n)*den>=0) rise=h;
            }
            return rise;
        }
    }
}
