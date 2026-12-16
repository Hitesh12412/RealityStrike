#if UNITY_EDITOR
using UnityEngine;

namespace RealityStrike.Effects
{
    public enum HandStance
    {
        PistolDualGrip,
        RifleGrip
    }

    // Standalone procedural anatomical tactical hand & forearm rig builder.
    // Generates smooth high-segment articulated matte-leather gloves with stitched wrist cuffs,
    // hard-shell glossy carbon/metallic knuckle shields, separate trigger finger pivot, thumb pivot,
    // and tactical forearm sleeves matching both reference videos.
    static class TacticalHandBuilder
    {
        // Finish alpha codes matched to StudioShell.shader:
        //   74  = brushed satin gunmetal / glossy metallic knuckle dome
        //   168 = smooth matte tactical leather glove / sleeve
        //   210 = bronze/copper buckle accent
        static readonly Color32 LeatherDeep = new(24, 25, 29, 168);
        static readonly Color32 LeatherBody = new(36, 38, 44, 168);
        static readonly Color32 LeatherPad = new(50, 53, 60, 168);
        static readonly Color32 SeamTrim = new(16, 17, 20, 168);
        static readonly Color32 SleeveDark = new(28, 32, 39, 168);
        static readonly Color32 SleeveFabric = new(44, 52, 66, 168);
        static readonly Color32 KnuckleMetal = new(126, 134, 146, 74); // Glossy curved metallic dome (Video 2!)
        static readonly Color32 KnuckleCarbon = new(48, 52, 60, 74);
        static readonly Color32 BuckleSteel = new(158, 164, 174, 74);
        static readonly Color32 WatchFace = new(14, 18, 22, 0);
        static readonly Color32 WatchTick = new(96, 240, 210, 255);

        public static TacticalHandRig Build(HandStance stance, string prefix, Transform weaponShell)
        {
            var rigRoot = new GameObject(prefix + "HandRig");
            rigRoot.transform.SetParent(weaponShell, false);
            var rig = rigRoot.AddComponent<TacticalHandRig>();

            if (stance == HandStance.PistolDualGrip)
                BuildPistolDualHands(prefix, rigRoot.transform, rig);
            else
                BuildRifleHands(prefix, rigRoot.transform, rig);

            return rig;
        }

