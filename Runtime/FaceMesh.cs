using System.Collections.Generic;
using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: InternalsVisibleTo("PapaNov.Humagen.Tests")]

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed class HeadData
        {
            internal FaceSpec spec;
            internal Mesh mesh;
            internal Mesh hairMesh;
            internal int skinCount,skinIndices;

            internal Vector3[] rest,centres;
            internal float[] depth;
        }

        sealed partial class Tailor
        {
            // Original HM08 boundary and harmonic throat domain.
            internal static readonly int[] Border={757, 759, 760, 822, 1503, 1501, 1500, 1499, 1498, 846, 852, 1045, 1017, 858, 7709, 7737, 7563, 7557, 8182, 8183, 8184, 8185, 8187, 7533, 7479, 7478, 7476, 7491, 7489, 7488, 7496, 7631, 7630, 10359, 7512, 7509, 7526, 7510, 7508, 797, 793, 795, 814, 794, 798, 3691, 928, 929, 777, 769, 770, 772};
            internal static float Grain(int seed)
            {
                uint a=(uint)seed*0x9e3779b9;
                a=(a^(a>>16))*0x7feb352d;
                return (a^(a>>15))*(1f/4294967296f);
            }

            // Main-thread binding of the native AtelierFace solver. The import boundary
            // uses flat arrays of values. There are no retained Mono pointers.
#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL links the same solver statically, built from source with Emscripten.
            const string Library="__Internal";
#else
            const string Library="AtelierFace";
#endif
            [StructLayout(LayoutKind.Sequential)]
            struct Sizes {internal int vertices,indices,skinCount,skinIndices;}
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Load(byte[] body,int length,byte[] bases,int size,int stride,int neck,int head);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern IntPtr WLF_Sculpt(ref FaceSpec spec,int groomed,int hat);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Join(IntPtr build,Vector3[] neck,BoneWeight[] binding,Vector3[] normals,int count,float registration);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Eyes(IntPtr build);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Groom(IntPtr build,out Sizes sizes);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern void WLF_Copy(IntPtr build,IntPtr vertex,int[] indices,
                IntPtr weights,IntPtr rest,IntPtr before,int[] source,int[] map,IntPtr centres,float[] depth);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Normals(IntPtr build);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern int WLF_Dermis(IntPtr build,[Out] float[] chart,int size);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern void WLF_Pose(IntPtr build,int half,IntPtr delta,IntPtr normals);
            [DllImport(Library, CallingConvention=CallingConvention.Cdecl)] static extern void WLF_Free(IntPtr build);

            // Unity copies each range synchronously. Reuse the staging arrays
            // when a slider moves. Each result keeps independent rest data.
            sealed class Staging
            {
                public const int Stride=84;
                public byte[] vertex;
                public readonly VertexAttributeDescriptor[] layout={
                    new(VertexAttribute.Position),new(VertexAttribute.Normal),
                    new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                    new(VertexAttribute.TexCoord0),new(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
                    new(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4),new(VertexAttribute.TexCoord3)
                };
                readonly GCHandle[] pins=new GCHandle[7];
                int count;
                public IntPtr Pin(Array array){
                    if(array==null)return IntPtr.Zero;
                    var pin=GCHandle.Alloc(array,GCHandleType.Pinned);
                    pins[count++]=pin;
                    return pin.AddrOfPinnedObject();
                }
                public void Release(){while(count>0)pins[--count].Free();}
                public int[] index,source;
                public readonly Matrix4x4[] inverse=new Matrix4x4[Bind.Length];
                public Staging(Human.Source data){
                    if(WLF_Load(data.body,data.body.Length,data.bases,data.bases.Length,
                        Marshal.SizeOf<FaceSpec>(),(int)J.Neck,(int)J.Head)==0)
                        throw new FormatException("HM08 load or binding mismatch");
                    for(int i=0;i<inverse.Length;i++)inverse[i]=Matrix4x4.Translate(-Bind[i]);
                }
                public void Reserve(Sizes s){
                    if(vertex==null || vertex.Length<s.vertices*Stride)
                        vertex=new byte[Mathf.NextPowerOfTwo(s.vertices)*Stride];
                    if(index==null || index.Length<s.indices)index=new int[Mathf.NextPowerOfTwo(s.indices)];
                    if(source==null || source.Length<s.skinCount)source=new int[s.skinCount];
                }
            }
            static Staging staging;

            // The rigid hair mesh rides the Head bone without skinning.
            // 12+4+4+8+8+4 = 40 bytes per vertex, UInt16 indices.
            internal static readonly VertexAttributeDescriptor[] CompactHairLayout={
                new(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new(VertexAttribute.Normal,VertexAttributeFormat.SNorm8,4),
                new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,4),
                new(VertexAttribute.TexCoord1,VertexAttributeFormat.Float16,4),
                new(VertexAttribute.TexCoord2,VertexAttributeFormat.SNorm8,4),
            };

            [StructLayout(LayoutKind.Sequential)]
            internal struct CompactHairVertex
            {
                public Vector3 pos;
                public sbyte nx,ny,nz,nw;
                public Color32 color;
                public ushort d0,d1,d2,d3;
                public ushort a0,a1,a2,a3;
                public sbyte t0,t1,t2,t3;
            }

            // Full 84-byte WLF_Copy stream, in head bind space.
            [StructLayout(LayoutKind.Sequential)]
            struct RawVertex
            {
                public Vector3 point,normal;
                public Color32 color;
                public Vector3 rest;
                public Vector4 detail,anatomy;
                public Vector3 coarse;
            }

            static sbyte ToSNorm8(float v)=> (sbyte)Mathf.Clamp(Mathf.RoundToInt(v*127f),-127,127);

            // Partial view of the WLF_Copy stream, in head bind space.
            [StructLayout(LayoutKind.Explicit, Size=Staging.Stride)]
            struct GroomVertex
            {
                [FieldOffset(8)] public float z;
                [FieldOffset(36)] public float restZ; // TEXCOORD0.z
                [FieldOffset(48)] public float kind;  // TEXCOORD1.z
                [FieldOffset(68)] public float guide; // TEXCOORD2.w
                public bool Loose => guide<0 && kind>=8 && kind<=8.25f;
            }

            static void FitPonytail(byte[] buffer, Sizes size)
            {
                var bytes=buffer.AsSpan(0,Staging.Stride*size.vertices);
                var v=MemoryMarshal.Cast<byte,GroomVertex>(bytes);
                float back=float.PositiveInfinity, front=float.NegativeInfinity;
                for(int i=0;i<size.skinCount;i++) back=Mathf.Min(back,v[i].z);
                for(int i=size.skinCount;i<v.Length;i++)
                    if(v[i].kind==8.25f && v[i].Loose) front=Mathf.Max(front,v[i].z);
                if(!float.IsFinite(front) || !float.IsFinite(back)) return;

                // Keep the inner lip 1.5 mm behind the scalp. Translate the
                // whole bundle so the tie still grips every lock. The roots
                // extend inward from the tie and stay seated in the scalp.
                float shift=back-.0015f-front;
                for(int i=size.skinCount;i<v.Length;i++){
                    if(!v[i].Loose) continue;
                    v[i].z+=shift;
                    v[i].restZ+=shift;
                }
            }

            public const int ChartSize=256;
            public static HeadData BuildFace(FaceSpec spec,bool cap,DetailProfile detail,NeckJoin neck,
                Matrix4x4 headBind,Action loadMaterials=null,float[] chart=null)
            {
                spec.Validate();
                var data=Human.Data;
                var buf=staging??=new Staging(data);
                IntPtr build=IntPtr.Zero;
                Sizes s=default;
                void Construct(){
                    build=WLF_Sculpt(ref spec,detail==DetailProfile.Scene?2:1,cap?1:0);
                    if(build==IntPtr.Zero)throw new InvalidOperationException("Could not sculpt HM08");
                    if(WLF_Join(build,neck.points,neck.weights,neck.normals,NeckJoin.Count,neck.registration)==0)throw new InvalidOperationException("Face skin");
                    if(WLF_Eyes(build)==0)throw new InvalidOperationException("Eyelids");
                    if(WLF_Groom(build,out s)==0)throw new InvalidOperationException("Groom");
                }
                try{
                    // Both paths enter after validation and load the same
                    // resources. The first build overlaps CPU-only work with
                    // Unity's main-thread texture reads. Always join before
                    // releasing the builder or installing the mesh.
                    // WebGL has no worker threads. Sculpt first, then load.
                    if(loadMaterials==null)Construct();
#if UNITY_WEBGL && !UNITY_EDITOR
                    else{Construct();loadMaterials();}
#else
                    else{
                        var pending=Task.Run(Construct);
                        try{loadMaterials();}
                        finally{pending.GetAwaiter().GetResult();}
                    }
#endif
                    buf.Reserve(s);
                    int n=s.vertices;
                    var head=new HeadData{spec=spec,skinCount=s.skinCount,skinIndices=s.skinIndices,
                        rest=new Vector3[data.nodes],centres=new Vector3[2],depth=new float[2]};
                    var bindingOut=new BoneWeight[n];
                    if(WLF_Normals(build)==0)throw new InvalidOperationException("Face normals");
                    if(chart!=null && (chart.Length!=4*ChartSize*ChartSize || WLF_Dermis(build,chart,ChartSize)==0))
                        throw new InvalidOperationException("Face diffusion chart");
                    WLF_Copy(build,buf.Pin(buf.vertex),buf.index,buf.Pin(bindingOut),buf.Pin(head.rest),
                        IntPtr.Zero,buf.source,null,buf.Pin(head.centres),head.depth);
                    if(spec.hair==HairStyle.Ponytail) FitPonytail(buf.vertex,s);
                    // Blendshape deltas arrive in original vertex order.
                    // Solve them before the split reindexes everything.
                    var deltas=new Vector3[2*n];var deltasNormals=new Vector3[2*n];
                    var dp0=buf.Pin(deltas);var dn0=buf.Pin(deltasNormals);
                    for(int frame=0;frame<2;frame++)
                        WLF_Pose(build,1-frame,dp0+frame*n*Marshal.SizeOf<Vector3>(),
                            dn0+frame*n*Marshal.SizeOf<Vector3>());
                    // Split into the skinned head (skin, eyes, lashes, brows,
                    // bristle and the beard part on the neck) and the rigid
                    // 40-byte hair mesh (kind >= 7.5, 100% bound to Head).
                    var raw=new RawVertex[n];
                    MemoryMarshal.Cast<byte,RawVertex>(buf.vertex.AsSpan(0,Staging.Stride*n)).CopyTo(raw);
                    var hairTris=new List<int>(s.indices);
                    var skinTris=new List<int>(s.indices/2);
                    var skinMap=new int[n];var rigidMap=new int[n];
                    Array.Fill(skinMap,-1);Array.Fill(rigidMap,-1);
                    var skinVerts=new List<RawVertex>(16384);
                    var skinWeights=new List<BoneWeight>(16384);
                    var skinD0=new List<Vector3>(16384);var skinDN0=new List<Vector3>(16384);
                    var skinD1=new List<Vector3>(16384);var skinDN1=new List<Vector3>(16384);
                    var hairVerts=new List<CompactHairVertex>(n);
                    int headBone=(int)J.Head;
                    int GetSkin(int orig){
                        int m=skinMap[orig];
                        if(m>=0)return m;
                        m=skinVerts.Count;skinMap[orig]=m;
                        skinVerts.Add(raw[orig]);skinWeights.Add(bindingOut[orig]);
                        skinD0.Add(deltas[orig]);skinDN0.Add(deltasNormals[orig]);
                        skinD1.Add(deltas[n+orig]);skinDN1.Add(deltasNormals[n+orig]);
                        return m;
                    }
                    int GetHair(int orig){
                        int m=rigidMap[orig];
                        if(m>=0)return m;
                        m=hairVerts.Count;rigidMap[orig]=m;
                        var rv=raw[orig];
                        hairVerts.Add(new CompactHairVertex{
                            pos=headBind.MultiplyPoint3x4(rv.point),
                            nx=ToSNorm8(rv.normal.x),ny=ToSNorm8(rv.normal.y),
                            nz=ToSNorm8(rv.normal.z),nw=0,color=rv.color,
                            d0=Mathf.FloatToHalf(rv.detail.x),d1=Mathf.FloatToHalf(rv.detail.y),
                            d2=Mathf.FloatToHalf(rv.detail.z),d3=Mathf.FloatToHalf(rv.detail.w),
                            a0=Mathf.FloatToHalf(rv.anatomy.x),a1=Mathf.FloatToHalf(rv.anatomy.y),
                            a2=Mathf.FloatToHalf(rv.anatomy.z),a3=Mathf.FloatToHalf(rv.anatomy.w),
                            t0=ToSNorm8(rv.coarse.x),t1=ToSNorm8(rv.coarse.y),
                            t2=ToSNorm8(rv.coarse.z),t3=0,
                        });
                        return m;
                    }
                    for(int k=0;k<s.indices;k+=3){
                        int a=buf.index[k],b=buf.index[k+1],c=buf.index[k+2];
                        bool Rigid(int i){
                            var bw=bindingOut[i];
                            return raw[i].detail.z>=7.5f &&
                                ((bw.boneIndex0==headBone&&bw.weight0>=0.999f) ||
                                 (bw.boneIndex1==headBone&&bw.weight1>=0.999f));
                        }
                        if(Rigid(a)&&Rigid(b)&&Rigid(c)){
                            hairTris.Add(GetHair(a));hairTris.Add(GetHair(b));hairTris.Add(GetHair(c));
                        }else{
                            skinTris.Add(GetSkin(a));skinTris.Add(GetSkin(b));skinTris.Add(GetSkin(c));
                        }
                    }
                    var mesh=head.mesh=new Mesh{name="HM08 head"};
                    if(skinVerts.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                    mesh.SetVertexBufferParams(skinVerts.Count,buf.layout);
                    mesh.SetVertexBufferData(skinVerts,0,0,skinVerts.Count);
                    mesh.SetTriangles(skinTris,0);
                    mesh.bindposes=buf.inverse;mesh.boneWeights=skinWeights.ToArray();
                    mesh.AddBlendShapeFrame("Humagen.Blink",50f,skinD0.ToArray(),skinDN0.ToArray(),null);
                    mesh.AddBlendShapeFrame("Humagen.Blink",100f,skinD1.ToArray(),skinDN1.ToArray(),null);
                    if(hairVerts.Count>0){
                        var hair=head.hairMesh=new Mesh{name="HM08 hair"};
                        if(hairVerts.Count>65535)hair.indexFormat=IndexFormat.UInt32;
                        hair.SetVertexBufferParams(hairVerts.Count,CompactHairLayout);
                        hair.SetVertexBufferData(hairVerts,0,0,hairVerts.Count);
                        hair.SetTriangles(hairTris,0);
                        hair.RecalculateBounds();
#if !UNITY_EDITOR
                        mesh.UploadMeshData(true);
                        hair.UploadMeshData(true);
#endif
                    }
                    return head;
                }finally{buf.Release();WLF_Free(build);}
            }
        }
    }
}
