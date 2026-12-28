using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            readonly BodyField field;
            readonly Wardrobe.Outfit outfit;
            GarmentDef item;
            List<Wardrobe.Piece> cuts;
            int batch;
            // Resolved vertices have already been mapped into the bind pose.
            // Retain their section for a subsequent made-to-measure layer.
            Dictionary<int,Region> sections;
            const Region Resolved=(Region)255;

            internal Tailor(BodyField body,Wardrobe.Outfit clothes)
            {
                field=body;rig=body.Rig;outfit=clothes;
                Skin=Dye(rig.Dims.Face.skinRGB,.24f);
            }

            [Garments]
            static IEnumerable<GarmentDef> ShoreKit()
            {
                var trunk=new Coverage(Region.Trunk,BodyField.T(Region.Trunk,.996f),BodyField.T(Region.Trunk,1.464f));
                var left=new Coverage(Region.ArmL,BodyField.T(Region.ArmL,1.25f));
                var right=new Coverage(Region.ArmR,left.from);
                // Keep the arm underneath the lower part of the sleeve.
                // Coverage still describes the full pattern for layer tests.
                Coverage[] HideTo(float y)=>new[]{trunk,new Coverage(Region.ArmL,BodyField.T(Region.ArmL,y)),
                    new Coverage(Region.ArmR,BodyField.T(Region.ArmR,y))};
                yield return new GarmentDef("shore-tee",Slot.Shirt,1,PapaNov.Humagen.Fit.Loose,.012f,.003f,
                    m=>{m.Shirt();m.Sleeve(-1);m.Sleeve(1);},trunk,left,right){pattern=true,hides=HideTo(1.287f)};
                foreach(var parts in new[]{GarmentParts.Polo,GarmentParts.Long}){
                    bool polo=parts==GarmentParts.Polo;
                    var sleeveL=new Coverage(Region.ArmL,BodyField.T(Region.ArmL,polo?1.181f:1f));
                    var sleeveR=new Coverage(Region.ArmR,sleeveL.from);
                    yield return new GarmentDef(polo?"pier-polo":"shore-long",Slot.Shirt,1,PapaNov.Humagen.Fit.Loose,.012f,.003f,
                        m=>{m.Shirt();m.Sleeve(-1);m.Sleeve(1);},trunk,sleeveL,sleeveR){
                            pattern=true,parts=parts,hides=HideTo(polo?1.25f:1.017f)};
                }
                foreach(bool open in new[]{true,false})
                    yield return new GarmentDef(open?"shell-open":"shell-closed",Slot.Jacket,3,PapaNov.Humagen.Fit.Loose,.012f,.004f,
                        m=>{m.Shirt();m.Sleeve(-1);m.Sleeve(1);},
                        new Coverage(Region.Trunk,BodyField.T(Region.Trunk,1.048f)),
                        new Coverage(Region.ArmL,BodyField.T(Region.ArmL,.975f)),
                        new Coverage(Region.ArmR,BodyField.T(Region.ArmR,.975f))){
                            pattern=true,parts=GarmentParts.Long|(open?GarmentParts.Open:0),
                            hides=new[]{new Coverage(Region.ArmL,BodyField.T(Region.ArmL,.975f)),
                                new Coverage(Region.ArmR,BodyField.T(Region.ArmR,.975f))}};
                var belt=new Coverage(Region.Trunk,0,BodyField.T(Region.Trunk,1.012f));
                left=new Coverage(Region.LegL,BodyField.T(Region.LegL,.63f));
                right=new Coverage(Region.LegR,left.from);
                yield return new GarmentDef("cargo-shorts",Slot.Trousers,2,PapaNov.Humagen.Fit.Loose,.012f,.004f,
                    m=>m.Shorts(),belt,left,right){pattern=true,hides=new[]{belt,new Coverage(Region.LegL,BodyField.T(Region.LegL,.619f)),new Coverage(Region.LegR,BodyField.T(Region.LegR,.619f))}};
                left=new Coverage(Region.FootL);right=new Coverage(Region.FootR);
                yield return new GarmentDef("deck-shoes",Slot.Shoes,3,PapaNov.Humagen.Fit.Loose,.011f,.005f,
                    m=>{m.Trainer(-1);m.Trainer(1);},left,right){pattern=true,hides=new[]{left,right}};
                var stays=new[]{new Anchor(Region.Head,.67f,0),new Anchor(Region.Head,.67f,Mathf.PI)};
                yield return new GarmentDef("crew-cap",Slot.Headwear,3,PapaNov.Humagen.Fit.Tight,.007f,.003f,
                    m=>{m.region=Region.Head;m.Rigid(J.Head);m.Cap(BodyRig.Pattern[(int)J.Head]);},
                    new Coverage(Region.Head,.67f)){pattern=true,anchors=stays};
                foreach(var parts in new[]{GarmentParts.None,GarmentParts.Pocket,GarmentParts.Straps,GarmentParts.Straps|GarmentParts.Pocket}){
                    string id=parts==0?"vest-shell":parts==GarmentParts.Pocket?"vest-pockets":
                        parts==GarmentParts.Straps?"vest-straps":"buoyancy-aid";
                    yield return new GarmentDef(id,Slot.Vest,4,PapaNov.Humagen.Fit.Loose,.012f,.008f,
                        m=>m.LifeJacket(),new Coverage(Region.Trunk,BodyField.T(Region.Trunk,1.108f))){pattern=true,parts=parts};
                }
            }

            // The shore patterns are authored once in pattern space. All
            // dimensions, offsets and posing are evaluated after this step.
            // Other garment factories can instead read field / outfit while cutting.
            sealed class Pattern
            {
                public Vector3[] points;
                public Region[] parts;
                public Color32[] dye;
                public BoneWeight[] bones;
                public int[] indices;
            }
            static readonly Dictionary<(GarmentDef,bool),Pattern> patterns=new Dictionary<(GarmentDef,bool),Pattern>();

            void Cut(GarmentDef def)
            {
                region=Region.Trunk;bind=Trunk;item=def;
                if(UseAssetHead && def.pattern){
                    if(def.slot==Slot.Shirt || def.slot==Slot.Jacket || def.slot==Slot.Vest)
                        CutPanels(def);
                    else if(sections==null)Conform(def);
                    else{
                        // Legacy Conform uses remap as scratch space. Retain
                        // the actual skin indices for dynamic shoulder twins.
                        var skin=new Dictionary<int,int>(remap);
                        Conform(def);
                        remap.Clear();
                        foreach(var entry in skin)remap.Add(entry.Key,entry.Value);
                    }
                    return;
                }
                if(!def.pattern){def.cut(this);return;}
                bool faced=def.slot==Slot.Shirt && !outfit.Has(Slot.Trousers) ||
                    def.slot==Slot.Trousers && !outfit.Has(Slot.Shirt);
                if(!patterns.TryGetValue((def,faced),out var data))
                {
                    var m=new Tailor(field,outfit){item=def,bind=Trunk};
                    def.cut(m);
                    data=new Pattern{points=m.vertices.ToArray(),parts=m.regions.ToArray(),
                        dye=m.colors.ToArray(),bones=m.weights.ToArray(),indices=m.triangles.ToArray()};
                    patterns.Add((def,faced),data);
                }
                int start=vertices.Count;
                vertices.AddRange(data.points);regions.AddRange(data.parts);colors.AddRange(data.dye);
                weights.AddRange(data.bones);
                if(def.slot==Slot.Vest && outfit.Has(Slot.Jacket))
                {
                    // The flotation panels already include room for a shirt.
                    // Lift the whole shell, including webbing, over a jacket.
                    for(int i=start;i<vertices.Count;i++)
                    {
                        var p=vertices[i];
                        float t=BodyField.T(Region.Trunk,p.y);
                        float lift=outfit.Offset(def,Region.Trunk,Mathf.Min(.92f,t),Slot.Jacket);
                        if(lift>0)lift+=.010f+.009f*Smooth(1.32f,1.12f,p.y);
                        float over=Smooth(1.408f,1.514f,p.y);
                        var dir=new Vector3(p.x*(1-over),.155f*over,p.z*1.2f);
                        vertices[i]=p+dir.normalized*lift;
                    }
                }
                if(def.slot==Slot.Headwear)
                    foreach(var stay in def.anchors)
                        At(stay,()=>Block(new Vector3(0,0,.006f),new Vector3(.018f,.012f,.010f),Navy));
                if(start==0)triangles.AddRange(data.indices);
                else{
                    int capacity=triangles.Count+data.indices.Length;
                    if(triangles.Capacity<capacity)triangles.Capacity=capacity;
                    foreach(int i in data.indices)triangles.Add(i+start);
                }
            }

            // Unowned copies are bounded and never published. Cloning a
            // template also duplicates the native skin and all morph targets.
            // Live actors continue to share a single editable mesh per outfit.
            sealed class Template
            {
                internal Dims body;
                internal string key;
                internal Wardrobe.Piece[] pieces;
                internal readonly Mesh[] meshes=new Mesh[Wardrobe.Groups];
                internal void Clear(){
                    foreach(var mesh in meshes)if(mesh)Free(mesh);
                }
            }
            static readonly List<Template> templates=new List<Template>(10);

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void ResetTemplates()
            {
                foreach(var t in templates)t.Clear();
                templates.Clear();
            }

            internal static void Make(BodyField field,Wardrobe.Kit kit)
            {
                bool cache=UseAssetHead;
                foreach(var def in kit.outfit.items)cache&=def.pattern;
                // Only the template key is reduced. These controls affect the
                // separately built head, even when the outfit includes a cap.
                // The rig and live kit keep the full face, including skinRGB.
                var dims=field.Rig.Dims;
                dims.Face.hairline=dims.Face.templeRecession=dims.Face.hairVolume=0;
                dims.Face.browThickness=dims.Face.browPeak=dims.Face.lidSkew=0;
                if(cache)for(int i=templates.Count-1;i>=0;i--){
                    var t=templates[i];
                    if(t.key!=kit.outfit.key || !t.body.Equals(dims))continue;
                    if(templates.Count-1!=i){templates.RemoveAt(i);templates.Add(t);}
                    kit.pieces.AddRange(t.pieces);
                    for(int g=0;g<t.meshes.Length;g++){
                        var source=t.meshes[g];
                        var mesh=source?UnityEngine.Object.Instantiate(source):null;
                        if(mesh){mesh.name=source.name;mesh.hideFlags=HideFlags.None;}
                        kit.Publish(g,mesh);
                    }
                    return;
                }
                var groups=new Tailor[kit.meshes.Length];
                for(int g=0;g<groups.Length;g++)groups[g]=Draft(field,kit,g,kit.pieces);
                if(cache)FitBudget(groups,kit);
                for(int g=0;g<groups.Length;g++)kit.Publish(g,groups[g].Upload(g));
                if(!cache)return;
                if(templates.Count==templates.Capacity){templates[0].Clear();templates.RemoveAt(0);}
#if UNITY_EDITOR
                if(templates.Count==0){
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload-=ResetTemplates;
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload+=ResetTemplates;
                }
#endif
                var copy=new Template{body=dims,key=kit.outfit.key,pieces=kit.pieces.ToArray()};
                for(int g=0;g<kit.meshes.Length;g++)if(kit.meshes[g]){
                    var m=copy.meshes[g]=UnityEngine.Object.Instantiate(kit.meshes[g]);
                    m.hideFlags=HideFlags.HideAndDontSave;
                    m.name=kit.meshes[g].name;
                }
                templates.Add(copy);
            }

            internal static Mesh Group(BodyField field,Wardrobe.Kit kit,int g,List<Wardrobe.Piece> pieces)
            {
                return Draft(field,kit,g,pieces).Upload(g);
            }

            static Tailor Draft(BodyField field,Wardrobe.Kit kit,int g,List<Wardrobe.Piece> pieces)
            {
                var m=BeginDraft(field,kit,g,pieces);
                foreach(var def in kit.outfit.items)
                    if((def.slot==Slot.Vest)==(g==Wardrobe.VestGroup))m.AddPiece(def);
                return m;
            }

            static Tailor BeginDraft(BodyField field,Wardrobe.Kit kit,int g,List<Wardrobe.Piece> pieces)
            {
                var outfit=kit.outfit;
                var m=new Tailor(field,outfit){cuts=pieces,batch=g};
                if(UseAssetHead)foreach(var def in outfit.items)
                    if(!def.pattern){m.sections=new Dictionary<int,Region>();break;}
                if(g==0)
                {
                    m.Character();
                    if(UseAssetHead && m.sections!=null)m.MaskLayers(kit);
                }
                return m;
            }

            void AddPiece(GarmentDef def)
            {
                var m=this;
                var pieces=cuts;
                int g=batch;
                var piece=new Wardrobe.Piece{def=def,group=g,vertex=m.vertices.Count,index=m.triangles.Count};
                m.Cut(def);
                m.FinishRange(piece.vertex,def.slot switch{
                    Slot.Trousers=>2,Slot.Headwear or Slot.Vest=>3,Slot.Shoes=>4,_=>1});
                piece.count=m.vertices.Count-piece.vertex;
                piece.indices=m.triangles.Count-piece.index;
                if(piece.indices==0)throw new InvalidOperationException("Empty garment "+def.id);
                {
                    piece.rest=new Vector3[piece.count];
                    for(int i=0;i<piece.count;i++){
                        int k=i+piece.vertex;
                        piece.rest[i]=m.regions[k]==Resolved?m.vertices[k]:m.rig.Map(m.regions[k],m.vertices[k]);
                    }
                }
                pieces.Add(piece);
            }

            Mesh BeginUpload(int g) => vertices.Count==0?null:Finish(g==0?"Crew":"Vest");

            Mesh Upload(int g)
            {
                var mesh=BeginUpload(g);
                if(!mesh)return null;
                if(UseAssetHead && g==0){
                    foreach(var step in ShoulderShapes(mesh)){}
                    foreach(var step in HandContactShapes(mesh)){}
                }
                EndUpload(mesh,g);
                return mesh;
            }

            void EndUpload(Mesh mesh,int g)
            {
                var m=this;
                m.SeatedShape(mesh);
                if(UseAssetHead)m.ClothShapes(mesh,g);
                // Append the corrective frames without renumbering existing channels.
                if(UseAssetHead && g==0)m.ForearmShapes(mesh);
                if(m.seam>0){
                    // The face reads this exact tangent from the visible body.
                    var normals=mesh.normals;var ring=m.field.Surface.throatNormal;
                    for(int j=0;j<m.seam;j++)normals[j]=ring[j];
                    mesh.normals=normals;
                }
            }

            // Weight functions take the pattern point, i.e. the inverse of
            // the rig's piecewise change of coordinates before articulation.
            static BoneWeight Weights(Region r,Vector3 p)
            {
                if(r==Region.Trunk)return Trunk(p);
                if(r==Region.Head)return Pair(J.Head,J.Head,0);
                if(r==Region.Neck)return p.y<1.55f?Pair(J.Chest,J.Neck,Smooth(1.49f,1.55f,p.y)):
                    Pair(J.Neck,J.Head,Smooth(1.56f,1.63f,p.y));
                int s=r==Region.ArmL || r==Region.LegL || r==Region.FootL?-1:1;
                if(r==Region.FootL || r==Region.FootR)return Pair(Ankle(s),Hip(s)+1,Smooth(.087f,.143f,p.y));
                if(r==Region.ArmL || r==Region.ArmR)
                {
                    var upper=Shoulder(s);
                    if(p.y>1.36f)return Pair(J.Chest,upper,Smooth(.119f,.202f,Mathf.Abs(p.x)+Mathf.Max(0,1.425f-p.y)));
                    return p.y>1?Pair(upper+1,upper,Mathf.Lerp(Smooth(1.081f,1.202f,p.y),
                            Mathf.InverseLerp(1.053f,1.227f,p.y),Smooth(-.042f,.024f,p.z)))
                        :Pair(Wrist(s),upper+1,Smooth(.86f,.935f,p.y));
                }
                var hip=Hip(s);
                if(p.y>.75f)return Pair(hip,J.Pelvis,Mathf.Lerp(Smooth(.765f,.825f,p.y),Smooth(.807f,.966f,p.y),
                    Smooth(0,.064f,Mathf.Abs(p.x))));
                return Pair(hip+1,hip,Mathf.Lerp(Mathf.InverseLerp(.392f,.608f,p.y),
                    Smooth(.435f,.565f,p.y),Smooth(-.025f,.061f,p.z)));
            }

            // Stitch the facing to the body at the inside of a cuff, so
            // oblique views cannot see into the tube between cloth and skin.
            void Facing(int ring,int sides,float y,Color dye,bool upper=false,float phase=0)
            {
                var part=region;
                float t=BodyField.T(part,y);
                int first=vertices.Count;
                Grid(2,sides,true,(i,j)=>{
                    float a=Tau*j/sides+phase;
                    if(i==(upper?0:1))return vertices[ring+j];
                    var q=BodyField.Pattern(part,t,a);
                    return q-new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.001f;
                },dye);
                for(int j=0;j<sides;j++)
                    weights[first+(upper?0:sides)+j]=weights[ring+j];
            }

            static Quaternion SectionRotation(Region r)
            {
                if(!UseAssetHead)return Quaternion.identity;
                if(r==Region.ArmL)return Quaternion.Euler(0,0,-90);
                if(r==Region.ArmR)return Quaternion.Euler(0,0,90);
                return Quaternion.identity;
            }

            // Sample the actual cut before hanging another fabric over it.
            // A jersey fold or zipper can stand proud of its nominal allowance.
            // Deposit the raised detail in neighbouring cells of the new grid,
            // retaining the layer's ease and thickness at the point of contact.
            void Bridge(Coverage span,Vector3[,] grid)
            {
                int rows=grid.GetLength(0),sides=grid.GetLength(1);
                var raised=new float[rows,sides];
                var r=span.region;
                var rotation=SectionRotation(r);
                var local=Quaternion.Inverse(rotation);
                foreach(var piece in cuts)
                {
                    if(piece.group!=batch || !outfit.Below(piece.def,item))continue;
                    bool crosses=false;
                    foreach(var a in piece.def.covers)
                        if(a.region==r && a.from<span.to && a.to>span.from)crosses=true;
                    if(!crosses)continue;
                    for(int k=piece.vertex;k<piece.vertex+piece.count;k++)
                    {
                        if(regions[k]!=r && regions[k]!=Resolved)continue;
                        if(sections!=null && sections.TryGetValue(k,out var source) && source!=r)continue;
                        var p=regions[k]==Resolved?vertices[k]:rig.Map(r,vertices[k]);
                        // Locate the nearest section by posed height, then use
                        // the ellipse at that section to recover pattern angle.
                        int mid=sides/4;
                        int lo=0,hi=rows-1;
                        while(hi-lo>1){
                            int m=(hi+lo)/2;
                            if((local*p).y<(local*grid[m,mid]).y)hi=m;else lo=m;
                        }
                        var h=local*(grid[lo,0]-grid[lo,sides/2]);
                        var v=local*(grid[lo,mid]-grid[lo,3*mid]);
                        var centre=local*grid[lo,0]-.5f*h;
                        centre.z=(local*grid[lo,mid]).z-.5f*v.z;
                        if(h.x<=0 || v.z<=0)continue;
                        var relative=local*p-centre;
                        float angle=Mathf.Atan2(relative.z/v.z,relative.x/h.x);
                        int column=Mathf.RoundToInt(angle*sides/Tau);
                        for(int i=Math.Max(lo-1,0);i<=Math.Min(hi+1,rows-1);i++)
                        for(int dj=-1;dj<=1;dj++)
                        {
                            int j=(column+sides+dj)%sides;
                            float a=Tau*j/sides;
                            var n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                            var delta=local*(p-grid[i,j]);
                            float gap=Vector3.Dot(delta,n)+item.ease+piece.def.thickness;
                            float taper=Mathf.Max(0,Mathf.Abs(delta.y)-.014f)*.65f;
                            raised[i,j]=Mathf.Max(raised[i,j],gap-taper);
                        }
                    }
                }
                for(int j=0;j<sides;j++)
                {
                    float a=Tau*j/sides;
                    var radial=rotation*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    for(int i=0;i<rows;i++)grid[i,j]+=radial*raised[i,j];
                }
            }

            // A shell uses the same grid, including the very same skin weights,
            // at every layer. A downward running maximum with a limited drop
            // bridges hollows below shoulders and bust. Smooth it along height
            // before applying it as a lower bound on the radius.
            void Shell(Coverage span,Color dye,int rows=28,int sides=32,Func<Vector3,Color> pattern=null)
            {
                if(rows<2 || sides<4)throw new ArgumentOutOfRangeException(nameof(rows));
                var r=span.region;
                var rotation=SectionRotation(r);
                var local=Quaternion.Inverse(rotation);
                var points=new Vector3[rows,sides];
                var bones=new BoneWeight[rows,sides];
                var envelope=new float[rows];
                var radius=new float[rows];
                for(int j=0;j<sides;j++)
                {
                    float a=j*(Tau/sides);
                    for(int i=rows-1;i>=0;i--)
                    {
                        float t=Mathf.Lerp(span.from,span.to,i/(rows-1f));
                        float offset=outfit.Offset(item,r,t)+item.ease;
                        if(UseAssetHead){
                            var p=field.Surface.Sample(r,t,a,out var normal,out bones[i,j]);
                            points[i,j]=p+normal*offset;
                        }else{
                            bones[i,j]=Weights(r,BodyField.Pattern(r,t,a));
                            points[i,j]=field.P(r,t,a)+field.N(r,t,a)*offset;
                        }
                    }
                }
                if(cuts.Count>0)Bridge(span,points);
                if(item.fit==PapaNov.Humagen.Fit.Loose)
                for(int j=0;j<sides;j++)
                {
                    float a=j*(Tau/sides);
                    var radial=rotation*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    for(int i=rows-1;i>=0;i--)
                    {
                        radius[i]=Vector3.Dot(points[i,j],radial);
                        envelope[i]=i==rows-1?radius[i]:Mathf.Max(radius[i],envelope[i+1]-.12f*((local*(points[i+1,j]-points[i,j])).y));
                    }
                    for(int i=0;i<rows;i++)
                    {
                        float hanging=(envelope[Math.Max(i-1,0)]+2*envelope[i]+envelope[Math.Min(i+1,rows-1)])*.25f;
                        points[i,j]+=radial*Mathf.Max(0,hanging-radius[i]);
                    }
                }
                region=Resolved;
                BoneWeight weight=default;
                bind=p=>weight;
                int first=vertices.Count;
                Grid(rows,sides,true,(i,j)=>{weight=bones[i,j];return points[i,j];},dye,pattern);
                if(sections!=null)for(int i=first;i<vertices.Count;i++)sections[i]=r;
            }

            // Cut a rigid detail in the tangent frame of a body landmark.
            // Local +Z faces out. On the crown +Y points towards the nape.
            void At(Anchor anchor,Action cut)
            {
                var r=anchor.region;float t=anchor.t,a=anchor.angle;
                Vector3 n,pivot;
                BoneWeight w;
                if(UseAssetHead)pivot=field.Surface.Sample(r,t,a,out n,out w);
                else{
                    n=field.N(r,t,a);pivot=field.P(r,t,a);
                    w=Weights(r,BodyField.Pattern(r,t,a));
                }
                var up=Mathf.Abs(n.y)>.96f?Vector3.back:Vector3.up;
                var rotation=Quaternion.LookRotation(n,up);
                pivot+=n*outfit.Offset(item,r,t);
                region=Resolved;bind=p=>w;
                int start=vertices.Count;
                cut();
                for(int i=start;i<vertices.Count;i++){
                    vertices[i]=pivot+rotation*vertices[i];
                    if(sections!=null)sections[i]=r;
                }
            }
        }
    }
}