        static void BuildPistolDualHands(string prefix, Transform parent, TacticalHandRig rig)
        {
            // ===== RIGHT PRIMARY SHOOTING HAND =====
            var rPivot = new GameObject(prefix + "RightHandPivot").transform;
            rPivot.SetParent(parent, false);
            var rBody = new ShellMesh();

            // Curved tactical forearm sleeve entering cleanly from lower-right
            rBody.TubeElliptic(SleeveDark, new[]
            {
                new Vector3(.155f, -.45f, -.42f),
                new Vector3(.112f, -.335f, -.29f),
                new Vector3(.082f, -.248f, -.198f),
                new Vector3(.068f, -.215f, -.165f)
            }, new[]
            {
                new Vector2(.072f, .062f),
                new Vector2(.064f, .055f),
                new Vector2(.055f, .048f),
                new Vector2(.051f, .044f)
            }, Vector3.right, 16);

            // Folded velcro cuff strap + steel adjustment buckle
            rBody.TubeElliptic(SeamTrim, new[]
            {
                new Vector3(.076f, -.235f, -.186f),
                new Vector3(.062f, -.200f, -.154f)
            }, new[] { new Vector2(.056f, .049f), new Vector2(.053f, .046f) }, Vector3.right, 16);
            rBody.Panel(BuckleSteel, new Vector3(.092f, -.215f, -.162f), new Vector3(.012f, .022f, .028f), .003f, new Vector3(24f, 18f, -14f));

            // Anatomical leather palm + padded heel wrapping right/back of pistol grip
            rBody.TubeElliptic(LeatherBody, new[]
            {
                new Vector3(.058f, -.192f, -.148f),
                new Vector3(.048f, -.134f, -.104f),
                new Vector3(.044f, -.074f, -.060f),
                new Vector3(.036f, -.026f, -.030f)
            }, new[]
            {
                new Vector2(.048f, .046f),
                new Vector2(.045f, .048f),
                new Vector2(.041f, .046f),
                new Vector2(.031f, .034f)
            }, Vector3.right, 16);

            // Raised back-of-hand hard-shell knuckle armor + stitched leather ridge
            rBody.TubeElliptic(LeatherPad, new[]
            {
                new Vector3(.062f, -.110f, -.068f),
                new Vector3(.064f, -.076f, -.044f),
                new Vector3(.058f, -.046f, -.022f)
            }, new[] { new Vector2(.022f, .030f), new Vector2(.026f, .034f), new Vector2(.020f, .026f) }, Vector3.right, 14);
            // Smooth curved glossy metallic knuckle guard (catches bright golden flash!)
            rBody.Panel(KnuckleCarbon, new Vector3(.074f, -.068f, -.034f), new Vector3(.016f, .028f, .072f), .007f, new Vector3(18f, 18f, -14f));
            rBody.Panel(KnuckleMetal, new Vector3(.079f, -.064f, -.030f), new Vector3(.010f, .016f, .054f), .004f, new Vector3(18f, 18f, -14f));

            // Three sculpted bent fingers (middle, ring, pinky) wrapping tightly around front strap
            float[] rFy = { -.076f, -.110f, -.144f };
            float[] rFz = { .006f, -.008f, -.022f };
            float[] rFr = { .0165f, .0155f, .0140f };
            for (int i = 0; i < 3; i++)
            {
                rBody.Tube(i == 1 ? LeatherBody : LeatherDeep, new[]
                {
                    new Vector3(.050f, rFy[i], rFz[i] - .030f),
                    new Vector3(.048f, rFy[i] - .003f, rFz[i] + .010f),
                    new Vector3(.036f, rFy[i] - .005f, rFz[i] + .030f),
                    new Vector3(.004f, rFy[i] - .006f, rFz[i] + .034f),
                    new Vector3(-.022f, rFy[i] - .006f, rFz[i] + .020f)
                }, new[] { rFr[i], rFr[i], rFr[i] * .95f, rFr[i] * .90f, rFr[i] * .80f }, 12);
                // Subtle knuckle pad ridge
                rBody.Panel(KnuckleCarbon, new Vector3(.048f, rFy[i], rFz[i] + .010f),
                    new Vector3(.010f, rFr[i] * 1.1f, .016f), .0035f);
            }

            // Right thumb wrapping high onto rear frame / thumb safety
            rBody.Tube(LeatherPad, new[]
            {
                new Vector3(.026f, -.026f, -.092f),
                new Vector3(.036f, -.004f, -.068f),
                new Vector3(.039f, .008f, -.036f),
                new Vector3(.036f, .011f, -.006f)
            }, new[] { .019f, .0175f, .0155f, .0125f }, 12);

            rBody.Bake(rPivot, prefix + "RHandMesh");

            // Independently animated right INDEX (TRIGGER) finger!
            var trigPivot = new GameObject(prefix + "TriggerFingerPivot").transform;
            trigPivot.SetParent(rPivot, false);
            trigPivot.localPosition = new Vector3(.046f, -.042f, -.018f);
            var tf = new ShellMesh();
            tf.Tube(LeatherBody, new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(.004f, .004f, .034f),
                new Vector3(-.012f, .006f, .068f),
                new Vector3(-.040f, .008f, .064f)
            }, new[] { .015f, .0145f, .013f, .0115f }, 12);
            tf.Bake(trigPivot, prefix + "RTriggerFinger");

            // ===== LEFT SUPPORT GLOVED HAND =====
            var lPivot = new GameObject(prefix + "LeftHandPivot").transform;
            lPivot.SetParent(parent, false);
            var lBody = new ShellMesh();

            // Left tactical forearm sleeve entering from bottom-left-center
            lBody.TubeElliptic(SleeveFabric, new[]
            {
                new Vector3(-.162f, -.45f, -.42f),
                new Vector3(-.114f, -.330f, -.285f),
                new Vector3(-.082f, -.238f, -.190f),
                new Vector3(-.068f, -.206f, -.156f)
            }, new[]
            {
                new Vector2(.072f, .062f),
                new Vector2(.064f, .055f),
                new Vector2(.055f, .048f),
                new Vector2(.051f, .044f)
            }, Vector3.right, 16);

