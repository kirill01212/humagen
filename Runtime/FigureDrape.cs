using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // The kit and its blend shapes remain shareable. Only an actor wearing
        // an offshore cut needs a private destination for the pose.
        sealed class Drape
        {
            public readonly Mesh mesh;
            readonly Mesh sample=new Mesh();
            readonly Vector3[] pattern,baseNormals,output,normals;
            readonly Matrix4x4[] bind,skin;
            readonly BoneWeight[] weights;
            readonly List<ClothMembrane> cuts=new List<ClothMembrane>();
            List<System.Func<ClothMembrane>> pendingCuts;
            readonly int[] body,under;
            readonly ClothPadding padding;
            readonly bool overPlate;
            readonly List<(int first,int limit)> spans=new List<(int,int)>();

            readonly bool compact;
            public Drape(Wardrobe.Kit kit,int group,bool compact)
            {
                this.compact=compact;
                mesh=Object.Instantiate(kit.meshes[group]);
                mesh.MarkDynamic();
                weights=mesh.boneWeights;
                bind=mesh.bindposes;
                skin=new Matrix4x4[bind.Length];
                pattern=mesh.vertices;
                baseNormals=mesh.normals;
                normals=(Vector3[])baseNormals.Clone();
                output=(Vector3[])pattern.Clone();
                int[] index=mesh.triangles;
                body=kit.unmaskedBody;
                bool stacked=kit.outfit.Has(Slot.Armor)||kit.outfit.Has(Slot.Vest);
                var chart=new List<Vector4>();
                foreach(var p in kit.pieces){
                    if(p.group!=group)continue;
                    if(p.def.id=="wood-coat" || p.def.id=="wood-pants" || p.def.id=="dive-full" || p.def.id=="thermal-base"){
                        if(chart.Count==0 && (p.def.id=="wood-pants" || p.def.id=="wood-coat"))mesh.GetUVs(3,chart);
                        pendingCuts??=new List<System.Func<ClothMembrane>>();
                        pendingCuts.Add(()=>new ClothMembrane(p.def.id,p.vertex,p.count,index,p.index,p.indices,pattern,stacked,chart));
                    }
                    else if(p.def.id=="plate-carrier" || p.def.id=="orange-pfd"){
                        var layers=new List<int>(body);
                        var triangles=kit.meshes[0].triangles;
                        foreach(var inner in kit.pieces){
                            if(inner.group!=0 || inner.def.layer>=p.def.layer)continue;
                            for(int j=0;j<inner.indices;j++)layers.Add(triangles[inner.index+j]);
                        }
                        under=layers.ToArray();
                        overPlate=group==Wardrobe.VestGroup && kit.outfit.Has(Slot.Armor);
                        // StitchPair stores (block ID, wall, textile) in UV1.
                        // IDs over 100 also carry a registration point.
                        var detail=new List<Vector4>();
                        mesh.GetUVs(1,detail);
                        var lining=new List<int>();
                        var foamBack=new List<bool>();
                        for(int i=p.vertex+1;i<p.vertex+p.count;i+=2){
                            int block=Mathf.RoundToInt(-detail[i].x);
                            if(block>100)block-=100;
                            if(block>0 && block<=12){
                                lining.Add(i);
                                foamBack.Add(overPlate && block>6);
                            }
                        }
                        bool laminated=p.def.id=="plate-carrier" && !kit.pieces.Exists(piece=>piece.def.id=="orange-pfd");
                        padding=new ClothPadding(lining.ToArray(),foamBack.ToArray(),index,p.index,p.indices,
                            detail,p.vertex,p.count,kit.outfit.Has(Slot.Jacket),fieldRig:laminated,
                            bareCarrier:laminated && kit.outfit.items.Length==1,
                            armored:kit.outfit.Has(Slot.Armor),
                            bareFoam:p.def.id=="orange-pfd" && kit.outfit.items.Length==1,
                            thermal:kit.pieces.Exists(piece=>piece.def.id=="thermal-base"));
                    }
                    else continue;
                    spans.Add((p.vertex,p.vertex+p.count));
                }
            }
            public void Release()
            {
                Free(mesh);Free(sample);
            }

            // Bone2 linear skinning. Translate a posed correction back to the
            // input of the *same* weighted matrix. Affine translation cancels.
            Matrix4x4 Unskin(BoneWeight w)
            {
                var a=skin[w.boneIndex0];
                if(w.weight1>0){
                    var b=skin[w.boneIndex1];
                    for(int k=0;k<3;k++)
                        a.SetColumn(k,a.GetColumn(k)*w.weight0+b.GetColumn(k)*w.weight1);
                }
                return a.inverse;
            }

            public Vector3[] Update(SkinnedMeshRenderer layer,Transform[] joints,Vector3[] lower=null)
            {
                var input=Capture(layer,joints);
                Solve(input,lower);
                return Apply(input,layer,joints);
            }

            internal sealed class FrameData
            {
                internal Vector3[] before,original,posed,desired;
                internal Vector2 swing;
                internal float overhead;
            }

            internal FrameData Capture(SkinnedMeshRenderer layer,Transform[] joints)
            {
                mesh.vertices=pattern;
                mesh.normals=baseNormals;
                layer.BakeMesh(sample);
                var input=new FrameData{before=sample.vertices};
                if(spans.Count==0)return input;
                input.posed=(Vector3[])input.before.Clone();
                input.original=sample.normals;
                input.desired=(Vector3[])input.original.Clone();
                if(padding!=null)input.swing=ArmSwing(joints,out input.overhead);
                return input;
            }

            internal void Solve(FrameData input,Vector3[] lower)
            {
                if(input.posed==null)return;
                if(pendingCuts!=null){
                    foreach(var create in pendingCuts)cuts.Add(create());
                    pendingCuts=null;
                }
                var before=input.before;
                var desired=input.desired;
                var posed=input.posed;
                var swing=input.swing;
                float overhead=input.overhead;
                var surface=cuts.Count>0?new CharFitSurface(before,body):null;
                foreach(var cut in cuts){
                    cut.Relax(posed,surface,compact);
                    cut.Shade(posed,before,desired);
                }
                if(padding!=null){
                    var support=new CharFitSurface(lower??posed,under);
                    padding.Settle(posed,support,overPlate,desired,swing,overhead);
                }
            }

            internal Vector3[] Apply(FrameData input,SkinnedMeshRenderer layer,Transform[] joints)
            {
                if(input.posed==null)return input.before;
                var before=input.before;
                var posed=input.posed;
                var desired=input.desired;
                var original=input.original;
                var root=layer.transform.worldToLocalMatrix;
                for(int i=0;i<bind.Length;i++)
                    skin[i]=root*joints[i].localToWorldMatrix*bind[i];
                foreach(var span in spans){
                    for(int i=span.first;i<span.limit;i++){
                        var delta=posed[i]-before[i];
                        output[i]=pattern[i];
                        normals[i]=baseNormals[i];
                        if(delta.sqrMagnitude<1e-16f)continue;
                        var inverse=Unskin(weights[i]);
                        var correction=inverse.MultiplyVector(delta);
                        normals[i]+=Vector3.ClampMagnitude(inverse.MultiplyVector(desired[i]-original[i]),2f);
                        output[i]+=Vector3.ClampMagnitude(correction,.48f);
                    }
                }
                mesh.vertices=output;
                mesh.normals=normals;
                return posed;
            }
        }

        readonly Drape[] drape=new Drape[Wardrobe.Groups];


        void ReleaseDrape()
        {
            for(int i=0;i<drape.Length;i++){
                drape[i]?.Release();
                drape[i]=null;
            }
        }

        Mesh GarmentMesh(int group)
        {
            drape[group]?.Release();
            drape[group]=null;
            var source=Kit.meshes[group];
            if(!source || Kit.unmaskedBody==null)return source;
            if(group==Wardrobe.VestGroup && !Kit.pieces.Exists(p=>p.def.id=="orange-pfd"))return source;
            drape[group]=new Drape(Kit,group,Detail==DetailProfile.Scene);
            return drape[group].mesh;
        }

        internal void FitDrape()
        {
            if(drape[0]==null)return;
            var posed=drape[0].Update(layers[0],joint);
            if(drape[Wardrobe.VestGroup]!=null && vest.enabled)
                drape[Wardrobe.VestGroup].Update(vest,joint,posed);
        }
    }
}
