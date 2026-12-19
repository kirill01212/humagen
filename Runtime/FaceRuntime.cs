using System;
using System.IO;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        static readonly string[] FaceMaps={"Dermis0","Dermis1","DermalSurface","SkinGrain","SkinMicro","FaceField","HairLocks"};
        static readonly int EyeMotion=Shader.PropertyToID("_EyeMotion"),Gaze=Shader.PropertyToID("_Gaze"),
            EyeRight=Shader.PropertyToID("_EyeRight"),EyeUp=Shader.PropertyToID("_EyeUp"),
            HeadCentre=Shader.PropertyToID("_HeadCentre"),TailOffset=Shader.PropertyToID("_TailOffset");
        SkinnedMeshRenderer headSkin;
        Material faceMaterial;
        Texture2D dermisChart;
        float[] chartPixels;
        HeadData headData;
        float faceClock,blink;
        Vector3 target,lag,velocityTail,tail;
        Vector4 gaze;
        Transform HeadBone=>joint[(int)J.Head];
        void LoadFaceMaterials()
        {
            faceMaterial=new Material(Resources.Load<Shader>("Humagen/Face")){name="Facial surface"};
            foreach(string name in FaceMaps)faceMaterial.SetTexture("_"+name,Resources.Load<Texture2D>("Humagen/"+name));
            var grain=faceMaterial.GetTexture("_SkinGrain");
            clothing.SetTexture("_SkinGrain",grain);
            dermisChart=new Texture2D(Tailor.ChartSize,Tailor.ChartSize,TextureFormat.RGBAFloat,false,true){
                name="HM08 diffusion",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            faceMaterial.SetTexture("_DermisChart",dermisChart);
        }

        public FaceSpec CurrentFace=>headData.spec;
        public void SetFace(FaceSpec input)
        {
            InstallHead(input,Kit.outfit.Has(Slot.Headwear));
        }

        internal void InstallHead(FaceSpec input,bool cap)
        {
            chartPixels??=new float[4*Tailor.ChartSize*Tailor.ChartSize];
            var data=Tailor.BuildFace(input,cap,Detail,seam,
                faceMaterial?null:LoadFaceMaterials,chartPixels);
            BindHead(data.mesh);
            dermisChart.SetPixelData(chartPixels,0);
            dermisChart.Apply(false,false);
            // A new hairstyle or facial morph can change the vertex count.
            // A fresh renderer avoids reusing skinned buffers in a second
            // camera render before Unity's next frame.
            if(headSkin){
                headSkin.enabled=false;
                Free(headSkin.sharedMesh);
                Free(headSkin.gameObject);
            }
            headSkin=Attach("Face",data.mesh);
            headSkin.sharedMaterial=faceMaterial;
            resetTail = headData == null || headData.spec.hair != data.spec.hair;
            headData=data;
            float freckle=Tailor.Grain(input.skinRGB^(int)(1000*input.eyeSpacing));
            void Apply(Material m){
                m.SetFloat("_Sex",input.sex);m.SetFloat("_Age",input.age);
                m.SetFloat("_Freckle",freckle);
                m.SetFloat("_LipAxis",data.rest[468].y);
                // Millimetres in the same bind chart as the procedural detail.
                void Landmarks(string key,Vector3 a,Vector3 b){
                    m.SetVector(key,new Vector4(a.x,a.y-1.54f,b.x,b.y-1.54f)*1000);
                }
                Landmarks("_Sockets",data.centres[0],data.centres[1]);
                Landmarks("_Wings",data.rest[288],data.rest[7057]);
                Landmarks("_Corners",data.rest[379],data.rest[7139]);
                m.SetFloat("_Curl",input.hair==HairStyle.Curls?1:0);
            }
            clothing.SetFloat("_Age",input.age);
            Apply(faceMaterial);
            int rgb=input.skinRGB;
            var skin=new Vector4((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,1);
            void Neck(Material m){
                m.SetVector("_NeckSkin",skin);
                m.SetFloat("_Freckle",freckle);
            }
            Neck(clothing);
            AdvanceFace(0);
        }
    }
}
