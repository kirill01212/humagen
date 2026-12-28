using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // Construct once, after the other shoulder channels. The animator
            // only has to follow the fitted socket, including on the return.
            IEnumerable<string> AddGirdleSlope(Mesh mesh, Vector3[] points, Vector3[] normals, Vector3[] moved, Vector3[] turned)
            {
                var skin = new bool[points.Length];
                foreach (int i in remap.Values) skin[i] = true;
                foreach (var pair in twins)
                    if (pair.x < skin.Length && pair.y < skin.Length) skin[pair.x] = skin[pair.y];
                var ring = field.Surface.throatNormal;
                var delta = new Vector3[2][];
                var rotation = new Vector3[2][];
                for (int side = 0; side < 2; side++)
                {
                    delta[side] = new Vector3[points.Length];
                    rotation[side] = new Vector3[points.Length];
                    IEnumerable<string> FitSide()
                    {
                        var slope = new Slope(rig, side, points, influences, skin, seam, triangles);
                        yield return "Shoulder patch";
                        foreach (var step in slope.Build(mesh, points, normals, ring, influences, moved, turned,
                            delta[side], rotation[side])) yield return step;
                    }

                    // Reject both channels on a failed solve, as in the immediate fit.
                    using var fit = FitSide().GetEnumerator();
                    while (true)
                    {
                        try { if (!fit.MoveNext()) break; }
                        catch (InvalidOperationException failure)
                        {
                            Debug.LogError($"Girdle slope rejected on side {side}: {failure.Message}");
                            yield break;
                        }
                        yield return fit.Current;
                    }
                }
                for (int side = 0; side < 2; side++)
                    mesh.AddBlendShapeFrame(side == 0 ? "Left girdle slope" : "Right girdle slope",
                        100, delta[side], rotation[side], null);
            }

            // Double precision for small, nearly folded triangles. The final
            // check repeats blend and skin operations with float channels.
            sealed class Slope
            {
                readonly struct V
                {
                    public readonly double x, y, z;
                    public V(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
                    public V(Vector3 p) : this(p.x, p.y, p.z) {}
                    public Vector3 Float => new Vector3((float)x, (float)y, (float)z);
                    public static V operator +(V a, V b) => new V(a.x+b.x, a.y+b.y, a.z+b.z);
                    public static V operator -(V a, V b) => new V(a.x-b.x, a.y-b.y, a.z-b.z);
                    public static V operator *(V a, double t) => new V(a.x*t, a.y*t, a.z*t);
                    public static V operator /(V a, double t) => a*(1/t);
                    public double Dot(V b) => x*b.x + y*b.y + z*b.z;
                    public V Cross(V b) => new V(y*b.z-z*b.y, z*b.x-x*b.z, x*b.y-y*b.x);
                    public double Length => Math.Sqrt(Dot(this));
                    public V Unit => this/Math.Max(Length,1e-30);
                    public V Abs => new V(Math.Abs(x), Math.Abs(y), Math.Abs(z));
                    static double Spacing(double a) => a == 0 ? 0 : Math.Pow(2, Math.Floor(Math.Log(Math.Abs(a),2))-23);
                    public V Ulp => new V(Spacing(x),Spacing(y),Spacing(z));
                }

                readonly struct Map
                {
                    readonly V a,b,c;
                    Map(V a, V b, V c) { this.a=a; this.b=b; this.c=c; }
                    public Map(Matrix4x4 m) : this(new V(m.GetColumn(0)),new V(m.GetColumn(1)),new V(m.GetColumn(2))) {}
                    public V Apply(V p) => a*p.x + b*p.y + c*p.z;
                    public V Transpose(V p) => new V(a.Dot(p), b.Dot(p), c.Dot(p));
                    public Map Abs => new Map(a.Abs,b.Abs,c.Abs);
                    public Map Inverse
                    {
                        get
                        {
                            double det=a.Dot(b.Cross(c));
                            if (Math.Abs(det)<1e-12) throw new InvalidOperationException("Singular skin matrix");
                            var t=new Map(b.Cross(c)/det,c.Cross(a)/det,a.Cross(b)/det);
                            return new Map(t.Transpose(new V(1,0,0)),t.Transpose(new V(0,1,0)),t.Transpose(new V(0,0,1)));
                        }
                    }
                }

                readonly struct Face
                {
                    public readonly int a,b,c;
                    public Face(int a,int b,int c) { this.a=a; this.b=b; this.c=c; }
                    public int this[int j] => j==0 ? a : j==1 ? b : c;
                    public V Area(V[] p) => (p[b]-p[a]).Cross(p[c]-p[a]);
                    public V Sum(V[] n) => n[a]+n[b]+n[c];
                }

                readonly BodyRig rig;
                readonly int side,sign,bone;
                readonly int[] source,weld,index;
                readonly bool[] turn,drivers;
                readonly V[] direction;
                readonly List<Face> faces=new List<Face>();
                readonly List<int> affected=new List<int>(), zone=new List<int>();
                readonly List<int>[] incident, weldedFaces;
                readonly double[] upper,target;
                readonly Pose[] poses;
                readonly V[] normalChange;
                readonly List<Row> rows=new List<Row>();
                double[][] metric;

                // Weld coincident UV copies, keeping the original corners for
                // the three separate normal tests. Include complete one-rings.
                public Slope(BodyRig rig,int side,Vector3[] p,BoneWeight[] weights,bool[] skin,int seam,List<int> triangles)
                {
                    this.rig=rig; this.side=side;
                    sign=side==0?-1:1; bone=5+3*side;
                    float span=rig.Bind[8].x, height=rig.Dims.Height;
                    float limit=Mathf.Min(.055f,.08f*(rig.Bind[bone+1]-rig.Bind[bone]).magnitude);
                    var ids=new Dictionary<Vector3Int,int>();
                    int n=p.Length;
                    var merge=new int[n];
                    var safe=new bool[n]; var locked=new bool[n]; var anchor=new bool[n];
                    for (int i=0;i<n;i++)
                    {
                        Vector3 q=p[i];
                        var key=new Vector3Int((int)Math.Round(q.x*1e6),(int)Math.Round(q.y*1e6),(int)Math.Round(q.z*1e6));
                        if (!ids.TryGetValue(key,out int k)) ids.Add(key,k=ids.Count);
                        merge[i]=k;
                        var w=weights[i];
                        float head=Weight(w,4),arm=ArmShare(w);
                        safe[k]|=!skin[i] || i<seam || head>0 || head+Weight(w,3)>=.95f ||
                            arm>Weight(w,bone);
                        float u=sign*q.x/span, y=(q.y-rig.ShoulderY)/height;
                        locked[k]|=u<=.25f || q.z>=-.005f || y<=-.03f || arm>=.95f || sign*q.x-span>=limit;
                        anchor[k]|=arm<=.50f && u<=.85f && Smooth(-.005f,-.030f,q.z)*Smooth(-.030f,.012f,y)>=.95f;
                    }
                    var free=new bool[n];
                    for (int k=0;k<ids.Count;k++) free[k]=!safe[k]&&!locked[k];
                    bool[] Extend(bool[] mask)
                    {
                        var extended=new bool[n];
                        for (int t=0;t<triangles.Count;t+=3)
                        {
                            int a=merge[triangles[t]], b=merge[triangles[t+1]], c=merge[triangles[t+2]];
                            if (mask[a]||mask[b]||mask[c]) extended[a]=extended[b]=extended[c]=true;
                        }
                        return extended;
                    }
                    var touch=Extend(free);
                    var ring=Extend(touch);
                    var local=new Dictionary<int,int>();
                    var vertices=new List<int>();
                    int Corner(int i)
                    {
                        if (local.TryGetValue(i,out int j)) return j;
                        local.Add(i,j=vertices.Count); vertices.Add(i); return j;
                    }
                    for (int t=0;t<triangles.Count;t+=3)
                    {
                        int a=triangles[t], b=triangles[t+1], c=triangles[t+2];
                        int i=merge[a],j=merge[b],k=merge[c];
                        if (!ring[i]&&!ring[j]&&!ring[k]) continue;
                        if (touch[i]||touch[j]||touch[k]) zone.Add(faces.Count);
                        if (free[i]||free[j]||free[k]) affected.Add(faces.Count);
                        faces.Add(new Face(Corner(a),Corner(b),Corner(c)));
                    }
                    source=vertices.ToArray();
                    int count=source.Length;
                    weld=new int[count]; index=new int[count]; turn=new bool[count]; direction=new V[count];
                    var vars=new Dictionary<int,int>(); var merged=new Dictionary<int,int>();
                    for (int i=0;i<count;i++)
                    {
                        int raw=source[i],k=merge[raw];
                        if (!merged.TryGetValue(k,out int id)) merged.Add(k,id=merged.Count);
                        weld[i]=id;
                        turn[i]=touch[k]&&!safe[k];
                        index[i]=-1;
                        if (!free[k]) continue;
                        if (!vars.TryGetValue(k,out int v)) vars.Add(k,v=vars.Count);
                        index[i]=v;
                        float arm=ArmShare(weights[raw]);
                        var lift=Unrotate(0,1,1-.78f*arm,.975f*arm);
                        direction[i]=new V(sign*lift.x,lift.y,-.32)*(.011*height);
                    }
                    incident=Lists(count); weldedFaces=Lists(merged.Count);
                    for (int t=0;t<faces.Count;t++)
                        for (int j=0;j<3;j++)
                        {
                            int i=faces[t][j];
                            incident[i].Add(t); weldedFaces[weld[i]].Add(t);
                        }
                    drivers=new bool[vars.Count]; upper=new double[vars.Count]; target=new double[vars.Count];
                    for (int i=0;i<count;i++)
                    {
                        int v=index[i];
                        if (v<0) continue;
                        drivers[v]=anchor[merge[source[i]]];
                        double u=sign*(double)p[source[i]].x/span;
                        upper[v]=drivers[v]?Math.Min(1,Math.Max(0,(u-.25)/.5)):1;
                        if (drivers[v]) target[v]=upper[v];
                    }
                    normalChange=new V[count];
                    poses=new[]{new Pose(count,merged.Count,faces.Count),new Pose(count,merged.Count,faces.Count)};
                }

                static float Weight(BoneWeight w,int k) => (w.boneIndex0==k?w.weight0:0)+(w.boneIndex1==k?w.weight1:0);
                static List<int>[] Lists(int n)
                {
                    var a=new List<int>[n];
                    for (int i=0;i<n;i++) a[i]=new List<int>();
                    return a;
                }

                sealed class Pose
                {
                    public float weight;
                    public readonly Vector3[] point,normal,offset;
                    public readonly Matrix4x4[] skin;
                    public readonly Map[] map,back;
                    public readonly V[] initial,initialN,displacement,p,n,area,baseArea,sum,unit,merged,baseUnit;
                    public readonly double[] errorP,errorN,errorArea,errorSum;
                    public Pose(int m,int w,int t)
                    {
                        point=new Vector3[m]; normal=new Vector3[m]; offset=new Vector3[m];
                        skin=new Matrix4x4[m]; map=new Map[m]; back=new Map[m];
                        initial=new V[m]; initialN=new V[m]; displacement=new V[m];
                        p=new V[m]; n=new V[m]; sum=new V[m]; unit=new V[m];
                        area=new V[t]; baseArea=new V[t]; merged=new V[w]; baseUnit=new V[w];
                        errorP=new double[m]; errorN=new double[m]; errorArea=new double[t]; errorSum=new double[m];
                    }
                }

                void Reference(Pose r,bool edge,Mesh mesh,Vector3[] points,Vector3[] normals,
                    Vector3[] ring,BoneWeight[] weights,Vector3[] moved,Vector3[] turned)
                {
                    var b=rig.Bind;
                    float h=rig.Dims.Height,g=rig.ArmGirth,length=b[bone].y-b[bone+1].y;
                    var axis=b[bone+1]-b[bone];
                    float lift=158*Mathf.Deg2Rad;
                    var dir=new Vector3(sign*Mathf.Sin(lift),-Mathf.Cos(lift),.02f).normalized;
                    if (edge)
                    {
                        // One medial arm radius of lateral clearance at the elbow,
                        // using the length and radius of ConfigureShoulder.
                        float x=.050f*g/length;
                        dir=new Vector3(sign*x,Mathf.Sqrt(1-x*x-.42f*.42f),.42f);
                    }
                    var raw=Quaternion.AngleAxis(-sign*20,dir)*Quaternion.FromToRotation(axis.normalized,dir);
                    if (!edge)
                    {
                        // FitOutfit clearance for the overhead studio pose.
                        float bulk=Smooth(.968f,1.025f,g);
                        float clearance=Mathf.Lerp(.044f,.109f,bulk)*(1-.57f*Smooth(1.04f,1.18f,g));
                        raw=Quaternion.AngleAxis(sign*clearance*Mathf.Rad2Deg,Vector3.forward)*raw;
                    }
                    var spread=Quaternion.Euler(0,0,sign*90);
                    var aligned=Quaternion.FromToRotation(spread*axis,raw*axis)*spread;
                    var q=Quaternion.Slerp(raw,aligned,Mathf.Max(.72f,.83f*Smooth(60,117,Vector3.Angle(raw*axis,Vector3.down)))).normalized;
                    var arm=(q*axis).normalized;
                    var fore=raw*Quaternion.AngleAxis(-10,Vector3.Cross(Vector3.forward,axis.normalized));
                    float flex=Vector3.Angle(arm,fore*(b[bone+2]-b[bone+1]));
                    float reach=Smooth(65,133,Vector3.Angle(arm,Vector3.down))*(1-.65f*Smooth(.22f,.95f,arm.z));
                    var socket=b[bone]+new Vector3(-sign*.005f*h*reach,edge?.027f*h:BodySurface.ShoulderLift(rig)*reach,0);
                    float rest=b[bone].y-b[2].y;
                    float slide=(rest+(edge?.027f*h:BodySurface.ShoulderLift(rig)*reach)-rest)/h;
                    // Both arms are above the flank. The near-contact factor is zero.
                    var signal=ArmCorrectives.EvaluateShoulder(side,arm,flex,socket.x,slide,slide,h,g,0,length);
                    r.weight=signal.GirdleSlope/100;
                    var turnMatrix=Matrix4x4.Rotate(q)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-sign*90));
                    var translation=socket-turnMatrix.MultiplyVector(b[bone]);
                    for (int i=0;i<source.Length;i++)
                    {
                        int k=source[i];
                        r.point[i]=points[k]; r.normal[i]=k<ring.Length?ring[k]:normals[k];
                        float w=Weight(weights[k],bone);
                        var m=Matrix4x4.identity;
                        for (int a=0;a<3;a++) for (int j=0;j<3;j++)
                            m[a,j]=turnMatrix[a,j]*w+(a==j?1-w:0);
                        r.skin[i]=m; r.offset[i]=translation*w;
                        r.map[i]=new Map(m);
                        if (turn[i]) r.back[i]=r.map[i].Inverse;
                    }
                    // Read the actual frames in mesh order. Elbow, wrist and
                    // hand correctives have no support in the shoulder patch.
                    for (int i=0;i<mesh.blendShapeCount;i++)
                    {
                        string name=mesh.GetBlendShapeName(i);
                        float strength=0;
                        for (int k=0;k<ArmCorrectives.ShoulderChannels;k++)
                            if (name==ArmCorrectives.ChannelName(side,k)) { strength=signal.Get(k); break; }
                        if (strength==0) continue;
                        mesh.GetBlendShapeFrameVertices(i,0,moved,turned,null);
                        float amount=strength/100;
                        for (int j=0;j<source.Length;j++)
                        {
                            r.point[j]+=moved[source[j]]*amount;
                            r.normal[j]+=turned[source[j]]*amount;
                        }
                    }
                    for (int i=0;i<source.Length;i++)
                    {
                        r.initial[i]=r.p[i]=new V(r.skin[i].MultiplyVector(r.point[i])+r.offset[i]);
                        r.initialN[i]=r.n[i]=new V(r.skin[i].MultiplyVector(r.normal[i]));
                        r.displacement[i]=r.map[i].Apply(direction[i])*r.weight;
                    }
                    Areas(r);
                    Array.Copy(r.area,r.baseArea,faces.Count);
                    for (int i=0;i<r.merged.Length;i++) r.baseUnit[i]=r.merged[i].Unit;
                }

                void Areas(Pose r)
                {
                    Array.Clear(r.sum,0,r.sum.Length);
                    Array.Clear(r.merged,0,r.merged.Length);
                    for (int t=0;t<faces.Count;t++)
                    {
                        var f=faces[t];
                        var a=r.area[t]=f.Area(r.p);
                        for (int j=0;j<3;j++)
                        {
                            int i=f[j];
                            r.sum[i]+=a; r.merged[weld[i]]+=a;
                        }
                    }
                    for (int i=0;i<source.Length;i++) r.unit[i]=r.sum[i].Unit;
                }

                // Minimal rotation from the welded area normal a to b and
                // the transpose of its derivative with respect to b.
                static V Carry(V n,V a,V b)
                {
                    // An unchanged normal must give exactly the identity. Even
                    // a.Unit.Dot(a.Unit) can differ from one by a rounding bit.
                    if (a.x==b.x && a.y==b.y && a.z==b.z) return n;
                    double c=a.Dot(b);
                    if (c<=-1+1e-12) throw new InvalidOperationException("Antipodal area normals");
                    var k=a.Cross(b);
                    return n*c+k.Cross(n)+k*(k.Dot(n)/(1+c));
                }
                static V CarryGradient(V n,V a,V b,V derivative)
                {
                    var k=a.Cross(b);
                    double l=1+a.Dot(b), u=k.Dot(n)/l, v=k.Dot(derivative)/l;
                    return a*(n.Dot(derivative)-u*v)+(n.Cross(derivative)+derivative*u+n*v).Cross(a);
                }
                static V UnitGradient(V p,V d)
                {
                    var u=p.Unit;
                    return (d-u*u.Dot(d))/Math.Max(p.Length,1e-30);
                }

                // Only the full-elevation boundary defines the bind normal
                // delta. Both sets of constraints see this very same delta.
                void Evaluate(double[] x,bool rounded)
                {
                    var reference=poses[1];
                    for (int i=0;i<source.Length;i++)
                    {
                        double a=index[i]<0?0:x[index[i]];
                        reference.p[i]=reference.initial[i]+reference.displacement[i]*a;
                    }
                    Areas(reference);
                    for (int i=0;i<source.Length;i++)
                    {
                        if (!turn[i]) continue;
                        int k=weld[i];
                        var n=reference.initialN[i];
                        var change=Carry(n,reference.baseUnit[k],reference.merged[k].Unit)-n;
                        normalChange[i]=reference.back[i].Apply(change)/reference.weight;
                    }
                    foreach (var r in poses)
                    {
                        for (int i=0;i<source.Length;i++)
                        {
                            double a=index[i]<0?0:x[index[i]];
                            if (rounded)
                            {
                                var p=r.point[i]+(direction[i]*a).Float*r.weight;
                                var n=r.normal[i]+normalChange[i].Float*r.weight;
                                r.p[i]=new V(r.skin[i].MultiplyVector(p)+r.offset[i]);
                                r.n[i]=new V(r.skin[i].MultiplyVector(n));
                            }
                            else
                            {
                                r.p[i]=r.initial[i]+r.displacement[i]*a;
                                r.n[i]=r.initialN[i]+r.map[i].Apply(normalChange[i])*r.weight;
                            }
                        }
                        Areas(r);
                    }
                }

                enum Test { Area, Carried, UnitSum, RawSum }
                sealed class Row
                {
                    public readonly Pose pose;
                    public readonly int face;
                    public readonly Test test;
                    public readonly double bound;
                    public double reserve, rhs;
                    public readonly double[] gradient;
                    public readonly List<int> support=new List<int>();
                    public Row(int n,Pose pose=null,int face=-1,Test test=Test.Area,double bound=.5)
                    {
                        this.pose=pose; this.face=face; this.test=test; this.bound=bound;
                        gradient=new double[n];
                    }
                    public void Clear()
                    {
                        foreach (int i in support) gradient[i]=0;
                        support.Clear();
                    }
                    public void Add(int v,double value)
                    {
                        if (v<0 || value==0) return;
                        if (gradient[v]==0 && !support.Contains(v)) support.Add(v);
                        gradient[v]+=value;
                    }
                    public double Dot(double[] x)
                    {
                        double d=0;
                        foreach (int i in support) d+=gradient[i]*x[i];
                        return d;
                    }
                }

                static V[] Normals(Pose r,Test test) => test==Test.Carried?r.n:test==Test.UnitSum?r.unit:r.sum;
                double AngleCos(Pose r,int t,Test test)
                {
                    V n=test==Test.Area?r.baseArea[t]:faces[t].Sum(Normals(r,test));
                    return r.area[t].Unit.Dot(n.Unit);
                }

                void AddConstraints()
                {
                    int n=target.Length;
                    for (int i=0;i<n;i++)
                    {
                        var lo=new Row(n); var hi=new Row(n);
                        lo.Add(i,1); hi.Add(i,-1);
                        lo.rhs=-target[i]; hi.rhs=target[i]-upper[i];
                        rows.Add(lo); rows.Add(hi);
                    }
                    foreach (var r in poses)
                    {
                        foreach (int t in affected) rows.Add(new Row(n,r,t));
                        foreach (int t in zone)
                            for (Test method=Test.Carried;method<=Test.RawSum;method++)
                            {
                                double c=AngleCos(r,t,method);
                                if (c<=.5) rows.Add(new Row(n,r,t,method,c));
                            }
                    }
                }

                void AreaGradient(Row row,Pose r,int t,V d)
                {
                    var f=faces[t];
                    var p=r.p;
                    for (int j=0;j<3;j++)
                    {
                        int i=f[j];
                        if (index[i]<0) continue;
                        var e=p[f[(j+1)%3]]-p[f[(j+2)%3]];
                        row.Add(index[i],d.Dot(r.displacement[i].Cross(e)));
                    }
                }

                // Reverse differentiation touches only the corner one-rings.
                double Linearize(Row row,double[] displacement)
                {
                    row.Clear();
                    var r=row.pose;
                    int t=row.face;
                    var f=faces[t]; var area=r.area[t];
                    double slack;
                    if (row.test==Test.Area)
                    {
                        // Unnormalised cone, scaled by the original area.
                        var a=r.baseArea[t];
                        double bound=row.bound+row.reserve;
                        slack=(area.Dot(a.Unit)-bound*area.Length)/a.Length;
                        AreaGradient(row,r,t,(a.Unit-area.Unit*bound)/a.Length);
                    }
                    else
                    {
                        var n=f.Sum(Normals(r,row.test));
                        slack=area.Unit.Dot(n.Unit)-row.bound-row.reserve;
                        AreaGradient(row,r,t,UnitGradient(area,n.Unit));
                        var d=UnitGradient(n,area.Unit);
                        for (int j=0;j<3;j++)
                        {
                            int i=f[j];
                            if (row.test==Test.Carried)
                            {
                                if (!turn[i]) continue;
                                var refPose=poses[1]; int k=weld[i];
                                var v=refPose.back[i].Transpose(r.map[i].Transpose(d))*(r.weight/refPose.weight);
                                var b=refPose.merged[k];
                                var g=UnitGradient(b,CarryGradient(refPose.initialN[i],refPose.baseUnit[k],b.Unit,v));
                                foreach (int id in weldedFaces[k]) AreaGradient(row,refPose,id,g);
                            }
                            else
                            {
                                var v=row.test==Test.UnitSum?UnitGradient(r.sum[i],d):d;
                                foreach (int id in incident[i]) AreaGradient(row,r,id,v);
                            }
                        }
                    }
                    row.rhs=row.Dot(displacement)-slack;
                    return slack;
                }

                // At zero slack, if every permitted coordinate change can
                // only decrease the linearized constraint, each contributing
                // bound is an equality for this step. Use independent axes
                // in the Gram matrix and keep checking the original rows.
                void ImpliedBounds(Row row,double[] x,List<Row> equalities)
                {
                    foreach (int i in row.support)
                    {
                        double g=row.gradient[i];
                        if ((g<0 && x[i]!=0) || (g>0 && x[i]!=upper[i])) return;
                    }
                    foreach (int i in row.support)
                    {
                        if (row.gradient[i]==0) continue;
                        // AddConstraints stores the lower/upper pairs first.
                        var bound=rows[2*i+(x[i]==0?0:1)];
                        if (!equalities.Contains(bound)) equalities.Add(bound);
                    }
                }

                // Budget only the rounding of the final channel, blend and
                // three-term dot products. The test itself uses no tolerance.
                static double Error(Map map,V source,V delta,double w,V result)
                {
                    if (delta.Dot(delta)==0) return 0;
                    var shape=source+delta*w; var m=map.Abs;
                    var e=m.Apply(shape.Ulp+delta.Ulp*w+(delta*w).Ulp);
                    return (e+m.Apply(shape.Abs).Ulp*3+result.Ulp).Length;
                }
                void Reserve(double[] x)
                {
                    foreach (var r in poses)
                    {
                        for (int i=0;i<source.Length;i++)
                        {
                            double a=index[i]<0?0:x[index[i]];
                            r.errorP[i]=Error(r.map[i],new V(r.point[i]),direction[i]*a,r.weight,r.p[i]);
                            r.errorN[i]=Error(r.map[i],new V(r.normal[i]),normalChange[i],r.weight,r.n[i]);
                            r.errorSum[i]=0;
                        }
                        for (int t=0;t<faces.Count;t++)
                        {
                            var f=faces[t]; double e=0;
                            for (int j=0;j<3;j++)
                                e+=r.errorP[f[j]]*(r.p[f[(j+1)%3]]-r.p[f[(j+2)%3]]).Length;
                            r.errorArea[t]=e;
                            for (int j=0;j<3;j++) r.errorSum[f[j]]+=e;
                        }
                    }
                    foreach (var row in rows)
                    {
                        var r=row.pose;
                        if (r==null) continue;
                        int t=row.face; var f=faces[t];
                        double margin=r.errorArea[t]/r.area[t].Length;
                        if (row.test!=Test.Area)
                        {
                            double e=0;
                            for (int j=0;j<3;j++)
                            {
                                int i=f[j];
                                e+=row.test==Test.Carried?r.errorN[i]:row.test==Test.RawSum?r.errorSum[i]:
                                    r.errorSum[i]/Math.Max(r.sum[i].Length,1e-30);
                            }
                            margin+=e/Math.Max(f.Sum(Normals(r,row.test)).Length,1e-30);
                        }
                        if (AngleCos(r,t,row.test)-row.bound<margin) row.reserve=margin;
                    }
                }

                static double[][] Square(int n)
                {
                    var m=new double[n][];
                    for (int i=0;i<n;i++) m[i]=new double[n];
                    return m;
                }

                // Cholesky of the Dirichlet metric, reused by all SQP steps.
                static void Factor(double[][] m)
                {
                    for (int i=0;i<m.Length;i++)
                        for (int j=0;j<=i;j++)
                        {
                            double v=m[i][j];
                            for (int k=0;k<j;k++) v-=m[i][k]*m[j][k];
                            if (i==j && !(v>0)) throw new InvalidOperationException("Dependent active constraints");
                            m[i][j]=i==j?Math.Sqrt(v):v/m[j][j];
                        }
                }
                static void Substitute(double[][] m,double[] b)
                {
                    for (int i=0;i<m.Length;i++)
                    {
                        var r=m[i];
                        for (int j=0;j<i;j++) b[i]-=r[j]*b[j];
                        b[i]/=r[i];
                    }
                    for (int i=m.Length-1;i>=0;i--)
                    {
                        b[i]/=m[i][i];
                        for (int j=0;j<i;j++) b[j]-=m[i][j]*b[i];
                    }
                }
                void Graph(Vector3[] points)
                {
                    int n=target.Length;
                    metric=Square(n);
                    foreach (int t in affected)
                    {
                        var f=faces[t];
                        for (int k=0;k<3;k++)
                        {
                            int i=f[k], j=f[(k+1)%3], a=index[i], b=index[j];
                            if (a==b) continue;
                            var d=new V(points[source[i]])-new V(points[source[j]]);
                            double l2=d.Dot(d);
                            foreach (var r in poses)
                            {
                                var e=r.initial[i]-r.initial[j];
                                l2=Math.Min(l2,e.Dot(e));
                            }
                            double weight=1/Math.Max(.0005*.0005,l2);
                            if (a>=0) metric[a][a]+=weight;
                            if (b>=0) metric[b][b]+=weight;
                            if (a>=0 && b>=0) { metric[a][b]-=weight; metric[b][a]-=weight; }
                        }
                    }
                    var relaxed=new List<int>();
                    for (int i=0;i<n;i++) if (!drivers[i]) relaxed.Add(i);
                    var laplace=Square(relaxed.Count);
                    var rhs=new double[relaxed.Count];
                    for (int i=0;i<relaxed.Count;i++)
                    {
                        var row=metric[relaxed[i]];
                        for (int j=0;j<n;j++) rhs[i]-=row[j]*target[j];
                        for (int j=0;j<relaxed.Count;j++) laplace[i][j]=row[relaxed[j]];
                    }
                    Factor(laplace); Substitute(laplace,rhs);
                    for (int i=0;i<relaxed.Count;i++) target[relaxed[i]]=rhs[i];
                    Factor(metric);
                }

                // Project the target onto all linearized constraints in the
                // graph metric. Only active rows enter the dense dual system.
                IEnumerable<string> Project(double[] y,List<Row> equalities)
                {
                    var active=new List<Row>();
                    var basis=new List<double[]>();
                    var multipliers=new List<double>();
                    int n=target.Length;
                    for (int iteration=0;iteration<2*n;iteration++)
                    {
                        if ((iteration&7)==0) yield return "Shoulder projection";
                        Row next=null;
                        if (iteration<equalities.Count) next=equalities[iteration];
                        else
                        {
                            double worst=1e-10;
                            foreach (var row in rows)
                            {
                                double gap=row.rhs-row.Dot(y);
                                if (gap>worst) { next=row; worst=gap; }
                            }
                        }
                        if (next==null) yield break;
                        if (active.Contains(next)) break;
                        var v=(double[])next.gradient.Clone();
                        Substitute(metric,v);
                        basis.Add(v); active.Add(next); multipliers.Add(0);
                        if (active.Count<equalities.Count) continue;
                        while (active.Count!=0)
                        {
                            int count=active.Count;
                            var gram=Square(count); var lambda=new double[count];
                            for (int i=0;i<count;i++)
                            {
                                lambda[i]=active[i].rhs;
                                for (int j=0;j<=i;j++) gram[i][j]=active[i].Dot(basis[j]);
                            }
                            Factor(gram); Substitute(gram,lambda);
                            int drop=-1; double step=1;
                            // Equality multipliers can have either sign.
                            for (int i=equalities.Count;i<count;i++)
                            {
                                if (lambda[i]>=0) continue;
                                double t=multipliers[i]/(multipliers[i]-lambda[i]);
                                if (t<=step) { step=t; drop=i; }
                            }
                            for (int i=0;i<count;i++) multipliers[i]+=step*(lambda[i]-multipliers[i]);
                            if (drop<0) break;
                            active.RemoveAt(drop); basis.RemoveAt(drop); multipliers.RemoveAt(drop);
                        }
                        Array.Clear(y,0,n);
                        for (int i=0;i<active.Count;i++)
                            for (int j=0;j<n;j++) y[j]+=multipliers[i]*basis[i][j];
                        // Represent the exact box face even after cancellation
                        // in the dual sum. Bound rows have a single +/-1 entry.
                        foreach (var bound in equalities)
                        {
                            int j=bound.support[0];
                            y[j]=bound.gradient[j]*bound.rhs;
                        }
                    }
                    throw new InvalidOperationException("Projection did not converge");
                }

                IEnumerable<string> Solve(double[] x)
                {
                    var d=new double[x.Length];
                    var equalities=new List<Row>();
                    for (int step=0;step<100;step++)
                    {
                        Evaluate(x,false);
                        equalities.Clear();
                        for (int i=0;i<x.Length;i++) d[i]=x[i]-target[i];
                        int count=0;
                        foreach (var row in rows)
                        {
                            if ((count++&127)==0) yield return "Shoulder constraints";
                            if (row.pose!=null && Linearize(row,d)==0) ImpliedBounds(row,x,equalities);
                        }
                        var y=new double[x.Length];
                        foreach (var stage in Project(y,equalities)) yield return stage;
                        double change=0;
                        for (int i=0;i<x.Length;i++)
                        {
                            double q=Math.Min(upper[i],Math.Max(0,target[i]+y[i]));
                            change=Math.Max(change,Math.Abs(x[i]-q)); x[i]=q;
                        }
                        if (change<1e-8) yield break;
                    }
                    throw new InvalidOperationException("Shoulder constraints did not converge");
                }

                bool Valid(double[] x,bool rounded)
                {
                    Evaluate(x,rounded);
                    for (int i=0;i<x.Length;i++) if (!(x[i]>=0 && x[i]<=upper[i])) return false;
                    foreach (var row in rows)
                    {
                        if (row.pose==null) continue;
                        if (!(AngleCos(row.pose,row.face,row.test)>=row.bound)) return false;
                    }
                    foreach (var r in poses)
                        foreach (int t in affected)
                            if (!(r.area[t].Length>0)) return false;
                    return true;
                }

                public IEnumerable<string> Build(Mesh mesh,Vector3[] p,Vector3[] n,Vector3[] ring,BoneWeight[] w,
                    Vector3[] moved,Vector3[] turned,Vector3[] dp,Vector3[] dn)
                {
                    if (target.Length==0) yield break;
                    Reference(poses[0],false,mesh,p,n,ring,w,moved,turned);
                    yield return "Shoulder reference";
                    Reference(poses[1],true,mesh,p,n,ring,w,moved,turned);
                    yield return "Shoulder reference";
                    Graph(p);
                    yield return "Shoulder graph";
                    AddConstraints();
                    yield return "Shoulder constraints";
                    var x=target;
                    if (!Valid(x,false) || !Valid(x,true))
                    {
                        x=new double[target.Length];
                        foreach (var step in Solve(x)) yield return step;
                        if (!Valid(x,false) || !Valid(x,true))
                        {
                            Evaluate(x,false);
                            Reserve(x);
                            yield return "Shoulder reserve";
                            x=new double[target.Length];
                            foreach (var step in Solve(x)) yield return step;
                        }
                    }
                    if (!Valid(x,false) || !Valid(x,true))
                        throw new InvalidOperationException("Invalid final field or rounded skin");
                    bool any=false;
                    for (int i=0;i<source.Length;i++)
                    {
                        int k=source[i];
                        if (index[i]>=0) dp[k]=(direction[i]*x[index[i]]).Float;
                        if (turn[i]) dn[k]=normalChange[i].Float;
                        any|=dp[k].sqrMagnitude>0;
                    }
                    if (!any) throw new InvalidOperationException("Empty shoulder field");
                }
            }
        }
    }
}