            // Ribbed velcro wrist cuff + subtle tactical wristwatch bezel
            lBody.TubeElliptic(SeamTrim, new[]
            {
                new Vector3(-.076f, -.226f, -.178f),
                new Vector3(-.064f, -.194f, -.148f)
            }, new[] { new Vector2(.056f, .049f), new Vector2(.053f, .046f) }, Vector3.right, 16);
            lBody.Panel(KnuckleMetal, new Vector3(-.094f, -.202f, -.156f), new Vector3(.018f, .036f, .040f), .005f, new Vector3(22f, -20f, 16f));
            lBody.Panel(WatchFace, new Vector3(-.100f, -.202f, -.156f), new Vector3(.010f, .028f, .030f), .003f, new Vector3(22f, -20f, 16f));
            lBody.Panel(WatchTick, new Vector3(-.105f, -.202f, -.156f), new Vector3(.003f, .006f, .016f), .0008f, new Vector3(22f, -20f, 16f));

            // Full sculpted rounded matte leather palm cupping left flank of pistol grip
            lBody.TubeElliptic(LeatherBody, new[]
            {
                new Vector3(-.062f, -.186f, -.142f),
                new Vector3(-.056f, -.122f, -.088f),
                new Vector3(-.048f, -.064f, -.038f),
                new Vector3(-.042f, -.030f, .006f)
            }, new[]
            {
                new Vector2(.048f, .046f),
                new Vector2(.047f, .052f),
                new Vector2(.043f, .046f),
                new Vector2(.031f, .034f)
            }, Vector3.right, 16);

            // Prominent curved leather knuckle shield + glossy metallic armor cap (reflects muzzle flash!)
            lBody.TubeElliptic(LeatherPad, new[]
            {
                new Vector3(-.064f, -.104f, -.058f),
                new Vector3(-.068f, -.068f, -.032f),
                new Vector3(-.060f, -.038f, -.008f)
            }, new[] { new Vector2(.024f, .034f), new Vector2(.028f, .038f), new Vector2(.020f, .028f) }, Vector3.right, 14);
            lBody.Panel(KnuckleCarbon, new Vector3(-.078f, -.064f, -.026f), new Vector3(.018f, .034f, .080f), .008f, new Vector3(18f, -16f, 16f));
            lBody.Panel(KnuckleMetal, new Vector3(-.084f, -.060f, -.022f), new Vector3(.011f, .018f, .060f), .004f, new Vector3(18f, -16f, 16f));

            // Thumbs-forward competition grip thumb riding straight along left dust cover
            lBody.Tube(LeatherPad, new[]
            {
                new Vector3(-.038f, -.022f, -.060f),
                new Vector3(-.040f, .004f, -.006f),
                new Vector3(-.038f, .012f, .060f),
                new Vector3(-.032f, .010f, .122f)
            }, new[] { .021f, .0185f, .016f, .013f }, 12);

            // Four interlocked support fingers cradling front strap & underside of trigger guard
            for (int i = 0; i < 4; i++)
            {
                float y = -.070f - i * .028f;
                float z = .034f - i * .014f;
                lBody.Tube(i % 2 == 0 ? LeatherDeep : LeatherBody, new[]
                {
                    new Vector3(-.052f, y, z - .024f),
                    new Vector3(-.042f, y - .007f, z + .018f),
                    new Vector3(.004f, y - .009f, z + .034f),
                    new Vector3(.036f, y - .007f, z + .022f)
                }, new[] { .0155f, .015f, .0135f, .012f }, 12);
            }

            lBody.Bake(lPivot, prefix + "LHandMesh");
            rig.Configure(rPivot, lPivot, trigPivot, true);
        }

