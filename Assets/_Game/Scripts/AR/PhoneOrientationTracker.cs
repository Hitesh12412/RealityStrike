using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RealityStrike.AR
{
    // Provides drift-resistant world-space orientation (Unity +Z forward, +Y up, +X right)
    // across Android GameRotationVector / RotationVector, Gyroscope, Gravity+Compass fallback,
    // and Editor keyboard simulation.
    // Accounts for Unity InputSystem's AndroidCompensateRotationProcessor so landscape rotation
    // is never double-compensated!
    public sealed class PhoneOrientationTracker : MonoBehaviour
    {
        AttitudeSensor attitude;
        UnityEngine.InputSystem.Gyroscope gyro;
        GravitySensor gravity;
        Accelerometer accel;
        MagneticFieldSensor mag;
        bool enabledAttitude, enabledGyro, enabledGravity, enabledAccel, enabledMag;

        Quaternion simulatedRotation = Quaternion.identity;
        float yawOffsetDeg;
        float pitchOffsetDeg;
        bool hasYawOffset;
        bool lastReadValid;
        bool sensorLive;
        bool loggedSource;
        float activeElapsed;
        float flickCooldownUntil;
        bool flickQueued;
        Quaternion lastWorldRotation = Quaternion.identity;
        Quaternion lastRawLook = Quaternion.identity;
#if !UNITY_EDITOR
        Quaternion firstAttitudeSample;
#endif
        bool hasFirstAttitude;
        Vector2 lastAngularVel;
        float smoothedSpeed;
        double lastSampleTime;

        public bool HasGyroOrAttitude =>
#if UNITY_EDITOR
            false;
#else
            IsAttitudeAvailable() || (gyro != null && gyro.added && gyro.enabled);
#endif

        public bool SensorLive =>
#if UNITY_EDITOR
            true;
#else
            sensorLive || activeElapsed < 1.5f;
#endif

        public bool IsShaking => smoothedSpeed > 155f;

        public string ActiveSource =>
#if UNITY_EDITOR
            "EDITOR SIM";
#else
            IsAttitudeAvailable() && sensorLive ? (attitude.layout.Contains("GameRotation") ? "GYRO 360" : "ROTATION 360") :
            (gyro != null && gyro.added && gyro.enabled && sensorLive ? "GYRO 360" :
            (IsTiltFallbackAvailable() ? "TILT ONLY" : "NO GYRO"));
#endif

        public string SensorWarning
        {
            get
            {
#if UNITY_EDITOR
                return null;
#else
                if (IsShaking) return "Hold phone steady — keep targets locked.";
                if (activeElapsed >= 1.8f && !sensorLive && !HasGyroOrAttitude)
                    return "No gyro sensor detected — use AR TRAINING on a stable, well-lit empty spot.";
                if (activeElapsed >= 2.5f && !sensorLive)
                    return "Motion sensor settling — find a stable, empty spot and turn slowly.";
                return null;
#endif
            }
        }

        public Quaternion WorldRotation => lastWorldRotation;
        public Vector2 AngularVelocity => lastAngularVel; // (yaw deg/s, pitch deg/s)

        public void Begin()
        {
            attitude = InputSystem.devices.OfType<AttitudeSensor>()
                .OrderByDescending(s => s.layout.Contains("GameRotation"))
                .FirstOrDefault() ?? AttitudeSensor.current;
            if (attitude != null && !attitude.enabled)
            {
                enabledAttitude = true;
                InputSystem.EnableDevice(attitude);
                attitude.samplingFrequency = 60f;
            }
            gyro = UnityEngine.InputSystem.Gyroscope.current;
            if (gyro != null && !gyro.enabled)
            {
                enabledGyro = true;
                InputSystem.EnableDevice(gyro);
                gyro.samplingFrequency = 60f;
            }
            gravity = GravitySensor.current;
            if (gravity != null && !gravity.enabled)
            {
                enabledGravity = true;
                InputSystem.EnableDevice(gravity);
                gravity.samplingFrequency = 50f;
            }
            accel = Accelerometer.current;
            if (accel != null && !accel.enabled)
            {
                enabledAccel = true;
                InputSystem.EnableDevice(accel);
                accel.samplingFrequency = 50f;
            }
            mag = MagneticFieldSensor.current;
            if (mag != null && !mag.enabled)
            {
                enabledMag = true;
                InputSystem.EnableDevice(mag);
                mag.samplingFrequency = 30f;
            }

            activeElapsed = 0f;
            sensorLive = false;
            hasFirstAttitude = false;
            loggedSource = false;
            flickQueued = false;
            flickCooldownUntil = 0f;
            pitchOffsetDeg = 0f;
            lastSampleTime = Time.unscaledTimeAsDouble;
        }

        public void Stop()
        {
            if (enabledAttitude && attitude != null && attitude.added) InputSystem.DisableDevice(attitude);
            if (enabledGyro && gyro != null && gyro.added) InputSystem.DisableDevice(gyro);
            if (enabledGravity && gravity != null && gravity.added) InputSystem.DisableDevice(gravity);
            if (enabledAccel && accel != null && accel.added) InputSystem.DisableDevice(accel);
            if (enabledMag && mag != null && mag.added) InputSystem.DisableDevice(mag);
            enabledAttitude = enabledGyro = enabledGravity = enabledAccel = enabledMag = false;
            lastReadValid = false;
            sensorLive = false;
        }

        public void Recenter()
        {
            pitchOffsetDeg = 0f;
            if (!TryReadRawLook(out var raw, false))
            {
                simulatedRotation = Quaternion.identity;
                yawOffsetDeg = 0f;
                hasYawOffset = true;
                return;
            }
            var fwd = raw * Vector3.forward;
            var flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude > .001f)
            {
                yawOffsetDeg = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                hasYawOffset = true;
            }
        }

        public void RecenterGrip()
        {
            if (!TryReadRawLook(out var raw, false))
            {
                simulatedRotation = Quaternion.identity;
                yawOffsetDeg = 0f;
                pitchOffsetDeg = 0f;
                hasYawOffset = true;
                return;
            }
            var fwd = raw * Vector3.forward;
            var flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude > .001f)
            {
                yawOffsetDeg = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                hasYawOffset = true;
            }
            float rawPitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitchOffsetDeg = Mathf.Clamp(rawPitch, -35f, 35f);
        }

        public bool ConsumeFlickReload()
        {
            if (!flickQueued) return false;
            flickQueued = false;
            return true;
        }

        public void AddSimulatedDelta(float deltaYawDeg, float deltaPitchDeg)
        {
            var euler = simulatedRotation.eulerAngles;
            float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            float yaw = euler.y + deltaYawDeg;
            pitch = Mathf.Clamp(pitch + deltaPitchDeg, -72f, 72f);
            simulatedRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        public bool TryReadLook(out Quaternion qWorld, bool allowEditorInput = true)
        {
            float dtFrame = Mathf.Clamp(Time.unscaledDeltaTime, .004f, .1f);
            activeElapsed += dtFrame;

            if (!TryReadRawLook(out var raw, allowEditorInput))
            {
                qWorld = lastWorldRotation;
                lastAngularVel = Vector2.zero;
                return false;
            }
            if (!hasYawOffset)
            {
                var fwd = raw * Vector3.forward;
                var flat = new Vector3(fwd.x, 0f, fwd.z);
                if (flat.sqrMagnitude > .001f)
                    yawOffsetDeg = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                hasYawOffset = true;
            }

            qWorld = Quaternion.Euler(0f, -yawOffsetDeg, 0f) * raw;
            if (Mathf.Abs(pitchOffsetDeg) > .01f)
                qWorld = qWorld * Quaternion.Euler(-pitchOffsetDeg, 0f, 0f);
            double now = Time.unscaledTimeAsDouble;
            float dt = Mathf.Max((float)(now - lastSampleTime), .005f);
            lastSampleTime = now;

            if (lastReadValid)
            {
                Quaternion delta = Quaternion.Inverse(lastRawLook) * qWorld;
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                Vector3 w = axis * (angle / dt);
                lastAngularVel = new Vector2(w.y, w.x);
                float speed = Mathf.Abs(angle) / dt;
                smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, dt * 8f);
                if (Time.unscaledTime >= flickCooldownUntil && Mathf.Abs(w.x) > 250f && speed > 275f)
                {
                    flickQueued = true;
                    flickCooldownUntil = Time.unscaledTime + .95f;
                }
            }
            else
            {
                lastAngularVel = Vector2.zero;
                lastReadValid = true;
            }
            lastRawLook = qWorld;
            lastWorldRotation = qWorld;

            if (!loggedSource && activeElapsed > 1.0f)
            {
                loggedSource = true;
                Debug.Log($"OrientationTracker: src={ActiveSource} live={sensorLive} attitude={attitude?.layout ?? "none"} gyro={gyro?.layout ?? "none"} grav={gravity?.layout ?? "none"} comp={InputSystem.settings.compensateForScreenOrientation}");
            }
            return true;
        }

        bool IsAttitudeAvailable() => attitude != null && attitude.added && attitude.enabled;
        bool IsTiltFallbackAvailable() => (gravity != null && gravity.added && gravity.enabled) || (accel != null && accel.added && accel.enabled);

        bool TryReadRawLook(out Quaternion look, bool allowEditorInput = true)
        {
            look = Quaternion.identity;
#if UNITY_EDITOR
            if (allowEditorInput)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    float dt = Time.unscaledDeltaTime;
                    float yaw = ((kb.rightArrowKey.isPressed || kb.dKey.isPressed) ? 1f : 0f)
                              - ((kb.leftArrowKey.isPressed || kb.aKey.isPressed) ? 1f : 0f);
                    float pitch = ((kb.downArrowKey.isPressed || kb.sKey.isPressed) ? 1f : 0f)
                                - ((kb.upArrowKey.isPressed || kb.wKey.isPressed) ? 1f : 0f);
                    if (yaw != 0f || pitch != 0f)
                        AddSimulatedDelta(yaw * 85f * dt, pitch * 65f * dt);
                }
            }
            look = simulatedRotation;
            return true;
