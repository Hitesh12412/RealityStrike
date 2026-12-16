using UnityEngine;

namespace RealityStrike.Effects
{
    // Decoupled runtime articulated hand & finger motion controller.
    // Drives realistic dual-hand spring recoil lag, independent trigger-finger squeeze,
    // weapon-turn grip shift, and 6-stage tactical reload choreography cleanly separated
    // from weapon receiver/slide logic in BlasterView.
    public sealed class TacticalHandRig : MonoBehaviour
    {
        [SerializeField] Transform rightHandPivot;
        [SerializeField] Transform leftHandPivot;
        [SerializeField] Transform triggerFingerPivot;
        [SerializeField] bool isPistol;

        float leftLagZ, leftLagPitch, leftLagYaw;
        float leftVelZ, leftVelPitch, leftVelYaw;
        float rightWristPitch, rightWristVel;
        float triggerSqueeze, triggerVel;

        public void Configure(Transform rightPivot, Transform leftPivot, Transform trigPivot, bool pistol)
        {
            rightHandPivot = rightPivot;
            leftHandPivot = leftPivot;
            triggerFingerPivot = trigPivot;
            isPistol = pistol;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        public void ResetPose()
        {
            leftLagZ = leftLagPitch = leftLagYaw = 0f;
            leftVelZ = leftVelPitch = leftVelYaw = 0f;
            rightWristPitch = rightWristVel = 0f;
            triggerSqueeze = triggerVel = 0f;
            if (rightHandPivot) { rightHandPivot.localPosition = Vector3.zero; rightHandPivot.localRotation = Quaternion.identity; }
            if (leftHandPivot) { leftHandPivot.localPosition = Vector3.zero; leftHandPivot.localRotation = Quaternion.identity; }
            if (triggerFingerPivot) triggerFingerPivot.localRotation = Quaternion.identity;
        }

        public void OnShot(float power, float adsBlend, float swaySign)
        {
            float scale = Mathf.Lerp(1f, isPistol ? .56f : .48f, adsBlend);
            // Elastic support-hand recoil lag so hands feel physically weighted instead of fused rigid
            leftVelZ += .19f * power * scale;
            leftVelPitch += 34f * power * scale;
            leftVelYaw += swaySign * 14f * power * scale;
            // Subtle right wrist flexion
            rightWristVel -= 18f * power * scale;
            // Crisp trigger-finger squeeze back
            triggerVel += 380f;
        }

        public void OnDryFire()
        {
            triggerVel += 320f;
            rightWristVel -= 10f;
        }

        public void Step(float dt, float ads, bool reloading, float reloadProgress,
            float cantIn, float magDrop, float magCarry, float slideRack, Vector2 lookSway)
        {
            StepSpring(ref leftLagZ, ref leftVelZ, 320f, 24f, dt);
            StepSpring(ref leftLagPitch, ref leftVelPitch, 300f, 24f, dt);
            StepSpring(ref leftLagYaw, ref leftVelYaw, 260f, 22f, dt);
            StepSpring(ref rightWristPitch, ref rightWristVel, 380f, 26f, dt);
            StepSpring(ref triggerSqueeze, ref triggerVel, 540f, 28f, dt);

            float swayScale = Mathf.Lerp(1f, .24f, ads);
            if (rightHandPivot)
            {
                rightHandPivot.localPosition = Vector3.zero;
                rightHandPivot.localRotation = Quaternion.Euler(
                    rightWristPitch - lookSway.y * 42f * swayScale,
                    lookSway.x * 26f * swayScale,
                    0f);
            }

            if (triggerFingerPivot)
            {
                float squeeze = Mathf.Clamp(triggerSqueeze, 0f, 24f);
                triggerFingerPivot.localRotation = Quaternion.Euler(squeeze * .35f, -squeeze * .72f, 0f);
            }

            if (leftHandPivot)
            {
                if (isPistol)
                {
                    // Support hand drops below to retrieve fresh mag, tracks upward carrying mag straight into flared magwell,
                    // then lifts to slingshot/rack the serrated slide!
                    Vector3 magTravel = new Vector3(-.045f, -.22f, -.10f) * magDrop;
                    Vector3 rackReach = slideRack > .01f
                        ? new Vector3(-.018f, .095f, -.035f - .068f * slideRack)
                        : Vector3.zero;
                    float pitchOff = leftLagPitch + magCarry * 14f + magDrop * 16f - slideRack * 18f;
                    leftHandPivot.localPosition = new Vector3(0f, 0f, leftLagZ) + magTravel + rackReach;
                    leftHandPivot.localRotation = Quaternion.Euler(pitchOff, leftLagYaw - 14f * cantIn, 18f * cantIn);
                }
                else
                {
                    Vector3 adsShift = Vector3.Lerp(Vector3.zero, new Vector3(.026f, -.048f, .018f), ads);
                    Vector3 magTravel = new Vector3(.022f, -.165f, -.145f) * magDrop;
                    Vector3 rackReach = slideRack > .01f
                        ? new Vector3(-.018f, .062f, -.175f - .072f * slideRack)
                        : Vector3.zero;
                    leftHandPivot.localPosition = adsShift + new Vector3(0f, 0f, leftLagZ) + magTravel + rackReach;
                    leftHandPivot.localRotation = Quaternion.Euler(
                        leftLagPitch + 18f * magDrop - 12f * slideRack,
                        leftLagYaw - 12f * cantIn,
                        16f * cantIn);
                }
            }
        }

        static void StepSpring(ref float value, ref float velocity, float stiffness, float damping, float dt)
        {
            float accel = -stiffness * value - damping * velocity;
            velocity += accel * dt;
            value += velocity * dt;
        }
    }
}
