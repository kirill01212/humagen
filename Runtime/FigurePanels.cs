using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // Evaluate joint angles after the IK pass. Each side retains its
        // own response while the opposite hand is reaching for the wheel.
        void PoseCloth(float dt)
        {
            float hipLeft=0,hipRight=0;
            for(int s=-1;s<=1;s+=2){
                float Flex(int i){
                    var a=joint[i].position;var b=joint[i+1].position;var c=joint[i+2].position;
                    return Vector3.Angle(b-a,c-b);
                }
                int arm=(int)Shoulder(s);
                float rise=joint[(int)J.Chest].InverseTransformDirection(
                    (joint[arm+1].position-joint[arm].position).normalized).y;
                SetShape(s<0?"Cloth.Bend.L":"Cloth.Bend.R",100*Smooth(15,118,Flex(arm)));
                SetShape(s<0?"Cloth.Lift.L":"Cloth.Lift.R",100*Smooth(-.13f,.86f,rise));
                SetShape(s<0?"Woodland.Lift.L":"Woodland.Lift.R",100*Smooth(-.13f,.86f,rise));
                SetShape(s<0?"Woodland.Drop.L":"Woodland.Drop.R",100*Mathf.Clamp01(-Mathf.Asin(Mathf.Clamp(rise,-1,1))*Mathf.Rad2Deg/81f));
                var thigh=joint[0].InverseTransformDirection(joint[(int)Hip(s)+1].position-joint[(int)Hip(s)].position);
                float angle=Mathf.Atan2(thigh.z,-thigh.y)*Mathf.Rad2Deg;
                if(s<0)hipLeft=angle;else hipRight=angle;
                float knee=Flex((int)Hip(s));
                SetShape(s<0?"Dive.Hip.L":"Dive.Hip.R",100*Smooth(48,104,angle));
                SetShape(s<0?"Dive.Knee.L":"Dive.Knee.R",100*Smooth(61,122,knee));
                SetShape(s<0?"Woodland.Hip.L":"Woodland.Hip.R",100*Smooth(32,95,angle));
                SetShape(s<0?"Woodland.Elbow.L":"Woodland.Elbow.R",100*Smooth(15,118,Flex(arm)));
                SetShape(s<0?"Woodland.Knee.L":"Woodland.Knee.R",100*Smooth(22,109,knee));
                SetShape(s<0?"Cloth.Knee.L":"Cloth.Knee.R",100*Smooth(22,109,knee));
                SetShape(s<0?"Cloth.Calf.L":"Cloth.Calf.R",100*Smooth(93,115,knee));
            }
            var axis=joint[0].InverseTransformDirection(joint[(int)J.Chest].up);
            OffshorePose(hipLeft,hipRight,Mathf.Atan2(axis.z,axis.y)*Mathf.Rad2Deg);
        }


        internal sealed partial class Tailor
        {
            // UV3.xy in metres along the warp and weft. zw in metres
            // to the nearest vertical and horizontal edges of a patch.
            readonly List<Vector4> cloth=new List<Vector4>();
            int firstPanel=int.MaxValue;
            enum Textile { Knit=20, Shell, Foam, Rib, Zip, Web, Acetal, Nickel, Pique, Flap, Twill, Sole, Lace, Neoprene, Woodland, Equipment, Thermal }
            static readonly Color Ink=Dye(0x1d272b),Binding=Dye(0x314246),Oxide=Dye(0xb14f29),
                Khaki=Dye(0x887b5b),Mist=Dye(0xb8b5a0),Brass=Dye(0x97836a,.67f),
                Enamel=Dye(0x435259,.48f),JerseyBlue=Dye(0x335265),Storm=Dye(0x535e52);

            // Each panel has a skin side and a lining. Boundary cancellation
            // also finds the inner loops of a collar, a pocket and a buckle.
            readonly struct Stitch
            {
                public readonly Vector3 p,n;
                public readonly BoneWeight w;
                public Stitch(Vector3 p,Vector3 n,BoneWeight w){this.p=p;this.n=n;this.w=w;}
                public Stitch Raise(float d)=>new Stitch(p+d*n,n,w);
                public static Stitch Between(Stitch a,Stitch b,float t)
                {
                    var wa=a.w;var wb=b.w;
                    if(wa.boneIndex0==wb.boneIndex0 && wa.boneIndex1==wb.boneIndex1)
                        wa=Pair((J)wa.boneIndex0,(J)wa.boneIndex1,Mathf.Lerp(wa.weight1,wb.weight1,t));
                    else if(wa.boneIndex0==wb.boneIndex1 && wa.boneIndex1==wb.boneIndex0)
                        wa=Pair((J)wa.boneIndex0,(J)wa.boneIndex1,Mathf.Lerp(wa.weight1,wb.weight0,t));
                    else if(t>.5f)wa=wb;
                    return new Stitch(Vector3.Lerp(a.p,b.p,t),Vector3.Lerp(a.n,b.n,t).normalized,wa);
                }
            }

            readonly Dictionary<(int,int),bool> outline=new Dictionary<(int,int),bool>();
            int StitchPair(Stitch top,float gauge,Color dye,Textile surface,Vector4 uv,float panel=0,float chartWeight=1,float dark=.49f)
            {
                int start=vertices.Count;
                firstPanel=Math.Min(firstPanel,start);
                while(cloth.Count<start)cloth.Add(Vector4.zero);
                FinishRange(start,0);
                for(int i=0;i<2;i++){
                    vertices.Add(i==0?top.p:top.p-gauge*top.n);
                    regions.Add(Resolved);weights.Add(top.w);colors.Add(i==0?dye:Shade(dye,dark));
                    cloth.Add(uv);
                    detail.Add(new Vector4(panel,i,(int)surface,chartWeight));
                }
                return start;
            }

            // Bake paired offsets once per kit. Moving the return with its
            // corresponding outside vertex preserves the edge thickness.
            void ClothShapes(Mesh mesh,int group)
            {
                if(firstPanel==int.MaxValue)return;
                DiveShapes(mesh);
                WoodlandShapes(mesh);
                OffshoreShapes(mesh,group);
                void Bake(string name,int side,int mode){
                    Array.Clear(shape,0,shape.Length);
                    bool any=false;
                    for(int i=firstPanel;i+1<detail.Count;i++){
                        var d=detail[i];
                        if(d.z<20 || d.z>=33 || d.y!=0)continue;
                        Vector3 p=vertices[i];
                        float y=rig.PatternY(p.y),depth=0;
                        var uv=cloth[i];
                        if(mode==0 && d.x==3 && side*p.x>0){
                            float t=uv.y-.22f;
                            depth=.00165f*Bell(t,.073f)*Mathf.Sin(128*t+34*uv.x);
                        }
                        if(mode==1 && d.x>=2 && side*p.x>0){
                            float t=uv.y-(d.x==3?.338f:.045f);
                            depth=.0038f*Bell(t,.053f)*(.75f+.25f*Mathf.Cos(uv.x*48));
                        }
                        if(mode==2 && d.z==(int)Textile.Twill && side*p.x>0){
                            depth=.00068f*Bell(y-.659f,.028f)*Mathf.Sin((y-.609f)*172+p.z*14);
                        }
                        if(mode==3){
                            // Press the lower pad towards the belt along the
                            // side seams. Webbing, buckle and tabs ride with it.
                            float w=Bell(y-1.148f,.056f)*Smooth(.056f,.16f,Mathf.Abs(p.x));
                            shape[i]=shape[i+1]=new Vector3(-p.x*.009f,0,-p.z*.006f)*w;
                            any=true;
                        }
                        if(Mathf.Abs(depth)>1e-6f){
                            shape[i]=shape[i+1]=(vertices[i]-vertices[i+1]).normalized*depth;
                            any=true;
                        }
                        i++;
                    }
                    if(any)mesh.AddBlendShapeFrame(name,100,shape,null,null);
                }
                if(group==Wardrobe.VestGroup){Bake("Cloth.Webbing",0,3);return;}
                var tee=Worn(Slot.Shirt);
                bool coat=Worn(Slot.Jacket)!=null;
                bool full=coat || tee!=null && (tee.parts&GarmentParts.Long)!=0;
                for(int s=-1;s<=1;s+=2){
                    if(full)Bake(s<0?"Cloth.Bend.L":"Cloth.Bend.R",s,0);
                    if(tee!=null || coat)Bake(s<0?"Cloth.Lift.L":"Cloth.Lift.R",s,1);
                    if(Worn(Slot.Trousers)?.pattern==true){
                        Bake(s<0?"Cloth.Knee.L":"Cloth.Knee.R",s,2);
                        // Both a full calf and a close trouser opening
                        // compress the back of the leg at full knee flexion.
                        float pad=Mathf.Max(Smooth(1.03f,1.19f,rig.LegGirth),
                            .36f*Smooth(1.03f,.94f,rig.LegGirth));
                        if(pad>0){
                            Array.Clear(shape,0,shape.Length);
                            for(int j=0;j<firstPanel;j++){
                                var p=vertices[j];
                                if(p.x*s<0)continue;
                                float y=rig.PatternY(p.y);
                                float muscle=Smooth(.18f,.31f,y)*(1-Smooth(.39f,.48f,y));
                                float pressure=pad*muscle*Smooth(.036f,-.045f,p.z);
                                // Lateral displacement of the medial calf
                                // belongs to a deep bend, not to standing.
                                float roll=Smooth(1.018f,1.18f,rig.LegGirth)*Smooth(.120f,.045f,s*p.x/rig.HipScale)*Bell(y-.390f,.093f);
                                shape[j]=new Vector3(.033f*s*Smooth(.126f,.06f,s*p.x),0,.039f)*pressure+Vector3.right*(s*.005f*roll);
                            }
                            mesh.AddBlendShapeFrame(s<0?"Cloth.Calf.L":"Cloth.Calf.R",100,shape,null,null);
                        }
                    }
                }
            }

            void Face(int a,int b,int c,Wardrobe.FaceRole role)
            {
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
            }

            void Edge(int a,int b)
            {
                if(!outline.Remove((b,a)))outline.Add((a,b),true);
            }

            void Slice(int a,int b,int c)
            {
                Face(a,b,c,Wardrobe.FaceRole.Outside);
                Face(a+1,c+1,b+1,Wardrobe.FaceRole.Lining);
                Edge(a,b);Edge(b,c);Edge(c,a);
            }

            void Swatch(int a,int b,int c,int d)
            {
                if((vertices[a]-vertices[c]).sqrMagnitude<(vertices[b]-vertices[d]).sqrMagnitude)
                {Slice(a,b,c);Slice(c,d,a);}
                else{Slice(a,b,d);Slice(b,c,d);}
            }

            void BindEdges()
            {
                foreach(var (a,b) in outline.Keys){
                    Face(a,a+1,b,Wardrobe.FaceRole.Edge);
                    Face(b,a+1,b+1,Wardrobe.FaceRole.Edge);
                }
                outline.Clear();
            }

            // Sampling convention is left to right, then bottom to top.
            // A panel may be curved or tapered, and carries its own lining.
            void Patch(int nx,int ny,Func<float,float,Stitch> point,float gauge,Color color,
                       Textile surface,float width,float height)
            {
                int start=vertices.Count,stride=2*(nx+1);
                for(int i=0;i<=ny;i++)
                for(int j=0;j<=nx;j++){
                    float u=(float)j/nx,v=(float)i/ny;
                    int k=StitchPair(point(u,v),gauge,color,surface,
                        new Vector4(u*width,v*height,Mathf.Min(u,1-u)*width,Mathf.Min(v,1-v)*height));
                    if(i==0 || j==0)continue;
                    Swatch(k-2-stride,k-stride,k,k-2);
                }
                BindEdges();
            }

            void Stud(Stitch c,float radius,float gauge,Color color,Textile finish)
            {
                var right=Vector3.Cross(Vector3.up,c.n).normalized;
                var up=Vector3.Cross(c.n,right);
                int centre=StitchPair(c,gauge,color,finish,Vector4.one*radius);
                const int count=8;
                for(int j=0;j<count;j++){
                    float a=Tau*j/count;
                    var delta=radius*(Mathf.Cos(a)*right+Mathf.Sin(a)*up);
                    StitchPair(new Stitch(c.p+delta-c.n*.0005f,c.n,c.w),gauge,color,finish,
                        new Vector4(delta.x,delta.y,0,0));
                }
                for(int j=0;j<count;j++)Slice(centre,centre+2+2*j,centre+2+2*((j+1)%count));
                BindEdges();
            }
        }
    }
}
