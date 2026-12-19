using System;
using System.IO;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // Bind once on the first outfit containing the carrier.
        bool carrierBound;
        void BindCarrierMaps()
        {
            if(carrierBound)return;
            foreach(string map in new[]{"FieldNormal","FieldDye"}){
                var texture=Resources.Load<Texture2D>("Humagen/Carrier/"+map);
                if(!texture)throw new InvalidDataException("Missing carrier atlas "+map);
                clothing.SetTexture("_"+map,texture);
            }
            carrierBound=true;
        }

        internal sealed partial class Tailor
        {
            sealed partial class OffshoreCut
            {
                // FieldCut.bytes stores one ungraded pattern. The panel
                // itself remains the original closed load-bearing surface.
                readonly struct Sample
                {
                    public readonly float x,y,z,gauge,u,v;
                    public Sample(BinaryReader r)
                    {
                        x=r.ReadSingle();y=r.ReadSingle();z=r.ReadSingle();
                        gauge=r.ReadSingle();u=r.ReadSingle();v=r.ReadSingle();
                    }
                }

                sealed class FieldPatch
                {
                    public readonly int nx,ny,finish;
                    public readonly Sample[] grid;
                    public readonly int[] openings;
                    readonly float w,h;
                    readonly Vector4 rect;

                    public FieldPatch(BinaryReader r,bool registered, int page)
                    {
                        nx=r.ReadInt32();ny=r.ReadInt32();finish=r.ReadInt32();
                        w=r.ReadSingle()*.001f;h=r.ReadSingle()*.001f;
                        rect=new Vector4(r.ReadSingle(),(page+r.ReadSingle())*.5f,r.ReadSingle(),r.ReadSingle()*.5f);
                        if(!registered){
                            grid=new Sample[(nx+1)*(ny+1)];
                            for(int i=0;i<grid.Length;i++)grid[i]=new Sample(r);
                            openings=new int[r.ReadUInt16()];
                            for(int i=0;i<openings.Length;i++)openings[i]=r.ReadUInt16();
                        }
                    }

                    // Keep UV3.xy metric for the posed cotangent frame and put
                    // the baked island in zw. UV1 retains all registration IDs.
                    public Vector4 Chart(float u,float v)=>new Vector4(
                        w*u,h*v,rect.x+u*rect.z,rect.y+v*rect.w);
                }

                // Charts 0..2 belong to existing grids (plate, shoulder
                // adjuster and strap return). The other grids come from the file.
                const int Registered=3;
                // Registered to the existing grids, in the order stored in FieldHarness.bytes.
                enum RigPart { Back=100, Pad, Sleeve, Rail, Rib, Hinge, Bag, Flap, Latch, Button }
                const int HarnessStart=(int)RigPart.Back;
                const int HarnessCount=(int)RigPart.Button-HarnessStart+1;
                static FieldPatch[] ReadField(string resource,int registered,int page)
                {
                    var data=Resources.Load<TextAsset>("Humagen/Carrier/"+resource);
                    if(!data)throw new InvalidDataException("Missing carrier cut");
                    using var r=new BinaryReader(new MemoryStream(data.bytes));
                    if(r.ReadUInt32()!=0x334c4150)throw new InvalidDataException("Invalid PALS pattern");
                    var patches=new FieldPatch[r.ReadInt32()];
                    for(int i=0;i<patches.Length;i++)patches[i]=new FieldPatch(r,i<registered,page);
                    if(patches.Length<=registered || r.BaseStream.Position!=r.BaseStream.Length)
                        throw new InvalidDataException("Unexpected carrier pattern length");
                    return patches;
                }

                static FieldPatch[] field,harness;
                static FieldPatch[] Patches=>field??=ReadField("FieldCut",Registered,0);
                static FieldPatch[] Harness=>harness??=ReadField("FieldHarness",HarnessCount,1);
                static FieldPatch Island(int i)=>i>=HarnessStart?Harness[i-HarnessStart]:i>=0?Patches[i]:null;
                int RigIsland(RigPart part)=>foam || compressed?-1:(int)part;

                void SewFace(int f)
                {
                    // The closures, contents and cloth warp with the same
                    // width grade, belly curvature and spine weights.
                    var patches=f>0?Patches:Harness;
                    for(int id=f>0?Registered:HarnessCount;id<patches.Length;id++){
                        var cut=patches[id];
                        int stride=2*(cut.nx+1);
                        for(int i=0;i<=cut.ny;i++)for(int j=0;j<=cut.nx;j++){
                            var sample=cut.grid[i*(cut.nx+1)+j];
                            float depth=sample.z,gauge=sample.gauge;
                            if(f>0 && pocketEase>0 && sample.y<170){
                                // The three wells start 32 mm out, below the
                                // upper PALS strip. Compress both walls in the
                                // same space, keeping the webbing proud.
                                float Load(float z)=>z-pocketEase*(11.3f*Mathf.Clamp01((z-32f)/13f)
                                    -Mathf.Clamp((z-45f)*.12f,0,1.1f));
                                depth=Load(sample.z);
                                gauge=depth-Load(sample.z-sample.gauge);
                            }
                            var a=FaceAt(f,half*sample.x/120.5f,bottom+sample.y*(top-bottom)/318f,depth*.001f);
                            int k=t.StitchPair(a,gauge*.001f,olive,Textile.Equipment,
                                cut.Chart(sample.u,sample.v),0,(float)Finish.Field+cut.finish,.56f);
                            if(i==0 || j==0 || Array.IndexOf(cut.openings,(i-1)*cut.nx+j-1)>=0)continue;
                            if(f>0)t.Swatch(k-stride-2,k-stride,k,k-2);
                            else t.Swatch(k-stride-2,k-2,k,k-stride);
                        }
                        t.BindEdges();
                    }
                }
            }
        }
    }
}