        static void BuildRifleHands(string prefix, Transform parent, TacticalHandRig rig)
        {
            // ===== RIGHT PRIMARY RIFLE HAND =====
            var rPivot = new GameObject(prefix + "RightHandPivot").transform;
            rPivot.SetParent(parent, false);
            var rBody = new ShellMesh();

            rBody.TubeElliptic(SleeveDark, new[]
            {
                new Vector3(.135f, -.34f, -.35f),
                new Vector3(.092f, -.23f, -.22f),
                new Vector3(.062f, -.155f, -.118f)
            }, new[] { new Vector2(.058f, .052f), new Vector2(.050f, .044f), new Vector2(.043f, .038f) }, Vector3.right, 16);
            rBody.TubeElliptic(SeamTrim, new[]
            {
                new Vector3(.066f, -.162f, -.126f),
                new Vector3(.056f, -.138f, -.100f)
            }, new[] { new Vector2(.047f, .042f), new Vector2(.044f, .039f) }, Vector3.right, 14);
            rBody.TubeElliptic(LeatherBody, new[]
            {
                new Vector3(.052f, -.136f, -.098f),
                new Vector3(.042f, -.100f, -.062f),
                new Vector3(.034f, -.060f, -.030f)
            }, new[] { new Vector2(.038f, .040f), new Vector2(.036f, .042f), new Vector2(.028f, .032f) }, Vector3.right, 14);
            rBody.Panel(KnuckleCarbon, new Vector3(.060f, -.092f, -.054f), new Vector3(.016f, .044f, .056f), .007f, new Vector3(16f, 16f, -12f));
            rBody.Panel(KnuckleMetal, new Vector3(.064f, -.090f, -.052f), new Vector3(.010f, .026f, .042f), .004f, new Vector3(16f, 16f, -12f));
            rBody.Bake(rPivot, prefix + "RHandMesh");

            var trigPivot = new GameObject(prefix + "TriggerFingerPivot").transform;
            trigPivot.SetParent(rPivot, false);
            trigPivot.localPosition = new Vector3(.036f, -.064f, -.018f);
            var tf = new ShellMesh();
            tf.Tube(LeatherBody, new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(-.002f, .004f, .032f),
                new Vector3(-.028f, .006f, .048f)
            }, new[] { .013f, .012f, .010f }, 10);
            tf.Bake(trigPivot, prefix + "RTriggerFinger");

            // ===== LEFT SUPPORT RIFLE HAND (matches Video 2 reload_1_5s.png glossy knuckle dome!) =====
            var lPivot = new GameObject(prefix + "LeftHandPivot").transform;
            lPivot.SetParent(parent, false);
            var lBody = new ShellMesh();

            lBody.TubeElliptic(SleeveFabric, new[]
            {
                new Vector3(-.215f, -.31f, -.06f),
                new Vector3(-.142f, -.205f, .078f),
                new Vector3(-.086f, -.122f, .195f)
            }, new[] { new Vector2(.054f, .048f), new Vector2(.048f, .043f), new Vector2(.041f, .037f) }, Vector3.right, 16);
            lBody.TubeElliptic(SeamTrim, new[]
            {
                new Vector3(-.090f, -.128f, .188f),
                new Vector3(-.072f, -.102f, .222f)
            }, new[] { new Vector2(.045f, .040f), new Vector2(.042f, .038f) }, Vector3.right, 14);
            lBody.TubeElliptic(LeatherBody, new[]
            {
                new Vector3(-.066f, -.092f, .234f),
                new Vector3(-.040f, -.066f, .270f),
                new Vector3(-.008f, -.054f, .302f)
            }, new[] { new Vector2(.038f, .038f), new Vector2(.036f, .036f), new Vector2(.030f, .030f) }, Vector3.right, 16);
            // Iconic curved glossy metallic knuckle cap visible on the left flank in Video 2 (`reload_1_5s.png`!)
            lBody.Panel(KnuckleCarbon, new Vector3(-.058f, -.064f, .268f), new Vector3(.022f, .036f, .064f), .008f, new Vector3(14f, 16f, -10f));
            lBody.TubeElliptic(KnuckleMetal, new[]
            {
                new Vector3(-.068f, -.072f, .248f),
                new Vector3(-.070f, -.058f, .270f),
                new Vector3(-.064f, -.048f, .290f)
            }, new[] { new Vector2(.012f, .016f), new Vector2(.015f, .019f), new Vector2(.012f, .015f) }, Vector3.right, 12);
            // Left thumb wrapped over handguard top rail edge (C-clamp tactical grip!)
            lBody.Tube(LeatherPad, new[]
            {
                new Vector3(-.038f, -.038f, .260f),
                new Vector3(-.046f, -.004f, .294f),
                new Vector3(-.042f, .018f, .336f),
                new Vector3(-.026f, .024f, .362f)
            }, new[] { .0155f, .0145f, .013f, .0115f }, 12);

            lBody.Bake(lPivot, prefix + "LHandMesh");
            rig.Configure(rPivot, lPivot, trigPivot, false);
        }
    }
}
#endif
