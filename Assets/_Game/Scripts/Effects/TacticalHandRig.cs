using UnityEngine;

namespace RealityStrike.Effects
{
    public sealed class TacticalHandRig : MonoBehaviour
    {
        [SerializeField] Transform rightHandPivot;
        [SerializeField] Transform leftHandPivot;
        [SerializeField] Transform triggerFingerPivot;
        [SerializeField] bool isPistol;

        Mesh rightGlove, leftGlove, index, sleeve;
        Transform rightArm, leftArm;
        SkinnedMeshRenderer fingers;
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
            if (visible && !rightGlove) BuildHands();
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        void BuildHands()
        {
            // Older generated prefabs have baked palms and sleeves joined into one
            // rigid mesh. Retain their pivots but replace the art in this instance.
            var shell = transform.parent.GetComponent<Renderer>();
            var material = shell.sharedMaterial;
            foreach (var old in GetComponentsInChildren<MeshRenderer>(true))
                old.enabled = false;

            rightGlove = TacticalHandBuilder.Right();
            leftGlove = TacticalHandBuilder.Left();
            index = TacticalHandBuilder.Index();
            sleeve = TacticalHandBuilder.Sleeve();
            TacticalHandBuilder.Part<MeshRenderer>(rightHandPivot, "Right glove", material, rightGlove);
            TacticalHandBuilder.Part<MeshRenderer>(triggerFingerPivot, "Index", material, index);
            fingers = TacticalHandBuilder.Part<SkinnedMeshRenderer>(leftHandPivot, "Support glove", material, leftGlove);
            rightArm = TacticalHandBuilder.Part<MeshRenderer>(transform, "Right sleeve", material, sleeve).transform;
            leftArm = TacticalHandBuilder.Part<MeshRenderer>(transform, "Left sleeve", material, sleeve).transform;
            triggerFingerPivot.localPosition = TacticalHandBuilder.IndexJoint;
            triggerFingerPivot.localScale = isPistol ? new Vector3(1, 1, 1.35f) : Vector3.one;
            ResetPose();
        }

        void OnDestroy()
        {
            if (rightGlove) Destroy(rightGlove);
            if (leftGlove) Destroy(leftGlove);
            if (index) Destroy(index);
            if (sleeve) Destroy(sleeve);
        }

        public void ResetPose()
        {
            leftLagZ = leftLagPitch = leftLagYaw = 0f;
            leftVelZ = leftVelPitch = leftVelYaw = 0f;
            rightWristPitch = rightWristVel = 0f;
            triggerSqueeze = triggerVel = 0f;
            if (rightGlove) Step(0, 0, false, 0, 0, 0, 0, 0, Vector2.zero);
        }

        public void OnShot(float power, float adsBlend, float swaySign)
        {
            float scale = Mathf.Lerp(1f, isPistol ? .56f : .48f, adsBlend);
            leftVelZ += .19f * power * scale;
            leftVelPitch += 34f * power * scale;
            leftVelYaw += swaySign * 14f * power * scale;
            rightWristVel -= 18f * power * scale;
            triggerVel += 380f;
        }

        public void OnDryFire()
        {
            triggerVel += 320f;
            rightWristVel -= 10f;
        }

