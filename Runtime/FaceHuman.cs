using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    // Immutable inputs only. Neither a seed nor a built mesh is cached.
    internal static class Human
    {
        internal sealed class Source
        {
            internal readonly byte[] body=Resources.Load<TextAsset>("Humagen/Human").bytes;
            internal readonly byte[] bases=Resources.Load<TextAsset>("Humagen/FaceBases").bytes;
            internal readonly ushort[] ids;
            internal readonly int nodes,texels;
            internal Source(){
                nodes=BitConverter.ToInt32(body,0);
                texels=BitConverter.ToInt32(body,8);
                int n=BitConverter.ToInt32(bases,0);
                if(n!=4283 || nodes!=13380 || texels!=14517 || !BitConverter.IsLittleEndian)
                    throw new FormatException("Expected little-endian HM08 face v1");
                ids=new ushort[n];
                Buffer.BlockCopy(bases,4,ids,0,2*n);
            }
        }
        internal static readonly Source Data=new Source();
    }
}
