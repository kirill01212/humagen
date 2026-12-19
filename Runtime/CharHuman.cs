using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    // HM08 geometry and blend targets converted from MakeHuman CC0 data.
    // All figures share the immutable topology, not their morphed positions.
    // Human.bytes is shared with the face (FaceHuman.cs). The body reads only
    // the common prefix: topology, UV, both bases and the eight macro targets.
    // The facial targets that follow belong to the generated head.
    internal sealed class BodyHuman
    {
        internal sealed class Source
        {
            public readonly ushort[] quads,corners;
            public readonly Vector2[] uv;
            public readonly Vector3[] male,female;
            public readonly short[][] macro=new short[8][];
            public Source()
            {
                var raw=Resources.Load<TextAsset>("Humagen/Human").bytes;
                int offset=0;
                T[] Read<T>(int count) where T:struct
                {
                    var array=new T[count];
                    var bytes=MemoryMarshal.AsBytes(array.AsSpan());
                    raw.AsSpan(offset,bytes.Length).CopyTo(bytes);
                    offset+=bytes.Length;
                    return array;
                }
                int[] header=Read<int>(3);
                int n=header[0];
                quads=Read<ushort>(4*header[1]);corners=Read<ushort>(quads.Length);
                var packed=Read<ushort>(2*header[2]);
                uv=new Vector2[header[2]];
                for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(packed[i*2],packed[i*2+1])/65535;
                male=Read<Vector3>(n);
                for(int i=0;i<4;i++)macro[i]=Read<short>(3*n);
                female=Read<Vector3>(n);
                for(int i=4;i<8;i++)macro[i]=Read<short>(3*n);
                // 1 235 488 bytes for HM08 v1. The facial block follows.
                if(n!=13380 || offset!=1235488 || offset>raw.Length)throw new FormatException("HM08 body prefix");
            }
        }
        internal static readonly Source Data=new Source();
        internal readonly Vector3[] p=new Vector3[Data.male.Length];
        public BodyHuman(in Dims d)
        {
            float sex=d.Sex, bmi=d.Mass/(d.Height*d.Height);
            float muscle=(d.Muscle-.5f)*2, mass=(bmi-24f)/(bmi<24?7:12);
            for(int i=0;i<p.Length;i++){
                Vector3 a=Data.male[i],b=Data.female[i];
                a=(a-new Vector3(0,9.3003f,.51f))*.101f+Vector3.up*1.78f;
                b=(b-new Vector3(0,7.8643f,.42f))*.107f+Vector3.up*1.78f;
                p[i]=Vector3.LerpUnclamped(a,b,sex);
            }
            void Dense(int key,float w)
            {
                var delta=Data.macro[key];
                for(int i=0,j=0;i<p.Length;i++,j+=3)
                    p[i]+=new Vector3(delta[j],delta[j+1],delta[j+2])*(w*.00001f);
            }
            for(int k=0;k<2;k++){
                float w=k==0?1-sex:sex;
                if(w<=0)continue;
                Dense(4*k+(muscle>0?1:0),Mathf.Abs(muscle)*w*.44f);
                Dense(4*k+(mass>0?3:2),Mathf.Abs(mass)*w*.61f);
            }
        }
    }
}
