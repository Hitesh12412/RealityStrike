using RealityStrike.Domain;
using UnityEngine;

namespace RealityStrike.Presentation
{
    // Attached to each invisible BoxCollider child of an InvisibleBodyRig.
    public sealed class BodyPartMarker : MonoBehaviour
    {
        public ulong OwnerSeatId { get; internal set; }
        public BodyPart Part { get; internal set; }
        public int Damage { get; internal set; }
        public string ZoneLabel { get; internal set; }
        public InvisibleBodyRig Rig { get; internal set; }
    }

    // Purely invisible 3D human body-part BoxCollider rig (ZERO MeshRenderer / ZERO visible box).
    // Positioned at each rival's world-anchored spot and scaled to real standing human meters.
    // Built so future on-device pose detection (e.g. ARKit / MediaPipe) can drive UpdateBoxWorld(...)
    // without changing combat raycasting or host-authoritative validation.
    public sealed class InvisibleBodyRig : MonoBehaviour
    {
        public ulong OwnerSeatId { get; private set; }
        BoxCollider[] colliders;

        public static InvisibleBodyRig Create(ulong seatId, string alias, Transform parent = null)
        {
            var root = new GameObject("InvisibleBody_" + alias);
            if (parent) root.transform.SetParent(parent, false);
            var rig = root.AddComponent<InvisibleBodyRig>();
            rig.Build(seatId);
            return rig;
        }

        void Build(ulong seatId)
        {
            OwnerSeatId = seatId;
            var zones = BodyHitbox.Zones;
            colliders = new BoxCollider[zones.Length];
            for (int i = 0; i < zones.Length; i++)
            {
                var z = zones[i];
                var child = new GameObject("Box_" + z.Part);
                child.transform.SetParent(transform, false);
                child.transform.localPosition = new Vector3(z.CenterX, z.CenterY, 0f);
                child.transform.localRotation = Quaternion.identity;

                // Invisible trigger box only — strictly no MeshRenderer or wireframe!
                var box = child.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(z.SizeX, z.SizeY, z.SizeZ);
                box.center = Vector3.zero;

                var marker = child.AddComponent<BodyPartMarker>();
                marker.OwnerSeatId = seatId;
                marker.Part = z.Part;
                marker.Damage = z.Damage;
                marker.ZoneLabel = z.Label;
                marker.Rig = this;

                colliders[i] = box;
            }
        }

        // Convert a world hit point inside one of the invisible boxes back into canonical rival local meters.
        public Vector2 WorldToBodyMeters(Vector3 worldHit)
        {
            Vector3 local = transform.InverseTransformPoint(worldHit);
            return new Vector2(local.x, local.y);
        }

        // Raycast across all active invisible body rigs from a camera screen point.
        public static bool RaycastScreen(Camera cam, Vector2 screenPoint, out BodyPartMarker marker,
            out Vector2 bodyMeters, out float distanceMeters, float maxDistance = 40f)
        {
            marker = null;
            bodyMeters = Vector2.zero;
            distanceMeters = maxDistance;
            if (!cam) return false;

            Ray ray = cam.ScreenPointToRay(screenPoint);
            var hits = Physics.RaycastAll(ray, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var m = hits[i].collider.GetComponent<BodyPartMarker>();
                if (!m || !m.Rig || !m.Rig.gameObject.activeInHierarchy) continue;
                if (hits[i].distance < closest)
                {
                    closest = hits[i].distance;
                    marker = m;
                    bodyMeters = m.Rig.WorldToBodyMeters(hits[i].point);
                    distanceMeters = hits[i].distance;
                }
            }
            return marker != null;
        }
    }
}
