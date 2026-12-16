using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using PoseBackend = RealityStrike.AR.IosDuelPose;
#elif UNITY_ANDROID && !UNITY_EDITOR
using PoseBackend = RealityStrike.AR.AndroidDuelPose;
#endif

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RealityStrike.PlayMode")]

namespace RealityStrike.AR
{
    // One outstanding image per phone. No backlog, image persistence, or networked landmarks.
    public sealed class DuelPoseFeed : IDisposable
    {
        public const int MaxPeople = 4;
        public const int Stride = 13 * 3;
        public const float Lifetime = .18f;

        public readonly float[] Joints = new float[MaxPeople * Stride];
        public readonly Vector3[] ShirtColors = new Vector3[MaxPeople];
        public int Count { get; private set; }
        public int Revision { get; private set; }
        public float CapturedAt { get; private set; } = float.NegativeInfinity;
        public bool Available { get; private set; }
        public bool Fresh => Available && Time.realtimeSinceStartup - CapturedAt <= Lifetime;

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        PoseBackend detector;
        readonly PreviewSampler sampler = new();
        int sequence, pending, orientation;
        float submittedAt, nextCapture;
        Rect crop;
        Vector2 frameSize;
#endif

        public DuelPoseFeed()
        {
#if UNITY_EDITOR
            Available = true;
#elif UNITY_IOS || UNITY_ANDROID
            try
            {
                detector = new PoseBackend();
                Available = detector.Available;
            }
            catch (Exception e) { Debug.LogWarning($"Pose tracking unavailable ({e.GetType().Name})"); }
#endif
        }

        internal void Invalidate()
        {
            CapturedAt = float.NegativeInfinity;
            Count = 0;
            Revision++;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            // Discard the in-flight result even if a camera resumes immediately.
            submittedAt = float.NegativeInfinity;
#endif
        }

        internal void Update(WebCamTexture stream, Vector2 viewport, int angle, Rect uv)
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (!Available) return;
            try
            {
                if (orientation != angle || crop != uv || frameSize != viewport)
                {
                    orientation = angle;
                    crop = uv;
                    frameSize = viewport;
                    Invalidate();
                }
                if (!detector.Available) { Available = false; Invalidate(); return; }
                float now = Time.realtimeSinceStartup;
                if (pending != 0)
                {
                    int people = detector.Poll(Joints, out int id);
                    if (people < 0)
                    {
                        if (now - nextCapture > 5f) { Available = false; Invalidate(); }
                        return;
                    }
                    if (id == pending && now - submittedAt <= Lifetime)
                    {
                        CapturedAt = submittedAt;
                        Count = Mathf.Clamp(people, 0, MaxPeople);
                        for (int i = 0; i < Count; ++i)
                            ShirtColors[i] = sampler.ShirtColor(Joints, i * Stride);
                        Revision++;
                    }
                    else Invalidate();
                    pending = 0;
                }

                if (!stream.didUpdateThisFrame || now < nextCapture) return;
                nextCapture = now + 1f / 24f;
                sampler.Read(stream, viewport, angle, uv);
                if (detector.Submit(sampler.Bytes, sampler.Width, sampler.Height, ++sequence))
                {
                    submittedAt = now;
                    pending = sequence;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Pose processing interrupted ({e.GetType().Name})");
                Invalidate();
                Available = false;
            }
#endif
        }

#if UNITY_EDITOR
        // Tests inject detections explicitly. An editor preview has no default target.
        public void Preview(float[] joints, Vector3[] colors)
        {
            Count = Mathf.Min(MaxPeople, joints.Length / Stride);
            Array.Copy(joints, Joints, Count * Stride);
            Array.Copy(colors, ShirtColors, Count);
            CapturedAt = Time.realtimeSinceStartup;
            Revision++;
        }
#endif

        public void Dispose()
        {
            Invalidate();
            Available = false;
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            detector?.Dispose();
            detector = null;
#endif
        }
    }

    // Sample the same cropped RawImage shown to the player. Unity stores WebCamTexture
    // rows bottom-up. Both native backends expect upright RGBA rows starting at the top.
    internal sealed class PreviewSampler
    {
        public byte[] Bytes { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        Color32[] pixels;
        int[] cols, rows;

        public void Read(WebCamTexture stream, Vector2 viewport, int angle, Rect uv)
        {
            int w = stream.width, h = stream.height;
            if (pixels == null || pixels.Length != w * h) pixels = new Color32[w * h];
            pixels = stream.GetPixels32(pixels);
#if UNITY_ANDROID
            const int edge = 256;
#else
            const int edge = 512;
#endif
            Sample(pixels, w, h, edge, Mathf.Max(1, Mathf.RoundToInt(edge * viewport.y / viewport.x)), angle, uv);
        }

        internal void Sample(Color32[] src, int w, int h, int width, int height, int angle, Rect uv)
        {
            if (Width != width || Height != height)
            {
                Width = width;
                Height = height;
                Bytes = new byte[Width * Height * 4];
                cols = new int[Width];
                rows = new int[Height];
            }
            bool sideways = angle == 90 || angle == 270;
            int X(float u) => Mathf.Clamp((int)((uv.x + u * uv.width) * w), 0, w - 1);
            int Y(float v) => Mathf.Clamp((int)((uv.y + v * uv.height) * h), 0, h - 1) * w;
            for (int x = 0; x < Width; x++)
            {
                float u = (x + .5f) / Width;
                if (angle == 180 || angle == 270) u = 1f - u;
                cols[x] = sideways ? Y(u) : X(u);
            }
            for (int y = 0; y < Height; y++)
            {
                float v = (y + .5f) / Height;
                if (angle == 0 || angle == 270) v = 1f - v;
                rows[y] = sideways ? X(v) : Y(v);
            }
            int dst = 0;
            for (int y = 0; y < Height; ++y)
            for (int x = 0; x < Width; ++x)
            {
                Color32 c = src[rows[y] + cols[x]];
                Bytes[dst++] = c.r;
                Bytes[dst++] = c.g;
                Bytes[dst++] = c.b;
                Bytes[dst++] = 255;
            }
        }

        // A short-lived local colour sample helps associate players in 3–4 player
        // rooms after they move out of view. It never identifies a face.
        public Vector3 ShirtColor(float[] joints, int offset)
        {
            Vector2 Point(int index) => new(joints[offset + index * 3], joints[offset + index * 3 + 1]);
            Vector2 shoulders = (Point(1) + Point(2)) * .5f;
            Vector2 hips = (Point(7) + Point(8)) * .5f;
            if (joints[offset + 23] < .3f || joints[offset + 26] < .3f) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            for (int row = 0; row < 5; row++)
            for (int col = -2; col <= 2; col++)
            {
                var p = Vector2.Lerp(shoulders, hips, .3f + row * .10f) + (Point(1) - Point(2)) * (col * .11f);
                int x = Mathf.Clamp((int)(p.x * Width), 0, Width - 1);
                int y = Mathf.Clamp((int)((1 - p.y) * Height), 0, Height - 1);
                int i = 4 * (y * Width + x);
                sum += new Vector3(Bytes[i], Bytes[i + 1], Bytes[i + 2]);
            }
            return sum / (25 * 255f);
        }
    }
}
