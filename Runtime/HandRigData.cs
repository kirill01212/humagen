using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    // Finger skeleton and skin anchors generated from MakeHuman CC0 data
    // (HandRig.bytes, HND1). One static load per project; O(1) lookup by
    // HM08 vertex id through a 13380-entry index.
    internal static class HandRigData
    {
        internal const int MaxVertex = 13380;
        internal const int JointCount = 30;
        internal const int TipCount = 10;

        static readonly int[] indexByVertex = new int[MaxVertex];
        static readonly byte[] fingerId = new byte[0];
        static readonly byte[] sideOf = new byte[0];
        static readonly byte[] bone0 = new byte[0];
        static readonly byte[] bone1 = new byte[0];
        static readonly float[] weight0 = new float[0];
        static readonly float[] sAlong = new float[0];
        static readonly float[] wAcross = new float[0];
        static readonly float[] dDorsal = new float[0];
        static readonly float[] fMask = new float[0];

        internal static readonly Vector3[] jointsMale = new Vector3[JointCount];
        internal static readonly Vector3[] jointsFemale = new Vector3[JointCount];
        internal static readonly Vector3[] tipsMale = new Vector3[TipCount];
        internal static readonly Vector3[] tipsFemale = new Vector3[TipCount];

        static readonly bool ready;

        static HandRigData()
        {
            Array.Fill(indexByVertex, -1);
            var raw = Resources.Load<TextAsset>("Humagen/HandRig").bytes;
            rawBytes = raw;
            if (raw == null || raw.Length < 12 + 360 + 360 + 120 + 120 + 16)
                throw new FormatException("HandRig size");
            if (raw[0] != (byte)'H' || raw[1] != (byte)'N' || raw[2] != (byte)'D' || raw[3] != (byte)'1')
                throw new FormatException("HandRig magic");
            int offset = 4;
            int version = ReadInt(ref offset);
            int count = ReadInt(ref offset);
            if (version != 1 || count != 3378 || raw.Length != 12 + 960 + count * 16)
                throw new FormatException("HandRig version or count");
            ReadVectors(ref offset, jointsMale);
            ReadVectors(ref offset, jointsFemale);
            ReadVectors(ref offset, tipsMale);
            ReadVectors(ref offset, tipsFemale);
            var fFinger = new byte[count];
            var fSide = new byte[count];
            var fB0 = new byte[count];
            var fB1 = new byte[count];
            var fW0 = new float[count];
            var fS = new float[count];
            var fW = new float[count];
            var fD = new float[count];
            var fM = new float[count];
            for (int i = 0; i < count; i++)
            {
                ushort vid = (ushort)(raw[offset] | (raw[offset + 1] << 8));
                fFinger[i] = raw[offset + 2];
                fSide[i] = raw[offset + 3];
                fB0[i] = raw[offset + 4];
                fB1[i] = raw[offset + 5];
                ushort w0 = (ushort)(raw[offset + 6] | (raw[offset + 7] << 8));
                short s = (short)(raw[offset + 8] | (raw[offset + 9] << 8));
                short w = (short)(raw[offset + 10] | (raw[offset + 11] << 8));
                short dd = (short)(raw[offset + 12] | (raw[offset + 13] << 8));
                ushort fm = (ushort)(raw[offset + 14] | (raw[offset + 15] << 8));
                if (vid >= MaxVertex || indexByVertex[vid] >= 0)
                    throw new FormatException("HandRig vertex record");
                indexByVertex[vid] = i;
                fW0[i] = fB0[i] == fB1[i] ? 1f : w0 / 65535f;
                fS[i] = s / 10000f;
                fW[i] = w / 10000f;
                fD[i] = dd / 10000f;
                fM[i] = fm / 65535f;
                offset += 16;
            }
            if (offset != raw.Length) throw new FormatException("HandRig trailing bytes");
            fingerId = fFinger;
            sideOf = fSide;
            bone0 = fB0;
            bone1 = fB1;
            weight0 = fW0;
            sAlong = fS;
            wAcross = fW;
            dDorsal = fD;
            fMask = fM;
            rawBytes = null;
            ready = true;
        }

        static int ReadInt(ref int offset)
        {
            int v = rawBytes[offset] | (rawBytes[offset + 1] << 8) | (rawBytes[offset + 2] << 16) | (rawBytes[offset + 3] << 24);
            offset += 4;
            return v;
        }

        static void ReadVectors(ref int offset, Vector3[] out_)
        {
            for (int i = 0; i < out_.Length; i++)
            {
                float x = BitConverter.ToSingle(rawBytes, offset);
                float y = BitConverter.ToSingle(rawBytes, offset + 4);
                float z = BitConverter.ToSingle(rawBytes, offset + 8);
                out_[i] = new Vector3(x, y, z);
                offset += 12;
            }
        }

        static byte[] rawBytes;

        internal static bool TryGetWeight(int source, out BoneWeight weight)
        {
            weight = default;
            if (!ready || source < 0 || source >= MaxVertex) return false;
            int k = indexByVertex[source];
            if (k < 0) return false;
            weight = new BoneWeight
            {
                boneIndex0 = bone0[k],
                boneIndex1 = bone1[k],
                weight0 = weight0[k],
                weight1 = bone0[k] == bone1[k] ? 0f : 1f - weight0[k]
            };
            return true;
        }

        internal static bool TryGetFinger(int source, out int finger, out int side, out Vector4 coords)
        {
            finger = 0; side = 0; coords = Vector4.zero;
            if (!ready || source < 0 || source >= MaxVertex) return false;
            int k = indexByVertex[source];
            if (k < 0) return false;
            finger = fingerId[k];
            side = sideOf[k];
            coords = new Vector4(sAlong[k], wAcross[k], dDorsal[k], fMask[k]);
            return true;
        }

        internal static Vector4 GetFingerCoords(int source)
        {
            if (!ready || source < 0 || source >= MaxVertex) return Vector4.zero;
            int k = indexByVertex[source];
            if (k < 0) return Vector4.zero;
            return new Vector4(sAlong[k], wAcross[k], dDorsal[k], fMask[k]);
        }

        internal static Vector3 GetJoint(int side, int finger, int phalanx, float sex)
        {
            int k = side * 15 + (finger - 1) * 3 + (phalanx - 1);
            return Vector3.Lerp(jointsMale[k], jointsFemale[k], sex);
        }

        internal static Vector3 GetTip(int side, int finger, float sex)
        {
            int k = side * 5 + (finger - 1);
            return Vector3.Lerp(tipsMale[k], tipsFemale[k], sex);
        }

        internal static float ExtraReach(Dims d)
        {
            return Mathf.Clamp(.109f * d.Height / (.165f * d.Hand) - 1f, .02f, .12f);
        }

        internal static float FingerLengthScale(Dims d, int finger)
        {
            float extra = ExtraReach(d);
            if (finger == 1) return 1f + extra * .72f;
            if (finger == 5) return (1f + extra) * 1.06f;
            return 1f + extra;
        }

        internal static float Softness(Dims d)
        {
            float muscle = 2f * d.Muscle - 1f;
            float fat = (d.Mass / (d.Height * d.Height) - 24f) * .09f;
            return Mathf.Clamp01(.44f + .38f * fat - .39f * muscle);
        }

        internal static float Bell(float x, float radius)
        {
            return Mathf.Exp(-(x * x) / (radius * radius));
        }

        // Pure palm sculpture in pattern space. Returns the shaped point;
        // delta is shaped - q. Keep palm vertices and finger MCP bases on
        // the same field so fingers grow out of the palm without a step.
        internal static Vector3 ShapePalm(Dims d, Vector3 q)
        {
            float s = Mathf.Sign(q.x);
            float x = Mathf.Abs(q.x), y = q.y, z = q.z;
            float palm = Figure.Smooth(.945f, .846f, y);
            float soft = Softness(d);
            float muscle = 2f * d.Muscle - 1f;
            float bone = 1f - .66f * soft;
            float wrist = Figure.Smooth(.947f, .889f, y) * Figure.Smooth(.831f, .875f, y);
            float breadth = 1f + palm * (.068f + .26f * (d.Frame - .5f) + .12f * soft + .05f * muscle - .14f * d.Sex);
            float depth = 1f + palm * (.12f + .16f * soft - .12f * d.Sex + .116f * muscle);
            float taper = wrist * (.039f + .122f * soft + .15f * (d.ArmGirth - 1f));
            float centre = Mathf.Lerp(.209f, .201f, Figure.Smooth(.87f, .79f, y));
            float back = Figure.Smooth(.197f, .212f, x);
            float ridge = 0f;
            for (int j = 0; j < 4; j++)
            {
                float axis = j == 0 ? .029f : j == 1 ? .005f : j == 2 ? -.015f : -.03f;
                float baseY = j == 3 ? .803f : .792f;
                float span = Figure.Smooth(baseY - .007f, .876f, y);
                float across = z - Mathf.Lerp(axis, axis * .55f - .003f, span);
                ridge += Bell(across, .007f) * (.0035f * Bell(y - baseY, .009f) + .0016f * Bell(y - .829f, .034f));
            }
            float thenar = Bell(y - .834f, .027f) * Bell(z - .019f, .021f);
            float heel = Bell(y - .84f, .037f) * Bell(z + .021f, .023f);
            float pad = (1f - back) * (.0042f * thenar + .0036f * heel) * (1f + .35f * soft);
            float nx = s * (centre + (x - centre) * (depth + taper) + bone * back * ridge - pad);
            float ny = y;
            float nz = z * (breadth + taper);
            return new Vector3(nx, ny, nz);
        }

        internal static Vector3 CenterOnAxis(Vector3 mcp, Vector3 pip, Vector3 dip, Vector3 tip, float s)
        {
            if (s <= 0f) return mcp;
            if (s >= 1f) return tip;
            if (s < .40f) return Vector3.Lerp(mcp, pip, s / .40f);
            if (s < .72f) return Vector3.Lerp(pip, dip, (s - .40f) / .32f);
            return Vector3.Lerp(dip, tip, (s - .72f) / .28f);
        }

        internal static void GetFingerSkeleton(int side, int finger, float sex, out Vector3 mcp, out Vector3 pip, out Vector3 dip, out Vector3 tip, out Vector3 dorsal, out Vector3 lateral)
        {
            mcp = GetJoint(side, finger, 1, sex);
            pip = GetJoint(side, finger, 2, sex);
            dip = GetJoint(side, finger, 3, sex);
            tip = GetTip(side, finger, sex);
            Vector3 axis = (tip - mcp).normalized;
            Vector3 dorsalRef = finger == 1
                ? new Vector3(side == 0 ? -1f : 1f, 0f, 2f)
                : new Vector3(side == 0 ? -1f : 1f, 0f, 0f);
            dorsal = (dorsalRef - Vector3.Dot(dorsalRef, axis) * axis).normalized;
            lateral = Vector3.Cross(dorsal, axis);
            if (Vector3.Dot(lateral, Vector3.forward) < 0f) lateral = -lateral;
        }

        // Shaped pattern position of finger joint `bone` (21..50).
        internal static Vector3 ShapeJointPattern(Dims d, int bone)
        {
            int side = bone < 36 ? 0 : 1;
            int k = bone - (bone < 36 ? 21 : 36);
            int finger = k / 3 + 1;
            int phalanx = k % 3 + 1;
            Vector3 mcpRaw = GetJoint(side, finger, 1, d.Sex);
            Vector3 raw = GetJoint(side, finger, phalanx, d.Sex);
            Vector3 mcpShaped = ShapePalm(d, mcpRaw);
            float lengthScale = FingerLengthScale(d, finger);
            Vector3 shaped = mcpShaped + (raw - mcpRaw) * lengthScale;
            if (finger == 5 && phalanx > 1)
            {
                float sAtJoint = phalanx == 2 ? .40f : .72f;
                shaped.z += .0035f * Figure.Smooth(.35f, 1f, sAtJoint);
            }
            return shaped;
        }
    }
}
