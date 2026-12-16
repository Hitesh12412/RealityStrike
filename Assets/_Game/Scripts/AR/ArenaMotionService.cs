using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace RealityStrike.AR
{
    // Tracks optional local GPS + AR/Step motion without transmitting raw video or storing location history.
    public sealed class ArenaMotionService : MonoBehaviour
    {
        public static bool HasCameraPermission =>
#if UNITY_ANDROID && !UNITY_EDITOR
            Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
            true;
#endif

        public static bool HasLocationPermission =>
#if UNITY_ANDROID && !UNITY_EDITOR
            Permission.HasUserAuthorizedPermission(Permission.FineLocation);
#else
            true;
#endif

        public bool LocationActive { get; private set; }
        public float GpsAccuracy { get; private set; } = 999f;

        double originLat, originLon;
        bool hasGpsOrigin;
        StepCounter stepCounter;
        int lastStepCount = -1;
        bool enabledSteps;

        public void BeginTracking()
        {
            if (HasLocationPermission && Input.location.isEnabledByUser &&
                Input.location.status == UnityEngine.LocationServiceStatus.Stopped)
            {
                Input.location.Start(3f, 1.5f);
            }
            stepCounter = StepCounter.current;
            if (stepCounter != null)
            {
                enabledSteps = !stepCounter.enabled;
                InputSystem.EnableDevice(stepCounter);
                lastStepCount = stepCounter.stepCounter.ReadValue();
            }
        }

        public void StopTracking()
        {
            if (Input.location.status == UnityEngine.LocationServiceStatus.Running ||
                Input.location.status == UnityEngine.LocationServiceStatus.Initializing)
            {
                Input.location.Stop();
            }
            if (enabledSteps && stepCounter != null && stepCounter.added)
                InputSystem.DisableDevice(stepCounter);
            LocationActive = false;
            hasGpsOrigin = false;
            lastStepCount = -1;
        }

        public void ResetOrigin()
        {
            hasGpsOrigin = false;
            if (stepCounter != null && stepCounter.enabled)
                lastStepCount = stepCounter.stepCounter.ReadValue();
        }

        public Vector3 SampleStepDelta(Vector3 flatForward)
        {
            if (stepCounter == null || !stepCounter.enabled) return Vector3.zero;
            int current = stepCounter.stepCounter.ReadValue();
            if (lastStepCount < 0) { lastStepCount = current; return Vector3.zero; }
            int delta = current - lastStepCount;
            if (delta <= 0 || delta > 6) { lastStepCount = current; return Vector3.zero; }
            lastStepCount = current;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < .001f) flatForward = Vector3.forward;
            return flatForward.normalized * (delta * .62f);
        }

        public bool TryGetOutdoorGpsOffset(out Vector2 eastNorthMeters)
        {
            eastNorthMeters = Vector2.zero;
            if (Input.location.status != UnityEngine.LocationServiceStatus.Running)
            {
                LocationActive = false;
                return false;
            }
            var data = Input.location.lastData;
            GpsAccuracy = data.horizontalAccuracy;
            LocationActive = GpsAccuracy > 0f && GpsAccuracy <= 8f;
            if (!LocationActive) return false;
            if (!hasGpsOrigin)
            {
                originLat = data.latitude;
                originLon = data.longitude;
                hasGpsOrigin = true;
                return false;
            }
            double dLat = (data.latitude - originLat) * 111132.0;
            double dLon = (data.longitude - originLon) * 111320.0 * Mathf.Cos((float)(originLat * Mathf.Deg2Rad));
            eastNorthMeters = new Vector2((float)dLon, (float)dLat);
            return true;
        }

        void OnDestroy() => StopTracking();
    }
}
