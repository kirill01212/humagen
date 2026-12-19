using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PapaNov.Humagen
{
    // HM08 has a common boundary on both sides of the neck. Preserve
    // separate UV charts, morph targets and renderer lifetimes.
    public sealed partial class Figure
    {
        // The frame of every head mesh, its bind poses and its rest positions.
        static readonly Vector3[] Bind=BodyRig.Pattern;
        SkinnedMeshRenderer body=>layers[0];
        bool headByBody,headHat;
        static readonly int NeckChart=Shader.PropertyToID("_NeckChart");

        // Translation of the rigid head from the head frame to this figure.
        internal static Vector3 HeadLift(BodyRig rig)=>rig.Bind[(int)J.Head]-Bind[(int)J.Head];

        // Transform the complete skull chart into figure space, then
        // apply the same inverse bind matrices and bones as the shoulders.
        // Scaling just the head bone also scales blended offsets on turns.
        internal Matrix4x4 HeadChart=>Matrix4x4.Translate(Rig.Bind[(int)J.Head])*
                Matrix4x4.Scale(Vector3.one*Rig.Dims.HeadSize)*Matrix4x4.Translate(-Bind[(int)J.Head]);
        void BindHead(Mesh mesh)
        {
            var chart=HeadChart;
            var bind=mesh.bindposes;
            for(int i=(int)J.Chest;i<=(int)J.Head;i++)bind[i]=Rig.Inverse[i]*chart;
            mesh.bindposes=bind;
        }

        void JoinHead(Build build)
        {
            Vector4 chart=Rig.Bind[(int)J.Head];
            chart.w=1/Rig.Dims.HeadSize;
            clothing.SetVector(NeckChart,chart);
            ReadSeam();
            headByBody=true;
            headHat=Kit.outfit.Has(Slot.Headwear);
            InstallHead(build.FittedFace(),headHat);
        }

        internal sealed class NeckJoin
        {
            public const int Count=BodySurface.ThroatSides;
            public readonly Vector3[] points=new Vector3[Count],normals=new Vector3[Count];
            public readonly BoneWeight[] weights=new BoneWeight[Count];
            public float registration;
        }

        readonly NeckJoin seam=new NeckJoin();
        void ReadSeam()
        {
            var mesh=body.sharedMesh;
            var v=mesh.vertices;
            int h=(int)J.Head;
            for(int j=0;j<NeckJoin.Count;j++)
                seam.points[j]=Bind[h]+(v[j]-Rig.Bind[h])/Rig.Dims.HeadSize;
            seam.registration=Field.Surface.NeckSize;
            Array.Copy(mesh.boneWeights,seam.weights,NeckJoin.Count);
            Array.Copy(mesh.normals,seam.normals,NeckJoin.Count);
        }

        void ReleaseHead()
        {

            if(headSkin)Free(headSkin.sharedMesh);
            if(headHairFilter)Free(headHairFilter.sharedMesh);
            if(headHair)Free(headHair.gameObject);
            if(faceMaterial)Free(faceMaterial);
            if(hairMaterial)Free(hairMaterial);

        }
    }
}
