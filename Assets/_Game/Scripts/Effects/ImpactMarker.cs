using System.Collections.Generic;
using UnityEngine;

namespace RealityStrike.Effects
{
    public enum ImpactKind
    {
        Surface = 0,
        DroneHit = 1,
        CritHit = 2
    }

    // Renders a fast ballistic/energy tracer from the barrel and a crisp 3D touch-point symbol
    // (~1.0s duration) at the exact 3D impact point on drones, rivals, or real-world AR surfaces.
    public sealed class ImpactMarker : MonoBehaviour
    {
        const float SymbolLifetime = .95f;
        const float SparkLifetime = .24f;
        const float TracerLifetime = .07f;

        static Material sharedMaterial;
        static Mesh sharedRingMesh;
        static Mesh sharedCrossMesh;
        static Mesh sharedSparkMesh;
        static Mesh sharedTracerMesh;

        Transform ringT, crossT, sparkT, tracerT;
        float age;
        float baseScale;
        bool isTracerOnly;
        Camera faceCamera;

        public static void SpawnShotVisuals(Camera cam, Vector3 muzzleWorld, Vector3 hitWorld, Vector3 hitNormal, ImpactKind kind, bool hasImpactSymbol = true)
        {
            if (cam == null) return;
            EnsureAssets();

            // 1. Muzzle-to-impact tracer streak
            Vector3 delta = hitWorld - muzzleWorld;
            float dist = delta.magnitude;
            if (dist > .08f)
            {
                var tracerGo = new GameObject("ShotTracer");
                var tracer = tracerGo.AddComponent<ImpactMarker>();
                tracer.InitTracer(muzzleWorld, delta / dist, dist, kind);
            }

            if (!hasImpactSymbol) return;

            // 2. Exact ~1 second bullet-touch symbol at hitWorld
            var go = new GameObject("BulletTouchSymbol");
            var marker = go.AddComponent<ImpactMarker>();
            marker.InitSymbol(cam, hitWorld, hitNormal, kind);
        }

        void InitTracer(Vector3 origin, Vector3 dir, float length, ImpactKind kind)
        {
            isTracerOnly = true;
            age = 0f;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(dir, Vector3.up));
            var mf = gameObject.AddComponent<MeshFilter>();
            var mr = gameObject.AddComponent<MeshRenderer>();
            mf.sharedMesh = sharedTracerMesh;
            mr.sharedMaterial = sharedMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            Color col = kind == ImpactKind.CritHit ? new Color(1f, .35f, .18f, 1f)
                : kind == ImpactKind.DroneHit ? new Color(1f, .78f, .24f, 1f)
                : new Color(.45f, .92f, 1f, 1f);
            block.SetColor("_FlashColor", col);
            block.SetFloat("_FlashPower", 0f);
            mr.SetPropertyBlock(block);
            float thickness = kind == ImpactKind.CritHit ? 1.35f : 1f;
            transform.localScale = new Vector3(thickness, thickness, length);
            tracerT = transform;
        }

        void InitSymbol(Camera cam, Vector3 worldPos, Vector3 normal, ImpactKind kind)
        {
            isTracerOnly = false;
            age = 0f;
            faceCamera = cam;
            float camDist = cam ? Mathf.Clamp(Vector3.Distance(cam.transform.position, worldPos), .6f, 14f) : 2.5f;
            baseScale = Mathf.Clamp(camDist * .095f, .09f, .42f) * (kind == ImpactKind.CritHit ? 1.25f : 1f);

            Vector3 fwd = cam ? (cam.transform.position - worldPos) : normal;
            if (fwd.sqrMagnitude < .0001f) fwd = Vector3.forward;
            transform.SetPositionAndRotation(worldPos + fwd.normalized * .025f, Quaternion.LookRotation(fwd.normalized, Vector3.up));

            Color32 ringCol = kind == ImpactKind.CritHit ? new Color32(255, 62, 42, 255)
                : kind == ImpactKind.DroneHit ? new Color32(255, 168, 48, 255)
                : new Color32(84, 232, 255, 255);
            Color32 crossCol = kind == ImpactKind.CritHit ? new Color32(255, 224, 140, 255)
                : kind == ImpactKind.DroneHit ? new Color32(255, 240, 180, 255)
                : new Color32(220, 250, 255, 255);

            ringT = CreatePart("TouchRing", sharedRingMesh, ringCol);
            crossT = CreatePart("TouchCross", sharedCrossMesh, crossCol);
            sparkT = CreatePart("TouchSparks", sharedSparkMesh, ringCol);
            ringT.localScale = Vector3.one * (baseScale * .45f);
            crossT.localScale = Vector3.one * (baseScale * .65f);
            sparkT.localScale = Vector3.one * (baseScale * .75f);
        }

