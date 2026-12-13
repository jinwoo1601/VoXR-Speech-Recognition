// ============================================================================
// Purpose:  The bridge's tap (adr-0016) as the recorder uses it: arm, drain,
//           disarm, and the two sticky overflow flags; a no-op off device
// Layer:    Assets.R5Recorder (host copy; not part of the package)
// Owns:     R5Tap (class)
// Depends:  BridgeNative (internal, via InternalsVisibleTo), Android only
// ============================================================================
using System;
#if UNITY_ANDROID && !UNITY_EDITOR
using VoXR.Native;
#endif

namespace R5Recorder
{
    // Contract: NativeBridge~/src/vosk_bridge.h. Arm discards undrained samples
    // and clears both flags; read the flags after the last drain.
    sealed class R5Tap
    {
        public bool IsArmed { get; private set; }

        public bool Arm()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                IsArmed = BridgeNative.vosk_bridge_tap_arm() == 0;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                IsArmed = false;
            }
#else
            IsArmed = false;
#endif
            return IsArmed;
        }

        public void Disarm()
        {
            if (!IsArmed)
                return;
            IsArmed = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            BridgeNative.vosk_bridge_tap_disarm();
#endif
        }

        // Moves up to buffer.Length samples, oldest first; returns how many.
        public int Drain(float[] buffer)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return BridgeNative.vosk_bridge_tap_drain(buffer, buffer.Length);
#else
            return 0;
#endif
        }

        public bool Overflowed
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return BridgeNative.vosk_bridge_tap_overflowed() != 0;
#else
                return false;
#endif
            }
        }

        public bool RingOverflowed
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return BridgeNative.vosk_bridge_tap_ring_overflowed() != 0;
#else
                return false;
#endif
            }
        }
    }
}
