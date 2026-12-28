using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

namespace PapaNov.Humagen
{
    public enum Slot { Mask,Glasses,Headwear,Shirt,Jacket,Trousers,Shoes,Vest,Gear,Suit,Armor,Underwear }
    [Flags]
    public enum GarmentParts { None=0, Polo=1, Long=2, Open=4, Pocket=8, Straps=16 }
    public enum Fit { Tight,Loose }
    public enum Tuck { Default,InsideBoot,OverBoot }

    public readonly struct Anchor
    {
        public readonly Region region;
        public readonly float t,angle;
        public Anchor(Region region,float t,float angle)
        {
            if(!(t>=0 && t<=1) || !float.IsFinite(angle))throw new ArgumentOutOfRangeException(nameof(t));
            this.region=region;this.t=t;this.angle=angle;
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class GarmentsAttribute : UnityEngine.Scripting.PreserveAttribute { }

    public sealed class GarmentDef
    {
        public readonly string id;
        public readonly Slot slot;
        public readonly int layer;
        public readonly Fit fit;
        public readonly float ease,thickness;
        public readonly Coverage[] covers;
        public Coverage[] hides=Array.Empty<Coverage>();
        public Slot[] conflicts=Array.Empty<Slot>();
        public Anchor[] anchors=Array.Empty<Anchor>();
        public Tuck tuck;
        internal bool pattern;
        // Drawn on the body surface by the tailor instead of a separate cut.
        internal bool painted;
        public GarmentParts parts;
        internal readonly Action<Figure.Tailor> cut;
        internal GarmentDef(string id,Slot slot,int layer,Fit fit,float ease,float thickness,
            Action<Figure.Tailor> cut,params Coverage[] covers)
        {
            if(string.IsNullOrEmpty(id) || id.Contains("|") || layer<1 || layer>5 || !(ease>=0 && thickness>=0 && float.IsFinite(ease+thickness)) || cut==null)
                throw new ArgumentException("Invalid garment "+id);
            this.id=id;this.slot=slot;this.layer=layer;this.fit=fit;this.ease=ease;this.thickness=thickness;
            this.cut=cut;this.covers=covers;
        }
        internal bool Covers(Region r,float t)
        {
            foreach(var span in covers)if(span.Contains(r,t))return true;
            return false;
        }
    }

    public static class Wardrobe
    {
        public static readonly string[] Standard={"shore-tee","cargo-shorts","deck-shoes","crew-cap","buoyancy-aid"};
        static readonly SortedDictionary<string,GarmentDef> catalogue=Discover();
        public static IEnumerable<GarmentDef> Items=>catalogue.Values;
        public static GarmentDef Find(string id)=>catalogue[id];
        static SortedDictionary<string,GarmentDef> Discover()
        {
            var items=new SortedDictionary<string,GarmentDef>(StringComparer.Ordinal);
            foreach(var method in typeof(Figure.Tailor).GetMethods(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static))
                if(method.IsDefined(typeof(GarmentsAttribute),false))
                    foreach(var item in (IEnumerable<GarmentDef>)method.Invoke(null,null))items.Add(item.id,item);
            return items;
        }

        internal sealed class Outfit
        {
            public readonly GarmentDef[] items;
            // Underwear painted on the body. It is never a separate piece.
            public readonly GarmentDef[] painted;
            public readonly string key;
            public readonly Tuck tuck;
            public readonly bool compact;
            public Outfit(string[] ids, bool compact = false)
            {
                this.compact=compact;
                ids??=Array.Empty<string>();
                var all=Array.ConvertAll(ids,Find);
                items=Array.FindAll(all,a=>!a.painted);
                painted=Array.FindAll(all,a=>a.painted);
                for(int i=0;i<painted.Length;i++)
                for(int j=0;j<i;j++)
                    if(painted[i].slot==painted[j].slot)throw new ArgumentException("Two garments occupy "+painted[i].slot);
                // Briefs are always worn when nothing else covers the crotch.
                if(painted.Length==0 && !Covers(items,Region.Trunk,Crotch))painted=new[]{Find(Briefs)};
                foreach(var a in items)
                {
                    foreach(var b in items)
                        if(Array.IndexOf(a.conflicts,b.slot)>=0)throw new ArgumentException(a.id+" conflicts with "+b.id);
                    if(a.tuck==Tuck.Default)continue;
                    if(tuck!=Tuck.Default && tuck!=a.tuck)throw new ArgumentException("Incompatible trouser and boot cuts");
                    tuck=a.tuck;
                }
                for(int i=0;i<items.Length;i++)
                for(int j=0;j<i;j++)
                    if(items[i].slot==items[j].slot)throw new ArgumentException("Two garments occupy "+items[i].slot);
                Array.Sort(items,(a,b)=>a.layer!=b.layer?a.layer.CompareTo(b.layer):a.slot.CompareTo(b.slot));
                key=string.Join("|",Array.ConvertAll(items,a=>a.id));
                foreach(var a in painted)key+=(key.Length>0?"|":"")+a.id;
            }
            internal const string Briefs="briefs";
            internal static readonly float Crotch=BodyField.T(Region.Trunk,.80f);
            static bool Covers(GarmentDef[] list,Region part,float t)
            {
                foreach(var a in list)if(a.Covers(part,t))return true;
                return false;
            }
            // Outer garments only. Parts of the body under them keep their 1.0 dye.
            internal bool Clothed(Region part,float t,bool closed=false)
            {
                foreach(var a in items)
                    if(a.Covers(part,t) && !(closed && (a.parts&GarmentParts.Open)!=0))return true;
                return false;
            }
            public bool Has(Slot slot)
            {
                foreach(var a in items)if(a.slot==slot)return true;
                foreach(var a in painted)if(a.slot==slot)return true;
                return false;
            }
            public bool Hidden(Region region,float t)
            {
                foreach(var a in items)foreach(var span in a.hides)if(span.Contains(region,t))return true;
                return false;
            }
            public bool Below(GarmentDef inner,GarmentDef outer)
            {
                if(tuck!=Tuck.Default && (inner.slot==Slot.Shoes && outer.slot==Slot.Trousers ||
                    inner.slot==Slot.Trousers && outer.slot==Slot.Shoes))return inner.slot==(tuck==Tuck.OverBoot?Slot.Shoes:Slot.Trousers);
                return inner.layer<outer.layer;
            }
            public float Offset(GarmentDef outer,Region part,float t,Slot? only=null)
            {
                float offset=0;
                foreach(var a in items)
                    if((!only.HasValue || a.slot==only.Value) && Below(a,outer) && a.Covers(part,t))offset+=a.ease+a.thickness;
                return offset;
            }
        }

        // Mesh data is shared across the kit. Transforms, materials
        // and blend weights live on each Figure, including on cache hits.
        internal const int Groups=2, VestGroup=1;
        internal sealed class Kit
        {
            internal string key;
            internal Outfit outfit;
            // Collision triangles for fitting the outer garments.
            internal int[] unmaskedBody;
            internal int users;
            internal readonly List<Figure> actors=new List<Figure>();
            internal readonly Mesh[] meshes=new Mesh[Groups];
            internal readonly Dictionary<string,int>[] shapes=new Dictionary<string,int>[Groups];

            internal void Publish(int group,Mesh mesh)
            {
                var table=new Dictionary<string,int>(StringComparer.Ordinal);
                if(mesh)for(int i=0;i<mesh.blendShapeCount;i++)table.Add(mesh.GetBlendShapeName(i),i);
                shapes[group]=table;
                meshes[group]=mesh;
            }
            internal readonly List<Piece> pieces=new List<Piece>();
        }
        internal enum FaceRole:byte { Outside, Lining, Edge }
        internal struct Piece
        {
            internal GarmentDef def;
            internal int group,vertex,count,index,indices;
            // A cut belongs to one resolved body, layer order and tuck.
            internal Vector3[] rest;
        }

        static readonly Dictionary<string,Kit> live=new Dictionary<string,Kit>(StringComparer.Ordinal);
        static void FreeMeshes(Kit kit)
        {
            foreach(var m in kit.meshes)if(m)Figure.Free(m);
        }
        internal static void Release(Kit kit)
        {
            if(kit==null || --kit.users!=0)return;
            if(kit.key!=null && live.TryGetValue(kit.key,out var current) && current==kit)live.Remove(kit.key);
            FreeMeshes(kit);
        }

        // Capture and restore the cut in the layout Unity actually published.
        // Bone weights can move UV0 away from positions into another stream.
        // The original fabric coordinates are the positions in the bind pose.
        internal static void SyncCut(Mesh mesh,Piece piece,bool capture)
        {
            if(piece.count==0)return;
            int Channel(VertexAttribute channel,out int offset)
            {
                int stream=mesh.GetVertexAttributeStream(channel);
                offset=mesh.GetVertexAttributeOffset(channel);
                if(stream<0 || offset<0 || mesh.GetVertexAttributeDimension(channel)!=3 ||
                    mesh.GetVertexAttributeFormat(channel)!=VertexAttributeFormat.Float32)
                    throw new InvalidOperationException("Expected float3 for "+channel);
                return stream;
            }
            int a=Channel(VertexAttribute.Position,out int pos);
            int b=Channel(VertexAttribute.TexCoord0,out int tex);
            SyncStream(mesh,piece,a,pos,a==b?tex:-1,capture);
            if(!capture && a!=b)SyncStream(mesh,piece,b,-1,tex,false);
        }

        // Reuse one staging area on the main thread. Touch only the requested
        // range and skip uploading identical bytes to a buffer being drawn.
        static byte[] scratch=Array.Empty<byte>();
        static unsafe void SyncStream(Mesh mesh,Piece piece,int stream,int pos,int tex,bool capture)
        {
            int stride=mesh.GetVertexBufferStride(stream);
            int start=checked(piece.vertex*stride), size=checked(piece.count*stride);
            using(var view=Mesh.AcquireReadOnlyMeshData(mesh)){
                var channel=view[0].GetVertexData<byte>(stream);
                if(start<0 || size<0 || start>channel.Length-size ||
                    stride<sizeof(Vector3) || Math.Max(pos,tex)>stride-sizeof(Vector3))
                    throw new InvalidOperationException("Invalid garment range");
                var src=(byte*)channel.GetUnsafeReadOnlyPtr()+start;
                if(capture){
                    for(int j=0;j<piece.count;j++)piece.rest[j]=*(Vector3*)(src+j*stride+pos);
                    return;
                }
                int i=0;
                for(;i<piece.count;i++){
                    var p=src+i*stride;
                    if(pos>=0 && !piece.rest[i].Equals(*(Vector3*)(p+pos)))break;
                    if(tex>=0 && !piece.rest[i].Equals(*(Vector3*)(p+tex)))break;
                }
                if(i==piece.count)return;
                if(scratch.Length<size)scratch=new byte[Mathf.NextPowerOfTwo(size)];
                fixed(byte* dst=scratch){
                    Buffer.MemoryCopy(src,dst,size,size);
                    for(;i<piece.count;i++){
                        var p=dst+i*stride;
                        if(pos>=0)*(Vector3*)(p+pos)=piece.rest[i];
                        if(tex>=0)*(Vector3*)(p+tex)=piece.rest[i];
                    }
                }
            }
            // Release the read-only snapshot before writing. Otherwise Unity
            // has to duplicate the other pieces to keep the snapshot alive.
            mesh.SetVertexBufferData(scratch,0,start,size,stream,MeshUpdateFlags.DontRecalculateBounds);
        }

        // Re-evaluate a cut, rebuilding dependent shells for dynamic cuts.
        // Existing figures on this cache key see the same mesh revision.
        public static void Rebuild(Figure figure,string id)
        {
            var kit=figure.Kit;
            var def=Find(id);
            if(Array.IndexOf(kit.outfit.items,def)<0)throw new ArgumentException("Not wearing "+id);
            int g=def.slot==Slot.Vest?VestGroup:0;
            if(def.pattern)
            {
                // The standing pattern, its indices and bone bindings are
                // immutable. Remap this piece and reuse the other vertex ranges.
                for(int i=0;i<kit.pieces.Count;i++)
                    if(kit.pieces[i].def==def && kit.pieces[i].rest!=null){
                        SyncCut(kit.meshes[g],kit.pieces[i],false);
                        return;
                    }
            }
            RecutGroup(figure,kit,g);
            if(g==0 && kit.pieces.Exists(p=>p.def.id=="orange-pfd"))RecutGroup(figure,kit,VestGroup);
        }

        static void RecutGroup(Figure figure,Kit kit,int g)
        {
            var pieces=new List<Piece>();
            // A floating outer shell needs the same inner cuts as the first draft.
            if(g==VestGroup)pieces.AddRange(kit.pieces.FindAll(p=>p.group==0));
            var mesh=Figure.Tailor.Group(figure.Field,kit,g,pieces);
            pieces.RemoveAll(p=>p.group!=g);
            var old=kit.meshes[g];
            kit.Publish(g,mesh);
            kit.pieces.RemoveAll(p=>p.group==g);
            kit.pieces.AddRange(pieces);
            foreach(var actor in kit.actors)actor.Refresh(g);
            Figure.Free(old);
        }
        // Add thermal wear under a vest when no other outer layer was selected.
        internal static string[] WithBase(string[] items)
        {
            if(items==null)return Array.Empty<string>();
            bool needed=false;
            foreach(var id in items){
                if(id=="plate-carrier" || id=="orange-pfd")needed=true;
                var slot=Find(id).slot;
                if(slot==Slot.Shirt || slot==Slot.Jacket || slot==Slot.Trousers || slot==Slot.Suit)return items;
            }
            if(!needed)return items;
            var kit=new string[items.Length+1];
            kit[0]="thermal-base";
            items.CopyTo(kit,1);
            return kit;
        }

        public static void Dress(Figure figure,params string[] items)=>DressExact(figure,WithBase(items));
        // Skip automatic thermal wear. Briefs are still added when nothing covers the crotch.
        public static void DressExact(Figure figure,params string[] items)=>Dress(figure,new Outfit(items,figure.Detail==DetailProfile.Scene));
        static void Dress(Figure f,Outfit outfit)
        {
            // Dynamic cuts live only for the lifetime of a shared kit.
            string key=f.BuildKey+"|"+outfit.key;
            if(outfit.compact && outfit.Has(Slot.Vest))key+="|scene-vest";
            foreach(var d in outfit.items)if(!d.pattern){key+="|HM08-06891e5/cut5/contact4";break;}
            if(!live.TryGetValue(key,out var kit))
            {
                kit=new Kit{key=key,outfit=outfit};
                try{Figure.Tailor.Make(f.Field,kit);}
                catch{kit.users=1;Release(kit);throw;}
                live.Add(key,kit);
            }
            kit.users++;
            f.Wear(kit);
        }
    }

    public sealed partial class Figure
    {
        public BodyField Field {get;}
        internal string BuildKey {get;}
        internal Wardrobe.Kit Kit {get; private set;}
        readonly SkinnedMeshRenderer[] layers=new SkinnedMeshRenderer[Wardrobe.Groups];
        SkinnedMeshRenderer vest=>layers[Wardrobe.VestGroup];

        internal static void Free(UnityEngine.Object o)
        {
            if(Application.isPlaying)UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
        internal void Wear(Wardrobe.Kit kit)
        {
            EndArmMotion();
            var old=Kit;
            old?.actors.Remove(this);kit.actors.Add(this);
            Kit=kit;
            bool briefs=kit.outfit.Has(Slot.Underwear);
            clothing.SetFloat("_Briefs",briefs?1:0);
            if(briefs)clothing.SetVector("_BriefsFrame",Field.Rig.BriefsFrame);
            if(kit.pieces.Exists(p=>p.def.id=="wood-coat" || p.def.id=="wood-pants"))BindWoodlandMaps();
            if(kit.pieces.Exists(p=>p.def.id=="plate-carrier"))BindCarrierMaps();
            for(int i=0;i<layers.Length;i++)AssignLayer(i,wear:true);
            if(old!=null)
            {
                UpdateGarmentShapes();
                if(vest && vest.enabled)FitVest();
            }
            RefitHead();
            Wardrobe.Release(old);
        }
        void AssignLayer(int g,bool wear)
        {
            var r=layers[g];
            // Publish already replaced the kit's index on a recut. Read the
            // renderer's own mesh before GarmentMesh frees its private drape.
            var previous=r ? r.sharedMesh : null;
            var shapes=Kit.shapes[g];
            Span<float> weights=stackalloc float[r ? shapes.Count : 0];
            if(r)foreach(var shape in shapes)
            {
                int index=previous ? previous.GetBlendShapeIndex(shape.Key) : -1;
                weights[shape.Value]=index>=0 ? r.GetBlendShapeWeight(index) : 0;
            }
            var mesh=GarmentMesh(g);
            if(!r)
            {
                if(mesh)layers[g]=Attach(mesh.name,mesh);
                return;
            }
            r.sharedMesh=mesh;
            if(wear || !mesh)r.enabled=mesh!=null;
            for(int i=0;i<weights.Length;i++)r.SetBlendShapeWeight(i,weights[i]);
        }

        void UpdateGarmentShapes()
        {
            // Re-evaluate the pose on the installed bones, without fitting
            // them again or advancing a gesture. PoseCloth needs both layers.
            if(UseAssetHead)
            {
                GetArmCorrectives().Rebind(Rig,Field);
                RefreshArms();
                PoseCloth(0);
            }
        }
        internal void Refresh(int g)
        {
            if(g==0)EndArmMotion();
            AssignLayer(g,wear:false);
            if(g==0)UpdateGarmentShapes();
            if(g==Wardrobe.VestGroup && vest && vest.enabled)FitVest();
        }
        // The kit owns the index, each renderer owns its animation state.
        internal bool SetShape(string name,float percent,int group=0)
        {
            if(!Kit.shapes[group].TryGetValue(name,out int index))return false;
            layers[group].SetBlendShapeWeight(index,percent);
            return true;
        }
    }
}
