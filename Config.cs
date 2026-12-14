using System.Collections.Generic;

namespace GpTuner
{
    /// <summary>
    /// One guard point window of a motion.
    ///
    /// The baseline frames come from the motion table dumped from the live LMT, never from current
    /// memory, so applying an offset twice can never accumulate and Restore always has a target.
    /// </summary>
    public class GpWindow
    {
        /// <summary>Only present in configs written by the full multi-weapon edition; ignored.</summary>
        public string WeaponKey { get; set; } = "cb";

        public int MotionId { get; set; }
        public string Name { get; set; } = "";

        /// <summary>Original name, used by the reset button.</summary>
        public string DefaultName { get; set; } = "";

        /// <summary>Frames to move the opening keyframe. Positive = earlier, negative = later.</summary>
        public float StartShift { get; set; }

        /// <summary>Frames to move the closing keyframe. Positive = later, negative = earlier.</summary>
        public float EndShift { get; set; }

        public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// Vanilla baseline of one motion's guard point window, taken once from the motion table.
    /// </summary>
    public class MotionTable
    {
        /// <summary>Only present in configs written by the full multi-weapon edition; ignored.</summary>
        public string WeaponKey { get; set; } = "cb";

        public int MotionId { get; set; }
        public int Frames { get; set; }
        public int OpenIdx { get; set; }
        public int CloseIdx { get; set; }
        public float VanillaStart { get; set; }
        public float VanillaEnd { get; set; }

        public bool HasWindow => OpenIdx >= 0 && CloseIdx >= 0;
    }

    /// <summary>Plugin configuration, stored as GpTuner.settings.json next to the plugin assembly.</summary>
    public class GpTunerConfig
    {
        public string Name { get; set; } = "GpTuner";
        public string Version { get; set; } = "3.0";

        /// <summary>Master switch: when false nothing is written to the game.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Vanilla baselines; filled from the motion dump, then edited by the user.</summary>
        public List<MotionTable> Tables { get; set; } = new();

        /// <summary>Per motion offsets applied on top of the baseline.</summary>
        public List<GpWindow> Windows { get; set; } = new();
    }
}
