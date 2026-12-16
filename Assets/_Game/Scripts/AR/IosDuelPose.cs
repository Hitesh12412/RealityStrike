#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace RealityStrike.AR
{
    // Called from the Unity thread. The native worker owns only its transient
    // input copy and a session-specific slot for the latest completed result.
    internal sealed class IosDuelPose : IDisposable
    {
        const int ResultSize = 4 * 13 * 3;
        IntPtr session = RSDuelPoseCreate();
        public bool Available => session != IntPtr.Zero;

        public bool Submit(byte[] pixels, int width, int height, int sequence)
        {
            if (!Available || pixels == null || width <= 0 || height <= 0 ||
                (long)width * height > pixels.Length / 4) return false;
            return RSDuelPoseSubmit(session, pixels, width, height, sequence) != 0;
        }

        public int Poll(float[] joints, out int sequence)
        {
            sequence = 0;
            if (!Available || joints == null || joints.Length < ResultSize) return -1;
            return RSDuelPosePoll(session, joints, out sequence);
        }

        public void Dispose()
        {
            if (!Available) return;
            RSDuelPoseRelease(session);
            session = IntPtr.Zero;
        }

        [DllImport("__Internal")] static extern IntPtr RSDuelPoseCreate();
        [DllImport("__Internal")] static extern void RSDuelPoseRelease(IntPtr session);
        [DllImport("__Internal")] static extern int RSDuelPoseSubmit(
            IntPtr session, [In] byte[] pixels, int width, int height, int sequence);
        [DllImport("__Internal")] static extern int RSDuelPosePoll(
            IntPtr session, [Out] float[] joints, out int sequence);
    }
}
#endif
