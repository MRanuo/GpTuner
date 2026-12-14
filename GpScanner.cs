using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SharpPluginLoader.Core;

namespace GpTuner
{
    /// <summary>
    /// Builds a weapon's guard point table by scanning its motion list for a specific flag bit.
    ///
    /// A guard point window is the span where a chosen bit of a chosen flag array is ON: it turns on
    /// at one keyframe and off at a later one. Every motion that shows such a span becomes an entry
    /// in the window list, so the panel can offer sliders for it immediately.
    ///
    /// The bit differs per weapon (charge blade: mFlag1 bit 28), which is why it is a parameter and
    /// not a constant.
    /// </summary>
    public static class GpScanner
    {
        private const uint ParamCommonHash = 0x48D6114F;

        private static readonly uint[] FlagHashes =
        {
            0x08FD20A6, // mFlag
            0x6E63FBC7, // mFlag1
            0xF76AAA7D, // mFlag2
            0x806D9AEB, // mFlag3
            0x1E090F48, // mFlag4
            0x690E3FDE, // mFlag5
            0xF0076E64, // mFlag6
            0x87005EF2, // mFlag7
        };

        private const int MaxMotions = 4096;
        private const int MaxParams = 256;
        private const int MaxMembers = 256;
        private const int MaxKeyframes = 4096;

        /// <summary>One discovered guard point window.</summary>
        public sealed class Hit
        {
            public int MotionId;
            public int Frames;
            public int OpenIdx;
            public int CloseIdx;
            public float Start;
            public float End;
            public int Slot;
            public int Bit;
        }

        /// <summary>
        /// Scans a motion list for closed windows of the given flag bit. Only spans that both open
        /// and close inside the motion are returned, because those are the ones that can be widened
        /// or narrowed safely.
        /// </summary>
        public static List<Hit> Scan(nint lmtInstance, int slot, int bit)
        {
            var hits = new List<Hit>();

            if (lmtInstance == 0 || slot < 0 || slot > 7 || bit < 0 || bit > 31)
                return hits;

            if (!MemSafe.TryRead(lmtInstance + 0xA8, out nint header) || header == 0)
                return hits;

            if (!MemSafe.TryRead(header + 0x06, out ushort motionCount) ||
                motionCount == 0 || motionCount > MaxMotions)
                return hits;

            uint mask = 1u << bit;

            for (int m = 0; m < motionCount; m++)
            {
                try
                {
                    var hit = ScanMotion(lmtInstance, m, slot, bit, mask);
                    if (hit != null)
                        hits.Add(hit);
                }
                catch (Exception)
                {
                }
            }

            return hits;
        }

        private static Hit? ScanMotion(nint lmtInstance, int motionId, int slot, int bit, uint mask)
        {
            if (!MemSafe.TryRead(lmtInstance + 0xA8, out nint header) || header == 0)
                return null;

            if (!MemSafe.TryRead(header + 0x10 + motionId * 8, out nint motion) || motion == 0)
                return null;

            if (!MemSafe.TryRead(motion + 0x0C, out uint frames))
                return null;

            if (!MemSafe.TryRead(motion + 0x58, out nint meta) || meta == 0)
                return null;

            if (!MemSafe.TryRead(meta + 0x00, out nint paramPtr) || paramPtr == 0)
                return null;

            if (!MemSafe.TryRead(meta + 0x08, out int paramNum) || paramNum <= 0 || paramNum > MaxParams)
                return null;

            for (int pi = 0; pi < paramNum; pi++)
            {
                nint p = paramPtr + pi * 0x18;

                if (!MemSafe.TryRead(p + 0x10, out uint pHash) || pHash != ParamCommonHash)
                    continue;

                if (!MemSafe.TryRead(p + 0x00, out nint memberPtr) || memberPtr == 0)
                    return null;

                if (!MemSafe.TryRead(p + 0x08, out int memberNum) || memberNum <= 0 || memberNum > MaxMembers)
                    return null;

                if (slot >= FlagHashes.Length)
                    return null;

                uint wanted = FlagHashes[slot];

                for (int mi = 0; mi < memberNum; mi++)
                {
                    nint mb = memberPtr + mi * 0x18;

                    if (!MemSafe.TryRead(mb + 0x10, out uint mHash) || mHash != wanted)
                        continue;

                    if (!MemSafe.TryRead(mb + 0x00, out nint kfPtr) || kfPtr == 0)
                        return null;

                    if (!MemSafe.TryRead(mb + 0x08, out int kfNum) || kfNum <= 0 || kfNum > MaxKeyframes)
                        return null;

                    return FindWindow(motionId, frames, kfPtr, kfNum, slot, bit, mask);
                }

                return null;
            }

            return null;
        }

        private static Hit? FindWindow(int motionId, uint frames, nint kfPtr, int kfNum,
            int slot, int bit, uint mask)
        {
            int openIdx = -1, closeIdx = -1;
            float openFrame = 0, closeFrame = 0;

            for (int k = 0; k < kfNum; k++)
            {
                if (!MemSafe.TryReadBytes(kfPtr + k * 0x14, 0x14, out var rec))
                    return null;

                uint value = BitConverter.ToUInt32(rec, 0x00);
                float frame = BitConverter.ToSingle(rec, 0x0C);
                bool on = (value & mask) != 0;

                if (on)
                {
                    if (openIdx < 0) { openIdx = k; openFrame = frame; }
                }
                else if (openIdx >= 0 && closeIdx < 0)
                {
                    closeIdx = k; closeFrame = frame;
                }
            }

            if (openIdx < 0 || closeIdx < 0)
                return null;

            return new Hit
            {
                MotionId = motionId,
                Frames = (int)frames,
                OpenIdx = openIdx,
                CloseIdx = closeIdx,
                Start = openFrame,
                End = closeFrame,
                Slot = slot,
                Bit = bit,
            };
        }
    }
}