        public void Step(float dt, float ads, bool reloading, float reloadProgress,
            float cantIn, float magDrop, float magCarry, float slideRack, Vector2 lookSway,
            Transform mag = null, Transform bolt = null)
        {
            if (!rightGlove) BuildHands();
            // Small substeps keep finger flex and recoil consistent at mobile frame rates.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12);
            float h = Mathf.Clamp(dt, 0, .1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                StepSpring(ref leftLagZ, ref leftVelZ, 320f, 24f, h);
                StepSpring(ref leftLagPitch, ref leftVelPitch, 300f, 24f, h);
                StepSpring(ref leftLagYaw, ref leftVelYaw, 260f, 22f, h);
                StepSpring(ref rightWristPitch, ref rightWristVel, 380f, 26f, h);
                StepSpring(ref triggerSqueeze, ref triggerVel, 540f, 28f, h);
            }

            float swayScale = Mathf.Lerp(1f, .24f, ads);
            var grip = isPistol ? new Vector3(0, -.112f, -.054f) : new Vector3(0, -.126f, -.044f);
            rightHandPivot.SetLocalPositionAndRotation(grip, Quaternion.Euler(
                rightWristPitch - lookSway.y * 23f * swayScale,
                lookSway.x * 16f * swayScale, 0));
            float squeeze = Mathf.Clamp(triggerSqueeze, 0f, 24f);
            triggerFingerPivot.localRotation = Quaternion.Euler(
                squeeze * .35f, cantIn * 19 - squeeze * .72f, 0);

            Vector3 rest = isPistol ? new(0, -.122f, -.015f) : new(0, -.063f, .312f);
            rest.z += leftLagZ;
            var restRotation = Quaternion.Euler((isPistol ? -9 : 18) + leftLagPitch, leftLagYaw, 0f);
            if (reloading)
                Reach(reloadProgress, rest, restRotation, mag, bolt, magDrop, magCarry, slideRack);
            else
            {
                leftHandPivot.SetLocalPositionAndRotation(rest, restRotation);
                fingers.SetBlendShapeWeight(0, 0);
                fingers.SetBlendShapeWeight(1, 0);
            }

            // Keep the elbows low in camera space as the wrists roll with the model.
            var shell = transform.parent;
            Quaternion toLocal = Quaternion.Inverse(shell.localRotation);
            Vector3 Elbow(float x) => toLocal * (new Vector3(x, -.42f, -.24f) - shell.localPosition);
            AimSleeve(rightArm, rightHandPivot, TacticalHandBuilder.RightWrist, Elbow(.29f), toLocal);
            AimSleeve(leftArm, leftHandPivot, TacticalHandBuilder.LeftWrist, Elbow(-.35f), toLocal);
        }

        static void AimSleeve(Transform arm, Transform palm, Vector3 socket, Vector3 elbow, Quaternion toLocal)
        {
            var wrist = palm.localPosition + palm.localRotation * socket;
            var direction = elbow - wrist;
            arm.SetLocalPositionAndRotation(wrist, Quaternion.LookRotation(direction, toLocal * Vector3.up));
            arm.localScale = new Vector3(1, 1, Mathf.Max(1, direction.magnitude / .54f));
        }

        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        void Reach(float t, Vector3 rest, Quaternion restRotation, Transform mag, Transform bolt,
            float magDrop, float magCarry, float slideRack)
        {
            // Follow the actual animated parts through contact. Between contacts,
            // open the glove and move in an arc clear of the model.
            float take = Ease(t, .005f, .14f);
            float rise = Ease(t, .70f, .815f);
            float release = Ease(t, .92f, 1);
            float arc = 4 * (take * (1 - take) + rise * (1 - rise) + release * (1 - release));

            var socket = isPistol ? new Vector3(0, -.257f, -.112f) : new Vector3(0, -.157f, .155f);
            Vector3 carry = mag ? transform.InverseTransformPoint(mag.TransformPoint(socket))
                : socket + Vector3.down * (.24f * magDrop);
            Quaternion carryRotation = (mag ? mag.localRotation : Quaternion.identity)
                * Quaternion.Euler(isPistol ? 17 : -8, 0, 0);

            var upper = isPistol ? new Vector3(0, .039f, -.017f) : new Vector3(-.038f, .014f, .058f);
            Vector3 reach = bolt ? transform.InverseTransformPoint(bolt.TransformPoint(upper))
                : upper + Vector3.back * (.08f * slideRack);
            Vector3 position = Vector3.Lerp(rest, carry, take);
            position = Vector3.Lerp(position, reach, rise);
            position = Vector3.Lerp(position, rest, release);
            position += new Vector3(-.083f, -.012f, -.016f) * arc;

            var rotation = Quaternion.Slerp(restRotation, carryRotation, take);
            rotation = Quaternion.Slerp(rotation, Quaternion.Euler(-76, -7, 12), rise);
            rotation = Quaternion.Slerp(rotation, restRotation, release);
            leftHandPivot.SetLocalPositionAndRotation(position, rotation);

            float swap = Ease(t, .36f, .415f) * (1 - Ease(t, .42f, .48f)) * (1 - magCarry);
            float spread = Mathf.Clamp01(arc + swap * .72f);
            fingers.SetBlendShapeWeight(0, 100 * spread);
            fingers.SetBlendShapeWeight(1, 100 * (1 - spread) * rise * (1 - release));
        }

        static void StepSpring(ref float value, ref float velocity, float stiffness, float damping, float dt)
        {
            velocity -= (stiffness * value + damping * velocity) * dt;
            value += velocity * dt;
        }
    }
}
