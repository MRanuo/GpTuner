using System;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Resources;

namespace GpTuner
{
    /// <summary>
    /// Loads an LMT by its resource path, straight through the game's own resource manager.
    ///
    /// This is deliberately independent of the player, of the equipped weapon and of any animation
    /// layer slot: the weapon motion list is just a resource, so it can be requested by path and
    /// read even while standing in the hub with no weapon drawn.
    ///
    /// Path rules (verified against the game's path normaliser):
    ///   * no extension
    ///   * '/' and '\' are both accepted, '/' is rewritten to '\'
    ///   * a single leading '\' is stripped, repeated separators are collapsed
    ///   * comparison is a byte-exact CRC, so the case must match
    /// </summary>
    public static class LmtPathLoader
    {
        /// <summary>Charge blade motion lists, most specific first.</summary>
        private static readonly string[] ChargeBladePaths =
        {
            @"hm\wp\wp09\mot\w09_00\w09_00",
            @"hm\wp\wp09\mot\w09_00_fs\w09_00_fs",
            @"hm\wp\wp09\mot\wp09_tree\wp09_tree",
        };

        private const string MotionListDti = "rMotionList";

        /// <summary>
        /// Tries every known charge blade path and returns the first motion list that loads with at
        /// least one motion. The caller owns the returned list (a strong reference has already been
        /// taken, so it must be released when the plugin unloads).
        /// </summary>
        /// <summary>Loads one motion list by path; returns null when the path is not resolvable.</summary>
        public static MotionList? TryLoad(string path)
        {
            var dti = MtDti.Find(MotionListDti);
            if (dti == null)
            {
                Log.Error($"[GpTuner] DTI '{MotionListDti}' not found");
                return null;
            }

            if (string.IsNullOrEmpty(path))
                return null;

            return TryLoad(path, dti);
        }

        public static MotionList? TryLoadChargeBlade()
        {
            var dti = MtDti.Find(MotionListDti);
            if (dti == null)
            {
                Log.Error($"[GpTuner] DTI '{MotionListDti}' not found");
                return null;
            }

            foreach (var path in ChargeBladePaths)
            {
                var lmt = TryLoad(path, dti);
                if (lmt != null)
                    return lmt;
            }

            return null;
        }

        private static MotionList? TryLoad(string path, MtDti dti)
        {
            try
            {
                // 1. cheap probe: is it already resident? NoLoad never blocks and has no side effects
                var lmt = ResourceManager.GetResource<MotionList>(path, dti, LoadFlags.NoLoad);
                if (lmt != null && lmt.Instance != 0 && SafeMotionCount(lmt) > 0)
                {
                    lmt.MakeStrongRef();
                    Log.Info($"[GpTuner] LMT resident: {path} motions={SafeMotionCount(lmt)}");
                    return lmt;
                }

                // 2. ask the game to load it. Async keeps the main thread responsive.
                lmt = ResourceManager.GetResource<MotionList>(path, dti, LoadFlags.Async);
                if (lmt != null && lmt.Instance != 0)
                {
                    lmt.MakeStrongRef();
                    int count = SafeMotionCount(lmt);
                    Log.Info($"[GpTuner] LMT requested: {path} motions={count}");
                    if (count > 0)
                        return lmt;
                }
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] GetResource failed for '{path}': {e.Message}");
            }

            Log.Warn($"[GpTuner] LMT not available: {path}");
            return null;
        }

        private static int SafeMotionCount(MotionList lmt)
        {
            try
            {
                return lmt.Header.MotionCount;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
