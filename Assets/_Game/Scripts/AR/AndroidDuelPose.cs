#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Android;

namespace RealityStrike.AR
{
    // One in-flight request keeps old frames out of the inference queue. The sequence
    // belongs to the original camera capture, including time spent loading the model.
    internal sealed class AndroidDuelPose : IDisposable
    {
        const int PoseSize = 13 * 3;
        AndroidJavaObject detector;
        sbyte[] input;
        bool pending;
        int pendingSequence;

        public bool Available => detector != null;

        public AndroidDuelPose()
        {
            try
            {
                using var assets = AndroidApplication.currentActivity.Call<AndroidJavaObject>("getAssets");
                detector = new AndroidJavaObject("com.realitystrike.pose.DuelPose", assets);
            }
            catch (Exception ex) { Fail(ex); }
        }

        public bool Submit(byte[] pixels, int width, int height, int sequence)
        {
            if (!Available || pending || pixels == null || width < 1 || height < 1 ||
                pixels.Length != (long)width * height * 4) return false;
            try
            {
                // Java byte arrays are signed. JNI copies these bytes into a separate array
                // owned by the Java worker, so Unity can immediately reuse the frame.
                if (input == null || input.Length != pixels.Length) input = new sbyte[pixels.Length];
                Buffer.BlockCopy(pixels, 0, input, 0, pixels.Length);
                detector.Call("submit", input, width, height);
                pendingSequence = sequence;
                pending = true;
                return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }

        public int Poll(float[] joints, out int sequence)
        {
            sequence = 0;
            if (!pending) return -1;
            try
            {
                int count = detector.Call<int>("count");
                if (count == -1) return -1;
                pending = false;
                sequence = pendingSequence;
                if (count < 0 || count > 4)
                    throw new InvalidOperationException("Android pose detection failed.");
                if (count > 0)
                    Array.Copy(detector.Call<float[]>("joints"), joints, count * PoseSize);
                return count;
            }
            catch (Exception ex) { Fail(ex); return 0; }
        }

        void Fail(Exception ex)
        {
            Debug.LogWarning("Android body tracking unavailable. " + ex.Message);
            Dispose();
        }

        public void Dispose()
        {
            pending = false;
            input = null;
            if (detector == null) return;
            try { detector.Call("close"); }
            catch (AndroidJavaException ex) { Debug.LogWarning(ex.Message); }
            detector.Dispose();
            detector = null;
        }
    }
}
#endif