#else
            // 1. Primary: Android GameRotationVector / RotationVector (drift-free, magnetic-immune indoors).
            // NOTE: Unity InputSystem's AndroidCompensateRotationProcessor ALREADY applies LandscapeLeft / LandscapeRight
            // compensation when InputSystem.settings.compensateForScreenOrientation is true! Do NOT double-rotate.
            if (IsAttitudeAvailable())
            {
                Quaternion raw = attitude.attitude.ReadValue();
                float magSq = Quaternion.Dot(raw, raw);
                if (magSq > .25f)
                {
                    raw = raw.normalized;
                    if (!hasFirstAttitude) { firstAttitudeSample = raw; hasFirstAttitude = true; }
                    else if (Quaternion.Angle(firstAttitudeSample, raw) > .15f || Quaternion.Angle(Quaternion.identity, raw) > .5f)
                        sensorLive = true;

                    // Convert ENU right-handed sensor frame to Unity left-handed (+Z forward, +Y up, +X right).
                    Quaternion qUnity = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(raw.x, raw.y, -raw.z, -raw.w);
                    if (!InputSystem.settings.compensateForScreenOrientation)
                    {
                        float fix = Screen.orientation == ScreenOrientation.LandscapeRight ? 90f :
                                    Screen.orientation == ScreenOrientation.LandscapeLeft ? -90f : 0f;
                        qUnity = qUnity * Quaternion.Euler(0f, 0f, fix);
                    }
                    look = qUnity;
                    return true;
                }
            }

            // 2. Secondary: Complementary gyro + gravity tilt fusion (prevents pitch/roll drift over long matches).
            if (gyro != null && gyro.added && gyro.enabled)
            {
                Vector3 w = gyro.angularVelocity.ReadValue() * Mathf.Rad2Deg;
                if (w.sqrMagnitude > .05f) sensorLive = true;
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .08f);
                simulatedRotation = Quaternion.Normalize(simulatedRotation * Quaternion.Euler(-w.x * dt, -w.y * dt, w.z * dt * .35f));
                Vector3 gSample = gravity != null && gravity.added && gravity.enabled ? gravity.gravity.ReadValue()
                    : (accel != null && accel.added && accel.enabled ? accel.acceleration.ReadValue() : Vector3.zero);
                if (gSample.sqrMagnitude > .3f)
                {
                    Vector3 up = (-gSample).normalized;
                    float gravPitch = Mathf.Asin(Mathf.Clamp(up.z, -1f, 1f)) * Mathf.Rad2Deg;
                    var fwd = simulatedRotation * Vector3.forward;
                    float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                    var gravTarget = Quaternion.Euler(gravPitch, yaw, 0f);
                    simulatedRotation = Quaternion.Slerp(simulatedRotation, gravTarget, dt * 1.4f);
                }
                look = simulatedRotation;
                return true;
            }

            // 3. Fallback: Gravity / Accelerometer pitch & roll + optional Magnetometer compass heading.
            Vector3 g = Vector3.zero;
            if (gravity != null && gravity.added && gravity.enabled) g = gravity.gravity.ReadValue();
            else if (accel != null && accel.added && accel.enabled) g = accel.acceleration.ReadValue();

            if (g.sqrMagnitude > .2f)
            {
                sensorLive = true;
                Vector3 up = (-g).normalized; // gravity points down, so -g is sky/up in device frame
                float pitch = Mathf.Asin(Mathf.Clamp(up.z, -1f, 1f)) * Mathf.Rad2Deg;
                float yaw = simulatedRotation.eulerAngles.y;
                if (mag != null && mag.added && mag.enabled)
                {
                    Vector3 m = mag.magneticField.ReadValue();
                    if (m.sqrMagnitude > 1f)
                    {
                        Vector3 east = Vector3.Cross(m, up);
                        if (east.sqrMagnitude > .001f)
                        {
                            east.Normalize();
                            Vector3 north = Vector3.Cross(up, east).normalized;
                            float targetYaw = Mathf.Atan2(east.z, north.z) * Mathf.Rad2Deg;
                            yaw = Mathf.LerpAngle(yaw, targetYaw, Time.unscaledDeltaTime * 4f);
                        }
                    }
                }
                simulatedRotation = Quaternion.Slerp(simulatedRotation, Quaternion.Euler(pitch, yaw, 0f), Time.unscaledDeltaTime * 6f);
                look = simulatedRotation;
                return true;
            }

            look = simulatedRotation;
            return true;
#endif
        }

        void OnDestroy() => Stop();
    }
}
