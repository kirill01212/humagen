using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        static readonly string[] FaceMaps={"Dermis0","Dermis1","DermalSurface","SkinGrain","SkinMicro","FaceField","HairLocks"};
        static readonly int EyeMotion=Shader.PropertyToID("_EyeMotion"),Gaze=Shader.PropertyToID("_Gaze"),
            EyeRight=Shader.PropertyToID("_EyeRight"),EyeUp=Shader.PropertyToID("_EyeUp"),
            HeadCentre=Shader.PropertyToID("_HeadCentre"),TailOffset=Shader.PropertyToID("_TailOffset");
        SkinnedMeshRenderer headSkin;
        MeshRenderer headHair;
        MeshFilter headHairFilter;
        Material faceMaterial;
        Material hairMaterial;
        Texture2D dermisChart;
        float[] chartPixels;
        ushort[] chartHalf;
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
            dermisChart=new Texture2D(Tailor.ChartSize,Tailor.ChartSize,TextureFormat.RGBAHalf,false,true){
                name="HM08 diffusion",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            faceMaterial.SetTexture("_DermisChart",dermisChart);
            hairMaterial=new Material(faceMaterial){name="Hair surface"};
            hairMaterial.EnableKeyword("HUMAGEN_COMPACT_HAIR");
        }

        public FaceSpec CurrentFace=>headData.spec;
        public void SetFace(FaceSpec input)
        {
            InstallHead(input,Kit.outfit.Has(Slot.Headwear));
        }

        static int EffectiveMsaa(){
            var pipeline=GraphicsSettings.currentRenderPipeline;
            if(pipeline!=null){
                var field=pipeline.GetType().GetField("m_MSAAValue",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                if(field!=null)return (int)field.GetValue(pipeline);
                var prop=pipeline.GetType().GetProperty("msaaSampleCount");
                if(prop!=null)return (int)prop.GetValue(pipeline);
            }
            return QualitySettings.antiAliasing;
        }

        internal void InstallHead(FaceSpec input,bool cap)
        {
            int count=4*Tailor.ChartSize*Tailor.ChartSize;
            chartPixels??=new float[count];
            chartHalf??=new ushort[count];
            // headBind converts head bind space into the local space of the
            // Head bone, including the HeadSize scale.
            var headBind=Rig.Inverse[(int)J.Head]*HeadChart;
            var data=Tailor.BuildFace(input,cap,Detail,seam,headBind,
                faceMaterial?null:LoadFaceMaterials,chartPixels);
            BindHead(data.mesh);
            for (int i=0;i<count;i++) chartHalf[i]=Mathf.FloatToHalf(chartPixels[i]);
            dermisChart.SetPixelData(chartHalf,0);
            dermisChart.Apply(false,false);
            // A new hairstyle or facial morph can change the vertex count.
            // A fresh renderer avoids reusing skinned buffers in a second
            // camera render before Unity's next frame.
            if(headSkin){
                headSkin.enabled=false;
                Free(headSkin.sharedMesh);
                Free(headSkin.gameObject);
            }
            if(headHairFilter){
                Free(headHairFilter.sharedMesh);
                Free(headHair.gameObject);
                headHair=null;headHairFilter=null;
            }
            headSkin=Attach("Face",data.mesh);
            headSkin.sharedMaterial=faceMaterial;
            if(data.hairMesh!=null){
                var hairGo=new GameObject("Hair");
                hairGo.transform.SetParent(HeadBone,false);
                hairGo.transform.localPosition=Vector3.zero;
                hairGo.transform.localRotation=Quaternion.identity;
                hairGo.transform.localScale=Vector3.one;
                headHairFilter=hairGo.AddComponent<MeshFilter>();
                headHairFilter.sharedMesh=data.hairMesh;
                headHair=hairGo.AddComponent<MeshRenderer>();
                headHair.sharedMaterial=hairMaterial;
                headHair.shadowCastingMode=headSkin.shadowCastingMode;
                headHair.receiveShadows=headSkin.receiveShadows;
            }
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
            if(hairMaterial)Apply(hairMaterial);
            float hashedAlpha=EffectiveMsaa()<=1?1f:0f;
            faceMaterial.SetFloat("_HashedAlpha",hashedAlpha);
            if(hairMaterial)hairMaterial.SetFloat("_HashedAlpha",hashedAlpha);
            int rgb=input.skinRGB;
            var skin=new Vector4((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,1);
            faceMaterial.SetVector("_LipBase",new Vector4(skin.x,skin.y,skin.z,input.lipTint));
            void Neck(Material m){
                m.SetVector("_NeckSkin",skin);
                m.SetFloat("_Freckle",freckle);
            }
            Neck(clothing);
            AdvanceFace(0);
        }
    }
}
