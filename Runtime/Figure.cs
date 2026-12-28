using UnityEngine;
using UnityEngine.Rendering;

namespace PapaNov.Humagen
{
    // Rig in metres, facing +Z. Each limb is a three-joint chain. The two finger
    // joints per hand curl around a grip independently of the wrist.
    public sealed partial class Figure
    {
        enum J
        {
            Pelvis, Spine, Chest, Neck, Head,
            ShoulderL, ElbowL, WristL, ShoulderR, ElbowR, WristR,
            HipL, KneeL, AnkleL, HipR, KneeR, AnkleR,
            FingersL, TipsL, FingersR, TipsR,
            ThumbProximalL, ThumbIntermediateL, ThumbDistalL,
            IndexProximalL, IndexIntermediateL, IndexDistalL,
            MiddleProximalL, MiddleIntermediateL, MiddleDistalL,
            RingProximalL, RingIntermediateL, RingDistalL,
            LittleProximalL, LittleIntermediateL, LittleDistalL,
            ThumbProximalR, ThumbIntermediateR, ThumbDistalR,
            IndexProximalR, IndexIntermediateR, IndexDistalR,
            MiddleProximalR, MiddleIntermediateR, MiddleDistalR,
            RingProximalR, RingIntermediateR, RingDistalR,
            LittleProximalR, LittleIntermediateR, LittleDistalR,
            Count
        }
        static readonly int[] Parent={-1,0,1,2,3,2,5,6,2,8,9,0,11,12,0,14,15,
            7,17,10,19,
            7,21,22, 7,24,25, 7,27,28, 7,30,31, 7,33,34,
            10,36,37, 10,39,40, 10,42,43, 10,45,46, 10,48,49};
        public BodyRig Rig { get; }
        const float Tau=2*Mathf.PI;

        readonly Transform root;
        readonly Transform[] joint=new Transform[(int)J.Count];
        static readonly string[] SurfaceMaps={"SkinGrain","CutFolds","Textile","TextileSurface","Dermis0","Dermis1","DermalSurface"};
        readonly Material clothing;
        public Transform Root => root;
        public Vector3 Mouth => joint[(int)J.Head].TransformPoint(new Vector3(0,.06f,.10f)*Rig.Dims.HeadSize);
        public Vector3 Chest => joint[(int)J.Chest].position;

        public Figure(Transform parent, Build build) : this(parent, build, Wardrobe.Standard) { }

        public DetailProfile Detail { get; }

        internal Figure(Transform parent, Build build, string[] outfit, DetailProfile detail = DetailProfile.Scene, float armLift = 0, bool staged = false)
        {
            Detail=detail;
            Rig=new BodyRig(Build.Resolve(build));
            root=new GameObject("Character").transform;root.SetParent(parent,false);
            if(staged)root.gameObject.SetActive(false);
            for(int i=0;i<joint.Length;i++)
            {
                var t=new GameObject(((J)i).ToString()).transform;
                t.SetParent(Parent[i]<0?root:joint[Parent[i]],false);
                t.localPosition=Rig.Bind[i]-(Parent[i]<0?Vector3.zero:Rig.Bind[Parent[i]]);
                joint[i]=t;
            }

            clothing=new Material(Resources.Load<Shader>("Humagen/Figure")) {name="Clothing and skin"};
            // The face owns Dermis*. The body keeps its own HM08 atlas for the palms.
            foreach(string map in SurfaceMaps)clothing.SetTexture("_"+map,Resources.Load<Texture2D>("Humagen/"+(map.StartsWith("Derm")?"Body"+map:map)));
            clothing.SetFloat("_Sex",build.Sex);
            clothing.SetFloat("_Tone",Tone(Rig.Dims));
            clothing.SetFloat("_Fold",BodySurface.Fullness(Rig.Dims));
            clothing.SetFloat("_PalmFat",Mathf.Clamp01(.44f+.0342f*(build.BMI-24)-.39f*(2*build.Muscle-1)));
            clothing.SetFloat("_Age",Rig.Dims.Face.age);
            clothing.SetFloat("_Freckle",.5f+.5f*Rig.Dims.Face.cheekbones);
            BuildKey=build.Serialize()+(UseAssetHead?"|mh":"|loft");
            if(staged){
                // A pending fit owns its CPU data. Never publish a half-built
                // surface to the one-entry cache used by synchronous clients.
                Field=new BodyField(Rig);
                return;
            }
            Field=BodyField.For(Rig,BuildKey);
            clothing.SetVector("_NeckProfile",Field.Surface.NeckProfile);
            try
            {
                // Solve the hands while drafting the outfit. Mesh upload
                // normally consumes the result. Also join on a cache hit
                // or a failed draft, before handing off or disposing.
                if(UseAssetHead)Field.BeginHandContact();
                try{Wardrobe.Dress(this,outfit);}
                finally{Field.FinishHandContact();}
                JoinHead(build);
                Pose(armLift);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        SkinnedMeshRenderer Attach(string name,Mesh mesh)
        {
            var part=new GameObject(name);
            part.transform.SetParent(root,false);
            var renderer=part.AddComponent<SkinnedMeshRenderer>();
            renderer.rootBone=root;
            renderer.bones=joint;
            renderer.sharedMesh=mesh;
            renderer.sharedMaterial=clothing;
            renderer.quality=SkinQuality.Bone2;
            renderer.shadowCastingMode=ShadowCastingMode.On;
            renderer.updateWhenOffscreen=true;
            renderer.localBounds=new Bounds(Vector3.up*1.05f,new Vector3(3.3f,3.8f,3.3f));
            return renderer;
        }

        public void Dispose()
        {
            lateralCurl?.Dispose();
            lateralCurl=null;
            ReleaseHumanoid();
            Free(clothing);
            if(dermisChart)Free(dermisChart);
            ReleaseHead();
            ReleaseDrape();
            Kit?.actors.Remove(this);Wardrobe.Release(Kit);Kit=null;
            if(root)Free(root.gameObject);
        }

        internal static float Smooth(float a,float b,float x)
        {
            float t=Mathf.Clamp01((x-a)/(b-a));
            return t*t*(3-2*t);
        }
    }
}
