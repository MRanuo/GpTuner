using System;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Components;
using SharpPluginLoader.Core.Entities;
using SharpPluginLoader.Core.Resources.Animation;

namespace GpTuner
{
    /// <summary>
    /// Plays a single motion on the local player so a human can identify which animation a motion id
    /// corresponds to.
    ///
    /// The LMT slot is not the weapon type id: it is the index the game assigned to that motion list
    /// on the animation layer. It is read from the player's current animation, which packs the slot
    /// in the high bits of the id, so a preview always plays on the motion list that is actually in
    /// use for the equipped weapon.
    /// </summary>
    public static class MotionPreview
    {
        private static int _pendingMotion = -1;
        private static uint _pendingLmt;
        private static bool _hasPending;

        /// <summary>Queues a preview for the given motion on a specific motion list slot.</summary>
        public static void Request(int motionId)
        {
            _pendingMotion = motionId;
            _pendingLmt = CurrentLmtSlot();
            _hasPending = true;
        }

        public static int Pending => _hasPending ? _pendingMotion : -1;

        public static void Stop()
        {
            _pendingMotion = -1;
            _hasPending = false;
        }

        /// <summary>
        /// Slot of the motion list currently driving the player's animation. Falls back to 0 when the
        /// player is not readable, which makes the preview a no-op rather than playing a random list.
        /// </summary>
        private static uint CurrentLmtSlot()
        {
            try
            {
                var player = Player.MainPlayer;
                if (player == null)
                    return 0;

                var anim = player.CurrentAnimation;
                return anim.Lmt;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>Drives a queued preview. Returns true while a preview is active.</summary>
        public static bool Update(float deltaTime)
        {
            if (!_hasPending)
                return false;

            try
            {
                var player = Player.MainPlayer;
                if (player == null)
                    return true;

                var layer = player.AnimationLayer;
                if (layer == null)
                    return true;

                int motion = _pendingMotion;
                uint lmt = _pendingLmt;
                _hasPending = false;

                if (lmt == 0)
                {
                    Log.Warn($"[GpTuner] preview skipped: no active motion list slot");
                    return false;
                }

                var id = new AnimationId(lmt, (uint)motion);
                layer.DoAnimation(id, 0f, 0f, 0.6f, 0);

                Log.Info($"[GpTuner] preview: motion {motion} on lmt slot {lmt}");
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] preview failed: {e.Message}");
                _hasPending = false;
            }

            return true;
        }
    }
}