        Transform CreatePart(string partName, Mesh mesh, Color32 tint)
        {
            var child = new GameObject(partName);
            child.transform.SetParent(transform, false);
            var tinted = Instantiate(mesh);
            var colors = new Color32[tinted.vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = tint;
            tinted.colors32 = colors;

            var mf = child.AddComponent<MeshFilter>();
            var mr = child.AddComponent<MeshRenderer>();
            mf.sharedMesh = tinted;
            mr.sharedMaterial = sharedMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return child.transform;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (isTracerOnly)
            {
                float t = Mathf.Clamp01(age / TracerLifetime);
                if (t >= 1f) { Destroy(gameObject); return; }
                var s = tracerT.localScale;
                tracerT.localScale = new Vector3(1f - t * .75f, 1f - t * .75f, s.z);
                return;
            }

            if (age >= SymbolLifetime)
            {
                Destroy(gameObject);
                return;
            }

            if (faceCamera)
            {
                Vector3 toCam = faceCamera.transform.position - transform.position;
                if (toCam.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.LookRotation(toCam.normalized, faceCamera.transform.up);
            }

            // Snap in fast (0..0.08s), hold crisp readable bullet-touch mark (0.08..0.72s), fade/shrink cleanly (0.72..0.95s)
            float inT = Mathf.Clamp01(age / .08f);
            float outT = age > .72f ? Mathf.Clamp01((age - .72f) / (SymbolLifetime - .72f)) : 0f;
            float ringCurve = Mathf.Sin(inT * Mathf.PI * .5f) * (1f - outT * outT);
            float pulse = 1f + .08f * Mathf.Sin(age * 24f);

            if (ringT)
            {
                ringT.localScale = Vector3.one * (baseScale * Mathf.Lerp(.4f, 1.15f, ringCurve) * pulse);
                ringT.localRotation = Quaternion.Euler(0f, 0f, -age * 95f);
            }
            if (crossT)
            {
                float crossScale = baseScale * (1.05f * Mathf.Sin(inT * Mathf.PI * .5f)) * (1f - outT);
                crossT.localScale = Vector3.one * crossScale;
            }
            if (sparkT)
            {
                if (age >= SparkLifetime)
                {
                    if (sparkT.gameObject.activeSelf) sparkT.gameObject.SetActive(false);
                }
                else
                {
                    float st = age / SparkLifetime;
                    sparkT.localScale = Vector3.one * (baseScale * Mathf.Lerp(.75f, 2.15f, 1f - (1f - st) * (1f - st)));
                    sparkT.localRotation = Quaternion.Euler(0f, 0f, st * 48f);
                }
            }
        }

        void OnDestroy()
        {
            if (isTracerOnly) return;
            DestroyChildMesh(ringT);
            DestroyChildMesh(crossT);
            DestroyChildMesh(sparkT);
        }

        static void DestroyChildMesh(Transform t)
        {
            if (!t) return;
            var mf = t.GetComponent<MeshFilter>();
            if (mf && mf.sharedMesh) Destroy(mf.sharedMesh);
        }

        static void EnsureAssets()
        {
            if (!sharedMaterial)
            {
                var shader = Shader.Find("RealityStrike/StudioShell") ?? Shader.Find("Universal Render Pipeline/Unlit");
                sharedMaterial = new Material(shader);
            }
            if (!sharedRingMesh) sharedRingMesh = BuildRingMesh(.62f, .86f, 28, .08f);
            if (!sharedCrossMesh) sharedCrossMesh = BuildCrossMesh();
            if (!sharedSparkMesh) sharedSparkMesh = BuildSparkMesh();
            if (!sharedTracerMesh) sharedTracerMesh = BuildTracerMesh();
        }

        static Mesh BuildRingMesh(float inner, float outer, int segs, float thickness)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color32>();
            var tris = new List<int>();
            var c = new Color32(255, 255, 255, 255);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0i = new(Mathf.Cos(a0) * inner, Mathf.Sin(a0) * inner, 0f);
                Vector3 p0o = new(Mathf.Cos(a0) * outer, Mathf.Sin(a0) * outer, 0f);
                Vector3 p1o = new(Mathf.Cos(a1) * outer, Mathf.Sin(a1) * outer, 0f);
                Vector3 p1i = new(Mathf.Cos(a1) * inner, Mathf.Sin(a1) * inner, 0f);
                AddQuad(verts, norms, cols, tris, p0i, p0o, p1o, p1i, Vector3.forward, c);
                AddQuad(verts, norms, cols, tris, p1i, p1o, p0o, p0i, Vector3.back, c);
            }
            return BakeRuntimeMesh("ImpactRing", verts, norms, cols, tris);
        }

