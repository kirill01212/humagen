using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal static bool UseAssetHead => true;
        internal sealed partial class Tailor
        {
            internal sealed class SkinBlock
            {
                internal readonly Vector3[] positions;
                internal readonly Region[] parts;
                internal readonly Color32[] colour;
                internal readonly int[] indices,hidden;
                internal readonly BoneWeight[] bones;
                internal readonly Vector4[] features,chart,finger;

                internal SkinBlock(Tailor t){
                    t.vertices.Capacity=t.weights.Capacity=t.colors.Capacity=t.regions.Capacity=42000;
                    t.anatomy.Capacity=10500;t.detail.Capacity=42000;t.triangles.Capacity=120000;
                    t.HandPanels();
                    positions=t.vertices.ToArray();colour=t.colors.ToArray();parts=t.regions.ToArray();
                    indices=t.triangles.ToArray();bones=t.weights.ToArray();
                    hidden=new int[t.concealed.Count];t.concealed.CopyTo(hidden);
                    features=t.anatomy.ToArray();chart=t.detail.ToArray();
                    while(t.cloth.Count<t.vertices.Count)t.cloth.Add(Vector4.zero);
                    finger=t.cloth.ToArray();
                }
            }

            void AppendAnatomy()
            {
                // A custom cut may hide a subset of the imported
                // hands. Resolve such coverage directly for that outfit.
                foreach(var g in outfit.items)
                    if(!g.pattern && g.hides.Length!=0){HandPanels();return;}
                SmoothGroups();
                bool hat=outfit.Has(Slot.Headwear);
                ref var cached=ref (hat?ref field.underHat:ref field.bare);
                var block=cached??=new SkinBlock(new Tailor(field,outfit));
                int start=vertices.Count;
                vertices.Capacity=weights.Capacity=colors.Capacity=regions.Capacity=
                    anatomy.Capacity=detail.Capacity=start+block.positions.Length+4000;
                triangles.Capacity=triangles.Count+block.indices.Length+22000;
                vertices.AddRange(block.positions);regions.AddRange(block.parts);
                weights.AddRange(block.bones);colors.AddRange(block.colour);
                detail.AddRange(block.chart);anatomy.AddRange(block.features);
                while(cloth.Count<start)cloth.Add(Vector4.zero);
                cloth.AddRange(block.finger);
                foreach(int i in block.indices)triangles.Add(start+i);
                foreach(int i in block.hidden)concealed.Add(start+i);
            }

            // Split vertices and their sources, so blend shapes move both.
            readonly System.Collections.Generic.List<Vector2Int> twins=new System.Collections.Generic.List<Vector2Int>();
            // Separate smoothing groups around nail folds, the lip parting
            // and eyelid margins. Copy both weights and UVs along the crease.
            void SmoothGroups()
            {
                FinishRange(vertices.Count,0);
                while(anatomy.Count<vertices.Count)anatomy.Add(Vector4.zero);
                while(cloth.Count<vertices.Count)cloth.Add(Vector4.zero);
                var sum=new Vector3[vertices.Count];
                // Only the crease test uses the uncorrected surface. Copies
                // retain the final shape and receive the same pose deltas.
                var basis=vertices.ToArray();
                if(remap.Count>0 && field.Surface.splitReference!=null){
                    var surface=field.Surface;
                    foreach(var pair in remap){
                        int i=pair.Value,k=pair.Key;
                        if(basis[i].Equals(surface.nodes[k].p))basis[i]=surface.splitReference[k];
                    }
                }
                for(int i=0;i<triangles.Count;i+=3){
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    var n=Vector3.Cross(basis[b]-basis[a],basis[c]-basis[a]);
                    sum[a]+=n;sum[b]+=n;sum[c]+=n;
                }
                for(int i=0;i<triangles.Count;i+=3){
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    var n=Vector3.Cross(basis[b]-basis[a],basis[c]-basis[a]);
                    for(int j=i;j<i+3;j++){
                        int k=triangles[j];
                        if(Vector3.Dot(n,sum[k])>=.65f*Mathf.Sqrt(n.sqrMagnitude*sum[k].sqrMagnitude))continue;
                        int index=vertices.Count;
                        triangles[j]=index;
                        vertices.Add(vertices[k]);regions.Add(regions[k]);colors.Add(colors[k]);
                        weights.Add(weights[k]);detail.Add(detail[k]);anatomy.Add(anatomy[k]);
                        cloth.Add(cloth[k]);
                        twins.Add(new Vector2Int(index,k));
                        if(concealed.Contains(k))concealed.Add(index);
                    }
                }
            }
        }
    }
}
