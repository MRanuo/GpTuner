using System;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Resources;

namespace GpTuner
{
    /// <summary>
    /// Reads and writes one motion's guard point window in the live motion list.
    ///
    /// The window is the frame range where PlMotionCommon::mFlag1 carries the guard bit
    /// (0x10000000 in the charge blade table). It is bounded by two keyframes: the one that turns
    /// the bit on and the one that turns it off. Only their frame numbers are moved.
    ///
    /// All offsets are applied on top of the baseline stored in <see cref="MotionTable"/>, never on
    /// top of current memory, so Apply is idempotent and Restore always works.
    ///
    /// Every hop is bounds-checked through MemSafe; no SPL ref-returning helper is used because
    /// those dereference raw pointers and faulted the game on partially loaded lists.
    /// </summary>
    public static class WindowEditor
    {
        public const uint ParamCommonHash = 0x48D6114F;
        public const uint MemberFlag1Hash = 0x6E63FBC7;
        public const uint GpBits = 0x10000000; // charge blade guard point bit

        private const int KeyframeSize = 0x14;
        private const int MaxMotions = 4096;
        private const int MaxParams = 256;
        private const int MaxMembers = 256;
        private const int MaxKeyframes = 4096;

        /// <summary>Window resolved from a baseline plus the user's offsets.</summary>
        public struct Resolved
        {
            public bool Ok;
            public float Start;
            public float End;
            public bool StartClamped;
            public bool EndClamped;
        }

        /// <summary>
        /// Turns baseline frames and the user's offsets into the two frame numbers to write.
        /// startShift &gt; 0 pulls the opening keyframe earlier, endShift &gt; 0 pushes the closing
        /// keyframe later; negative values shorten the window.
        /// </summary>
        public static Resolved Resolve(MotionTable table, GpWindow window)
        {
            var r = new Resolved();

            if (table == null || !table.HasWindow)
                return r;

            float maxFrame = Math.Max(1, table.Frames);

            float s = table.VanillaStart - window.StartShift;
            float e = table.VanillaEnd + window.EndShift;

            if (s < 0f) { s = 0f; r.StartClamped = true; }
            if (s > maxFrame) { s = maxFrame; r.StartClamped = true; }
            if (e < 0f) { e = 0f; r.EndClamped = true; }
            if (e > maxFrame) { e = maxFrame; r.EndClamped = true; }

            // never let the two edges cross; which edge gives way depends on which slider moved
            if (s > e)
            {
                bool endShrank = window.EndShift < 0f && e < table.VanillaEnd;
                bool startGrew = window.StartShift < 0f && s > table.VanillaStart;

                if (endShrank && !startGrew)
                {
                    e = s;
                    r.EndClamped = true;
                }
                else
                {
                    s = e;
                    r.StartClamped = true;
                }
            }

            // keep at least one frame so the sampler never sees two values at the same instant
            if (e - s < 1f)
            {
                float ns = e - 1f;
                if (ns < 0f) { ns = 0f; e = ns + 1f; }
                s = ns;
                r.EndClamped = true;
                if (e > maxFrame) { e = maxFrame; s = e - 1f; if (s < 0f) s = 0f; }
            }

            r.Start = s;
            r.End = e;
            r.Ok = true;
            return r;
        }

        /// <summary>Locates the mFlag1 keyframe array of one motion.</summary>
        public static bool TryLocate(nint lmtInstance, int motionId,
            out nint keyframePtr, out int keyframeCount)
        {
            keyframePtr = 0;
            keyframeCount = 0;

            if (lmtInstance == 0)
                return false;

            if (!MemSafe.TryRead(lmtInstance + 0xA8, out nint header) || header == 0)
                return false;

            if (!MemSafe.TryRead(header + 0x06, out ushort motionCount) ||
                motionCount == 0 || motionCount > MaxMotions || motionId < 0 || motionId >= motionCount)
                return false;

            if (!MemSafe.TryRead(header + 0x10 + motionId * 8, out nint motion) || motion == 0)
                return false;

            if (!MemSafe.TryRead(motion + 0x58, out nint meta) || meta == 0)
                return false;

            if (!MemSafe.TryRead(meta + 0x00, out nint paramPtr) || paramPtr == 0)
                return false;

            if (!MemSafe.TryRead(meta + 0x08, out int paramNum) || paramNum <= 0 || paramNum > MaxParams)
                return false;

            for (int pi = 0; pi < paramNum; pi++)
            {
                nint p = paramPtr + pi * 0x18;
                if (!MemSafe.TryRead(p + 0x10, out uint pHash) || pHash != ParamCommonHash)
                    continue;

                if (!MemSafe.TryRead(p + 0x00, out nint memberPtr) || memberPtr == 0)
                    return false;

                if (!MemSafe.TryRead(p + 0x08, out int memberNum) || memberNum <= 0 || memberNum > MaxMembers)
                    return false;

                for (int mi = 0; mi < memberNum; mi++)
                {
                    nint mb = memberPtr + mi * 0x18;
                    if (!MemSafe.TryRead(mb + 0x10, out uint mHash) || mHash != MemberFlag1Hash)
                        continue;

                    if (!MemSafe.TryRead(mb + 0x00, out nint kfPtr) || kfPtr == 0)
                        return false;

                    if (!MemSafe.TryRead(mb + 0x08, out int kfNum) || kfNum <= 0 || kfNum > MaxKeyframes)
                        return false;

                    keyframePtr = kfPtr;
                    keyframeCount = kfNum;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Writes the resolved window into memory.</summary>
        public static bool Apply(nint lmtInstance, MotionTable table, GpWindow window, out string report)
        {
            report = "";

            if (!TryLocate(lmtInstance, window.MotionId, out nint kf, out int count))
                return false;

            if (table == null || !table.HasWindow)
                return false;

            if (table.OpenIdx >= count || table.CloseIdx >= count)
                return false;

            var res = Resolve(table, window);
            if (!res.Ok)
                return false;

            bool ok = WriteFrame(kf, table.OpenIdx, res.Start);
            ok &= WriteFrame(kf, table.CloseIdx, res.End);

            if (!ok)
            {
                Log.Error($"[GpTuner] m{window.MotionId}: keyframe write failed");
                return false;
            }

            report = $"{table.VanillaStart:0.#}-{table.VanillaEnd:0.#} -> {res.Start:0.#}-{res.End:0.#}";
            if (res.StartClamped) report += " [start clamped]";
            if (res.EndClamped) report += " [end clamped]";
            return true;
        }

        /// <summary>Writes the baseline frames back.</summary>
        public static bool Restore(nint lmtInstance, MotionTable table)
        {
            if (table == null || !table.HasWindow)
                return false;

            if (!TryLocate(lmtInstance, table.MotionId, out nint kf, out int count))
                return false;

            if (table.OpenIdx >= count || table.CloseIdx >= count)
                return false;

            bool ok = WriteFrame(kf, table.OpenIdx, table.VanillaStart);
            ok &= WriteFrame(kf, table.CloseIdx, table.VanillaEnd);
            return ok;
        }

        private static bool WriteFrame(nint keyframePtr, int index, float frame)
        {
            nint addr = keyframePtr + index * KeyframeSize + 0x0C;

            if (!MemWrite.TryWrite(addr, frame))
                return false;

            return MemSafe.TryRead(addr, out float back) && Math.Abs(back - frame) < 1e-3f;
        }
    }
}