        static Mesh BuildCrossMesh()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color32>();
            var tris = new List<int>();
            var c = new Color32(255, 255, 255, 255);
            // Center dot
            AddBox(verts, norms, cols, tris, Vector3.zero, new Vector3(.18f, .18f, .04f), 0f, c);
            // 4 diagonal X-ticks framing the exact bullet touch point
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 dir = new(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                AddBox(verts, norms, cols, tris, dir * .38f, new Vector3(.34f, .085f, .04f), 45f + i * 90f, c);
            }
            return BakeRuntimeMesh("ImpactCross", verts, norms, cols, tris);
        }

        static Mesh BuildSparkMesh()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color32>();
            var tris = new List<int>();
            var c = new Color32(255, 255, 255, 255);
            for (int i = 0; i < 6; i++)
            {
                float angDeg = i * 60f + 15f;
                float ang = angDeg * Mathf.Deg2Rad;
                Vector3 dir = new(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                AddBox(verts, norms, cols, tris, dir * .75f, new Vector3(.42f, .06f, .03f), angDeg, c);
            }
            return BakeRuntimeMesh("ImpactSparks", verts, norms, cols, tris);
        }

        static Mesh BuildTracerMesh()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color32>();
            var tris = new List<int>();
            var c = new Color32(255, 240, 170, 255);
            float r = .0075f;
            Vector3[] ring0 = { new(-r, -r, 0f), new(r, -r, 0f), new(r, r, 0f), new(-r, r, 0f) };
            Vector3[] ring1 = { new(-r * .5f, -r * .5f, 1f), new(r * .5f, -r * .5f, 1f), new(r * .5f, r * .5f, 1f), new(-r * .5f, r * .5f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Vector3 n = (ring0[i] + ring0[next]).normalized;
                AddQuad(verts, norms, cols, tris, ring0[i], ring0[next], ring1[next], ring1[i], n, c);
            }
            return BakeRuntimeMesh("ShotTracer", verts, norms, cols, tris);
        }

        static void AddBox(List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> t,
            Vector3 center, Vector3 size, float zRotDeg, Color32 col)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, zRotDeg);
            Vector3 hx = rot * new Vector3(size.x * .5f, 0f, 0f);
            Vector3 hy = rot * new Vector3(0f, size.y * .5f, 0f);
            Vector3 p0 = center - hx - hy;
            Vector3 p1 = center + hx - hy;
            Vector3 p2 = center + hx + hy;
            Vector3 p3 = center - hx + hy;
            AddQuad(v, n, c, t, p0, p1, p2, p3, Vector3.forward, col);
            AddQuad(v, n, c, t, p3, p2, p1, p0, Vector3.back, col);
        }

        static void AddQuad(List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> t,
            Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 norm, Color32 col)
        {
            int idx = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            n.Add(norm); n.Add(norm); n.Add(norm); n.Add(norm);
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
            t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        static Mesh BakeRuntimeMesh(string label, List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> t)
        {
            var m = new Mesh { name = label };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
