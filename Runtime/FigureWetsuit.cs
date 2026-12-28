using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // Dynamic cut. Do not substitute the old, compressed shirt grid,
            // run FitBudget or load a prebaked crew kit for this garment.
            [Garments]
            static IEnumerable<GarmentDef> DiveKit()
            {
                yield return new GarmentDef("dive-full",Slot.Suit,1,PapaNov.Humagen.Fit.Tight,.0014f,.0028f,
                    t=>t.Wetsuit(),new Coverage(Region.Trunk),
                    new Coverage(Region.ArmL,BodyField.T(Region.ArmL,.925f)),
                    new Coverage(Region.ArmR,BodyField.T(Region.ArmR,.925f)),
                    new Coverage(Region.LegL,BodyField.T(Region.LegL,.153f)),
                    new Coverage(Region.LegR,BodyField.T(Region.LegR,.153f)),
                    new Coverage(Region.Neck,0,BodyField.T(Region.Neck,1.501f))){
                    parts=GarmentParts.Long};
            }

            // The chart stays fixed through animation. X follows torso scale,
            // Y is station height, Z front/back, W distance along the sleeve.
            Vector4 DiveChart(Vector3 p)
            {
                float y=rig.PatternY(p.y);
                float reach=(Mathf.Abs(p.x)-rig.Bind[8].x)/rig.ArmScale;
                float scale=Mathf.Lerp(rig.HipScale,rig.Dims.Waist/.84f,Smooth(.91f,1.08f,y));
                scale=Mathf.Lerp(scale,rig.Dims.Chest,Smooth(1.10f,1.33f,y));
                // Keep the neckline off a high deltoid in the spread pose.
                y=Mathf.Lerp(y,Mathf.Min(y,1.437f),Smooth(.071f,.130f,Mathf.Abs(p.x)/rig.Dims.NeckWidth));
                return new Vector4(p.x/scale,y,p.z,reach);
            }

            static float DiveMargin(Vector4 q)=>
                Mathf.Min(.515f-q.w,Mathf.Min(q.y-.153f,1.501f-q.y));

            // Keep the complete vertex stream and the kit's own unmasked
            // indices for post-skinning queries. Only trim covered faces, well
            // inside the three types of opening. Never modify BodySurface.
            void MaskLayers(Wardrobe.Kit kit)
            {
                bool suit=Worn(Slot.Suit)!=null;
                bool camo=Worn(Slot.Jacket)?.id=="wood-coat" || Worn(Slot.Trousers)?.id=="wood-pants";
                var margin=new float[vertices.Count];
                for(int i=0;i<margin.Length;i++){
                    var p=vertices[i];
                    margin[i]=camo?WoodlandMargin(p):-1;
                    if(suit){
                        float gap=ThermalMargin(DiveChart(p));
                        margin[i]=Mathf.Max(margin[i],gap*Mathf.Min(.81f,rig.ArmScale));
                    }
                    if(margin[i]>.007f)concealed.Add(i);
                }
                var all=kit.unmaskedBody=triangles.ToArray();
                triangles.Clear();
                for(int i=0;i<all.Length;i+=3){
                    int a=all[i],b=all[i+1],c=all[i+2];
                    if(Mathf.Min(margin[a],Mathf.Min(margin[b],margin[c]))>.020f)continue;
                    triangles.Add(a);triangles.Add(b);triangles.Add(c);
                }
            }

            // Use the registered skin triangles, including the pose correction
            // on each shoulder. Filter curvature, then bridge concave regions
            // without moving convex support points inwards.
            void Wetsuit()
            {
                var surface=field.Surface;
                var skin=surface.Cut(outfit);
                var nodes=surface.nodes;
                if(item.id=="dive-full"){
                    // Cut() ends at the HM08 hand seam, short of the sleeve's
                    // 515 mm station. Include the next rings as support for
                    // the cuff and its normals. Leave the shared cut intact.
                    skin=new List<BodySurface.Panel>(skin);
                    float wrist=rig.Bind[8].x+.58f*rig.ArmScale;
                    bool NearWrist(int k)=>Mathf.Abs(nodes[k].p.x)<=wrist;
                    for(int i=surface.trunkEnd;i<surface.joinStart;i++){
                        var f=surface.panels[i];
                        if(f.part!=Region.ArmL && f.part!=Region.ArmR)continue;
                        if(NearWrist(f.a)||NearWrist(f.b)||NearWrist(f.c))skin.Add(f);
                    }
                }
                int count=nodes.Count;
                var normals=new Vector3[count];
                var neighbours=new List<int>[count];
                void Add(int a,int b,int c,Vector3 n){
                    normals[a]+=n;
                    var list=neighbours[a]??=new List<int>(8);
                    list.Add(b);list.Add(c);
                }
                foreach(var f in skin){
                    Vector3 a=nodes[f.a].p;
                    var n=Vector3.Cross(nodes[f.b].p-a,nodes[f.c].p-a);
                    Add(f.a,f.b,f.c,n);Add(f.b,f.c,f.a,n);Add(f.c,f.a,f.b,n);
                }
                var depth=new float[count];
                var top=new Vector3[count];
                var next=new Vector3[count];
                var chart=new Vector4[count];
                for(int i=0;i<count;i++){
                    if(neighbours[i]==null)continue;
                    var p=nodes[i].p;
                    // The small, refined triangles over the shoulder have
                    // area vectors below Vector3.Normalize's length cutoff.
                    normals[i]/=Mathf.Max(normals[i].magnitude,1e-12f);
                    var q=DiveChart(p);
                    if(item.id=="dive-full"){
                        // Let the top edge climb the side of the neck before it
                        // rounds the trapezius. Keep the sternum and back zip low.
                        float side=Smooth(.012f,.065f,Mathf.Abs(p.x)/rig.Dims.NeckWidth);
                        q.y-=.012f*side*Smooth(1.432f,1.490f,q.y);
                    }
                    chart[i]=q;
                    // Limit the offset in the channel between the thighs.
                    float contact=Smooth(.037f,.007f,Mathf.Abs(p.x))*Smooth(.925f,.83f,q.y);
                    float pad=Bell(q.y-.50f,.078f)*Smooth(.016f,.057f,q.z);
                    float trim=Bell(ThermalMargin(q)-.014f,.012f);
                    float zip=Bell(q.x,.014f)*Smooth(1.075f,1.10f,q.y)*Smooth(-.03f,-.06f,q.z);
                    float rumple=Bell(q.y-1.09f,.071f)*Mathf.Sin(q.y*135+q.x*26+q.z*19);
                    depth[i]=item.ease*(1-.49f*contact)+item.thickness+.0026f*pad+.0014f*trim+.002f*zip+.00057f*rumple;
                }
                // A smooth offset field avoids crossing the narrow creases
                // around the shoulder and the centre seam.
                for(int pass=0;pass<3;pass++){
                    for(int i=0;i<count;i++){
                        var links=neighbours[i];
                        if(links==null)continue;
                        Vector3 mean=default;
                        foreach(int j in links)mean+=normals[j];
                        next[i]=(normals[i]+mean/links.Count).normalized;
                    }
                    (normals,next)=(next,normals);
                }
                // A transverse membrane over the abdomen, sternum and seat.
                // Smooth the direction into a shared sagittal plane in deep
                // valleys. Stop relaxing before a sleeve bridges to the ribs.
                var tension=new float[count];
                for(int i=0;i<count;i++){
                    if(neighbours[i]==null)continue;
                    var q=chart[i];
                    float load=Smooth(.74f,.87f,q.y)*Smooth(1.45f,1.32f,q.y)*
                        Smooth(.154f,.085f,Mathf.Abs(q.x))*Smooth(.018f,.081f,Mathf.Abs(q.z));
                    tension[i]=load;
                    var plane=Vector3.forward*Mathf.Sign(q.z);
                    normals[i]=Vector3.Lerp(normals[i],plane,.46f*load).normalized;
                    // Bridge the centre gusset instead of growing a shell
                    // across the midline from each side of the pelvis.
                    float gusset=Smooth(.774f,.810f,q.y)*Smooth(.955f,.898f,q.y)*
                        Smooth(.021f,.003f,Mathf.Abs(q.x));
                    var centre=new Vector3(0,-Smooth(-.084f,-.028f,q.z),-Smooth(.008f,-.078f,q.z));
                    normals[i]=Vector3.Lerp(normals[i],centre.normalized,gusset).normalized;
                    top[i]=nodes[i].p+normals[i]*depth[i];
                    if(item.id=="dive-full"){
                        // Carry the shoulder seam across the hollow behind the
                        // clavicle. Leave room for the trapezius to rise in a
                        // stroke without changing the gauge at the cut edge.
                        var r=nodes[i].p/rig.Dims.Height;
                        float ease=Smooth(.797f,.823f,r.y)*Smooth(.853f,.835f,r.y)
                            *Smooth(.032f,.054f,Mathf.Abs(r.x))*Smooth(.081f,.061f,Mathf.Abs(r.x))
                            *Smooth(.001f,.014f,r.z)*Smooth(.048f,.026f,r.z);
                        top[i].y+=.0047f*ease;
                    }
                }
                for(int pass=0;pass<38;pass++){
                    for(int i=0;i<count;i++){
                        var links=neighbours[i];
                        if(links==null)continue;
                        Vector3 mean=default;
                        float total=0,strength=tension[i];
                        foreach(int j in links){
                            var v=nodes[j].p-nodes[i].p;
                            float across=v.x*v.x/Mathf.Max(1e-10f,v.sqrMagnitude);
                            float w=1+3*strength*across;
                            mean+=w*top[j];total+=w;
                        }
                        float lift=Vector3.Dot(mean/total-top[i],normals[i]);
                        float relax=pass<6?.55f:.77f*strength;
                        float h=Vector3.Dot(top[i]-nodes[i].p,normals[i]);
                        float ceiling=depth[i]+.0045f+.029f*strength;
                        next[i]=top[i]+normals[i]*Mathf.Min(ceiling-h,relax*Mathf.Max(0,lift));
                    }
                    (top,next)=(next,top);
                }

                for(int i=0;i<count;i++){
                    if(neighbours[i]==null)continue;
                    var p=nodes[i].p;
                    if(Mathf.Abs(p.x)<.022f && chart[i].y>.77f && chart[i].y<.97f){
                        float dx=top[i].x-p.x;
                        float allowance=.55f*Mathf.Abs(p.x);
                        top[i].x=p.x+Mathf.Clamp(dx,-allowance,allowance);
                    }
                }

                // Spread the small folded triangles of the centre insert
                // along the grain, keeping the perimeter on its anchors.
                for(int pass=0;pass<5;pass++){
                    for(int i=0;i<count;i++){
                        var links=neighbours[i];
                        if(links==null)continue;
                        var p=nodes[i].p;
                        float mix=Smooth(.009f,.004f,Mathf.Abs(p.x))*Smooth(.048f,.02f,Mathf.Abs(p.z))*
                            Smooth(.77f,.81f,chart[i].y)*Smooth(.89f,.85f,chart[i].y);
                        next[i]=top[i];
                        if(mix<=0)continue;
                        float x=0;
                        foreach(int j in links)x+=top[j].x;
                        next[i].x=Mathf.Lerp(top[i].x,x/links.Count,.55f*mix);
                        next[i].y-=.00040f*mix;
                    }
                    (top,next)=(next,top);
                }

                // Use the relaxed membrane itself as the seam chart around
                // the bust. The cut distance stays on the original edge.
                for(int i=0;i<count;i++){
                    if(neighbours[i]==null)continue;
                    Vector4 a=chart[i],b=DiveChart(top[i]);
                    float influence=Smooth(1.075f,1.23f,a.y)*Smooth(1.425f,1.36f,a.y)
                        *Smooth(.15f,.03f,a.w);
                    chart[i]=Vector4.Lerp(a,b,influence);
                }

                // Solve two bends independently. For each skin point,
                // transform the stitch by its two weighted bone matrices,
                // align to the shortened arc and project the lining away
                // from the posed body. Return a bounded bind-space delta.
                (Vector3[] outer,Vector3[] lining) Bend(bool knee){
                    var posed=new Vector3[count];
                    var inverse=new Matrix4x4[count];
                    var initial=new Vector3[count];
                    var axis=new Vector3[count];
                    var influence=new float[count];
                    var plane=new Vector3[count];
                    var ids=new List<int>();
                    var faces=new List<int>();
                    foreach(var f in skin){
                        faces.Add(f.a);faces.Add(f.b);faces.Add(f.c);
                    }
                    for(int i=0;i<count;i++){
                        if(neighbours[i]==null)continue;
                        var w=nodes[i].weight;
                        var p=nodes[i].p;
                        int sign=p.x<0?-1:1;
                        int bone=(int)Hip(sign)+(knee?1:0);
                        var pivot=rig.Bind[bone];
                        float Weight(int id)=>id>=bone && id<=(int)Hip(sign)+2?1:0;
                        float t=Weight(w.boneIndex0)*w.weight0+Weight(w.boneIndex1)*w.weight1;
                        var r=knee?Quaternion.Euler(122,0,0):Quaternion.Euler(-104,4*sign,12*sign);
                        var transform=Matrix4x4.Rotate(r);
                        for(int j=0;j<3;j++)transform.SetColumn(j,Vector4.Lerp(Matrix4x4.identity.GetColumn(j),transform.GetColumn(j),t));
                        posed[i]=pivot+transform.MultiplyVector(p-pivot);
                        initial[i]=pivot+transform.MultiplyVector(top[i]-pivot);
                        plane[i]=transform.MultiplyVector(normals[i]);
                        float y=chart[i].y;
                        float mask=knee?Smooth(.265f,.398f,y)*Smooth(.68f,.565f,y):Smooth(.61f,.735f,y)*Smooth(1.08f,.949f,y);
                        if(mask<=0)continue;
                        ids.Add(i);influence[i]=mask;
                        inverse[i]=transform.inverse;
                    }
                    var body=new CharFitSurface(posed,faces.ToArray());
                    foreach(var f in skin){
                        var n=Vector3.Cross(posed[f.b]-posed[f.a],posed[f.c]-posed[f.a]);
                        axis[f.a]+=n;axis[f.b]+=n;axis[f.c]+=n;
                    }
                    var deltas=new Vector3[count];
                    var inner=new Vector3[count];
                    foreach(int i in ids){
                        var n=axis[i]/Mathf.Max(axis[i].magnitude,1e-12f);
                        var old=initial[i]-posed[i];
                        var gap=plane[i]*item.thickness;
                        float align=Vector3.Dot(n,plane[i].normalized);
                        float squeeze=knee?Smooth(.021f,-.025f,chart[i].z):Smooth(.018f,.085f,chart[i].z);
                        // Neoprene compresses between converging surfaces.
                        // In a tight fold reduce both the offset and gauge;
                        // a projection to the other leg jumps across the fold.
                        float contact=Mathf.Max(squeeze,Smooth(.58f,.14f,align));
                        float shift=Mathf.Max(.63f*contact,Smooth(.95f,.13f,align));
                        var direction=Vector3.Lerp(plane[i].normalized,n,shift).normalized;
                        var gauge=direction*Mathf.Lerp(item.thickness,.00085f,contact);
                        var target=Vector3.Lerp(old,direction*(gauge.magnitude+.00055f),Mathf.Max(shift,contact));
                        float depth=body.Distance(posed[i]+target-gauge,out var normal);
                        if(depth<.00055f && Vector3.Dot(normal,direction)>.25f)
                            target+=normal*Mathf.Min(.002f,.00055f-depth);
                        var adjustment=inverse[i].MultiplyVector(target-old);
                        var lining=inverse[i].MultiplyVector(target-old+gap-gauge);
                        deltas[i]=Vector3.ClampMagnitude(adjustment,.013f)*influence[i];
                        inner[i]=Vector3.ClampMagnitude(lining,.013f)*influence[i];
                    }
                    return (deltas,inner);
                }
                var hip=Bend(false);var knee=Bend(true);

                // Clip all five openings in material space. Adjacent triangles
                // share each new edge point, its interpolated weights and rim.
                var index=new Dictionary<(int,int),int>();
                int Point(int a,int b){
                    if(a>b)(a,b)=(b,a);
                    if(index.TryGetValue((a,b),out int k))return k;
                    float t=Mathf.InverseLerp(ThermalMargin(chart[a]),ThermalMargin(chart[b]),0);
                    var u=new Stitch(top[a],normals[a],nodes[a].weight);
                    var v=new Stitch(top[b],normals[b],nodes[b].weight);
                    var q=Vector4.Lerp(chart[a],chart[b],t);
                    var stitch=Stitch.Between(u,v,t);
                    float gauge=item.thickness;
                    if(item.id=="dive-full"){
                        // A thinner stretch panel carries the lining over
                        // the shoulder roll at the start of a stroke.
                        var r=Vector3.Lerp(nodes[a].p,nodes[b].p,t)/rig.Dims.Height;
                        float stretch=Smooth(.052f,.068f,Mathf.Abs(r.x))*Smooth(.110f,.091f,Mathf.Abs(r.x))
                            *Smooth(.795f,.816f,r.y)*Smooth(.878f,.855f,r.y)
                            *Smooth(.046f,.026f,Mathf.Abs(r.z));
                        // Ease the shoulder fold and the underbust dart
                        // where the lining rolls on a forward reach.
                        float shoulder=Smooth(.065f,.073f,Mathf.Abs(r.x))*Smooth(.096f,.085f,Mathf.Abs(r.x))
                            *Smooth(.807f,.82f,r.y)*Smooth(.844f,.834f,r.y)
                            *Smooth(.022f,.012f,Mathf.Abs(r.z));
                        float dart=Smooth(.049f,.06f,Mathf.Abs(r.x))*Smooth(.078f,.066f,Mathf.Abs(r.x))
                            *Smooth(.710f,.719f,r.y)*Smooth(.734f,.726f,r.y)
                            *Smooth(.056f,.075f,r.z);
                        gauge=Mathf.Lerp(gauge,.002f-.00025f*shoulder*rig.Dims.Sex,stretch);
                        gauge=Mathf.Lerp(gauge,.0022f,dart*rig.Dims.Sex);
                    }
                    k=StitchPair(stitch,gauge,Dye(0x182531,.28f),
                        item.id=="thermal-base"?Textile.Thermal:Textile.Neoprene,q);
                    index.Add((a,b),k);
                    if(hip.outer[a].sqrMagnitude>1e-12f)diveFlex.Add((k,hip.outer[a],hip.lining[a],false));
                    if(knee.outer[a].sqrMagnitude>1e-12f)diveFlex.Add((k,knee.outer[a],knee.lining[a],true));
                    // A clipped stitch along the collar also needs the shoulder
                    // corrective. Without an anchor the edge stays in the bind
                    // pose as the adjacent neoprene and deltoid rise together.
                    bool collar=item.id=="dive-full" && q.y>1.49f;
                    bool sleeveHem=item.id=="thermal-base" && q.w>.15f;
                    int anchor=t<.5f?a:b;
                    if((a==b || collar || sleeveHem) && remap.TryGetValue(anchor,out int source)){
                        twins.Add(new Vector2Int(k,source));
                        twins.Add(new Vector2Int(k+1,source));
                    }
                    return k;
                }
                int[] polygon=new int[4];
                int length=0;
                void Clip(int a,int b){
                    bool inside=ThermalMargin(chart[a])>=0;
                    if(inside)polygon[length++]=Point(a,a);
                    if(ThermalMargin(chart[a])*ThermalMargin(chart[b])<0)polygon[length++]=Point(a,b);
                }
                foreach(var f in skin){
                    length=0;
                    Clip(f.a,f.b);Clip(f.b,f.c);Clip(f.c,f.a);
                    for(int i=2;i<length;i++)Slice(polygon[0],polygon[i-1],polygon[i]);
                }
                BindEdges();
                if(item.id=="thermal-base")return;

                // Project the slider and flexible pull onto the dorsal
                // panels. Interpolate along the actual cut, including the
                // slope of the collar. UV seams on the suit stay continuous.
                Stitch Track(float x,float station){
                    float y=rig.BodyY(station);
                    foreach(var f in skin){
                        var a=top[f.a];var b=top[f.b];var c=top[f.c];
                        if(a.z>-.012f || x<Mathf.Min(a.x,Mathf.Min(b.x,c.x)) || x>Mathf.Max(a.x,Mathf.Max(b.x,c.x)))continue;
                        var ab=b-a;var ac=c-a;
                        float d=ab.x*ac.y-ac.x*ab.y;
                        if(Mathf.Abs(d)<1e-10f)continue;
                        float u=((x-a.x)*ac.y-(y-a.y)*ac.x)/d;
                        float v=((y-a.y)*ab.x-(x-a.x)*ab.y)/d;
                        if(u<0 || v<0 || u+v>1)continue;
                        var p=a+u*ab+v*ac;
                        var n=((1-u-v)*normals[f.a]+u*normals[f.b]+v*normals[f.c]).normalized;
                        var edge=Stitch.Between(new Stitch(b,n,nodes[f.b].weight),
                            new Stitch(c,n,nodes[f.c].weight),v/Mathf.Max(.00001f,u+v));
                        var pinned=Stitch.Between(new Stitch(a,n,nodes[f.a].weight),edge,u+v);
                        return new Stitch(p,n,pinned.w);
                    }
                    return default;
                }
                // The pull is long enough to grip between the shoulder
                // blades. Under a harness it is folded back onto its keeper.
                bool stowed=outfit.Has(Slot.Armor)||outfit.Has(Slot.Vest)||outfit.Has(Slot.Jacket);
                float pullLength=stowed?.076f:.178f;
                var slider=Track(0,1.446f);
                if(slider.n.sqrMagnitude>.5f && Track(0,1.44f-pullLength).n.sqrMagnitude>.5f){
                    Stitch At(float x,float y,float rise){
                        var point=Track(x,y);
                        if(point.n.sqrMagnitude<.5f)point=slider;
                        return point.Raise(rise);
                    }
                    Patch(4,5,(u,v)=>At((.5f-u)*.014f,1.433f+.021f*v,.0022f+.0005f*Mathf.Sin(u*Mathf.PI)),
                        .00165f,Metal,Textile.Nickel,.014f,.021f);
                    Stitch Pull(float u,float v){
                        float bend=Mathf.Sin(v*Mathf.PI);
                        float offset=(stowed?.0015f:.009f)*bend*Mathf.Sin(5.6f*v-1.4f);
                        float x=offset+(.5f-u)*.0105f;
                        // Only arch the webbing where it crosses the slider.
                        // Measure along the tape even when the pull is stowed.
                        float bridge=Smooth(.024f,.006f,pullLength*(1-v));
                        float lift=.0018f+.00027f*Mathf.Sin(u*Mathf.PI)+.0007f*bend+.00235f*bridge;
                        return At(x,1.44f-pullLength*(1-v),lift);
                    }
                    Patch(4,30,Pull,.0012f,Ink,Textile.Web,.0105f,pullLength);
                    Patch(6,8,(u,v)=>{
                        var c=Pull(.5f,v*.225f);
                        float tab=(.5f-u)*(.015f+.003f*Mathf.Sin(v*Mathf.PI));
                        return new Stitch(c.p+Vector3.right*tab+c.n*(.00195f+.0003f*Mathf.Sin(u*Mathf.PI)),c.n,c.w);
                    },.00115f,Orange,Textile.Web,.016f,.225f*pullLength);
                }
            }

            readonly List<(int vertex,Vector3 delta,Vector3 lining,bool knee)> diveFlex=new List<(int,Vector3,Vector3,bool)>();
            void DiveShapes(Mesh mesh)
            {
                if(diveFlex.Count==0)return;
                for(int side=-1;side<=1;side+=2)
                foreach(bool knee in new[]{false,true}){
                    System.Array.Clear(shape,0,shape.Length);
                    foreach(var (i,delta,lining,isKnee) in diveFlex){
                        if(isKnee!=knee)continue;
                        float weight=Smooth(-.026f,.026f,vertices[i].x*side);
                        shape[i]=weight*delta;shape[i+1]=weight*lining;
                    }
                    mesh.AddBlendShapeFrame((knee?"Dive.Knee.":"Dive.Hip.")+(side<0?"L":"R"),100,shape,null,null);
                }
            }
        }
    }
}
