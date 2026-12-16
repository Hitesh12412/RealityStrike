#if UNITY_EDITOR
using UnityEngine;

namespace RealityStrike.Effects
{
    // Decorative meshes only. Alpha selects the finish in StudioShell.
    static class ArcadeShells
    {
        static readonly Color32 Black = new(26,28,32,64);
        static readonly Color32 Dark = new(48,51,56,64);
        static readonly Color32 Steel = new(86,90,96,64);
        static readonly Color32 Chrome = new(132,138,146,64);
        static readonly Color32 Sand = new(198,171,126,0);
        static readonly Color32 Khaki = new(220,198,158,0);
        static readonly Color32 Earth = new(132,105,72,0);
        static readonly Color32 Olive = new(96,92,72,0);
        static readonly Color32 Walnut = new(134,74,46,128);
        static readonly Color32 Sleeve = new(82,102,124,64);
        static readonly Color32 Armor = new(54,60,68,64);
        static readonly Color32 LaserGreen = new(56,255,112,255);
        static readonly Color32 LaserCore = new(200,255,212,255);
        static readonly Color32 OpticDot = new(255,54,44,255);

        internal static readonly Vector3 OpticCenter = new(0f, .116f, .04f);

        internal static void Build(int style, Transform root, out Transform shell, out Transform trim,
            out Transform flash, out Transform hand, out Transform laser, out Transform laserDot,
            out Transform mag, out Transform bolt)
        {
            bool wood = style == 2, tan = style == 1;
            string id = wood ? "Comet" : tan ? "Striker" : "Sunbeam";
            var body = new ShellMesh();
            var detail = new ShellMesh();
            Color32 paint = tan ? Sand : style == 0 ? Dark : Steel;
            Color32 rear = wood ? Walnut : tan ? Earth : Dark;
            void P(Color32 c, float z, float y, float length, float height, float width, float angle = 0, float x = 0)
                => detail.Panel(c, new Vector3(x, y, z), new Vector3(width, height, length), .0028f, new Vector3(angle, 0, 0));

            // Barrel, flash suppressor / muzzle brake & receivers
            body.Ring(Dark, 0, .013f, .22f, .71f);
            body.Ring(Black, 0, .019f, .655f, .74f);
            for (int i = 0; i < 4; i++) body.Ring(Chrome, 0, .0205f, .664f + i * .011f, .669f + i * .011f);
            body.Loft(paint, (-.065f, .036f, -.038f, .027f), (-.035f, .049f, -.049f, .035f),
                (.225f, .049f, -.049f, .035f), (.25f, .036f, -.034f, .031f));
            body.Loft(tan ? Earth : Dark, (.075f, -.024f, -.054f, .029f), (.105f, -.024f, -.088f, .033f),
                (.212f, -.024f, -.078f, .033f), (.225f, -.024f, -.042f, .031f));
            body.Loft(rear, (-.39f, .019f, -.148f, .025f), (-.355f, .030f, -.138f, .029f),
                (-.215f, wood ? .018f : .033f, wood ? -.062f : -.074f, .028f), (-.14f, .016f, -.040f, .025f),
                (-.055f, .025f, -.029f, .022f));
            P(Black, -.396f, -.063f, .020f, .168f, .056f);

            // Finish accents & camo blotches
            if (tan)
            {
                P(Khaki, .02f, .016f, .12f, .042f, .072f, 14f);
                P(Olive, -.04f, -.004f, .09f, .046f, .071f, -18f);
                P(Earth, .12f, .018f, .10f, .038f, .071f, -12f);
                P(Khaki, .18f, -.014f, .085f, .040f, .071f, 20f);
                P(Olive, .32f, .020f, .095f, .038f, .070f, -16f);
                P(Khaki, .42f, .004f, .08f, .036f, .069f, 12f);
            }
            else if (style == 0)
            {
                // Sunbeam luminous plasma vents along receiver and handguard
                for (int i = 0; i < 4; i++)
                {
                    P(ShellMesh.Mint, .02f + i * .046f, .022f, .026f, .012f, .074f, -18f);
                    P(ShellMesh.Mint, .26f + i * .055f, .016f, .032f, .010f, .070f, -18f);
                }
                P(Chrome, -.12f, .026f, .18f, .018f, .064f);
            }

            if (!wood)
            {
                P(tan ? Sand : Steel, -.246f, .013f, .225f, .045f, .061f);
                P(Black, -.082f, 0, .020f, .080f, .065f);
                P(Dark, -.315f, -.064f, .065f, .013f, .059f, -18);
            }

            // Pistol grip + trigger guard
            P(rear, -.042f, -.112f, .059f, .160f, .046f, 20);
            for (int i = 0; i < 9; i++) P(wood ? Walnut : Black, -.029f - i * .004f, -.076f - i * .011f, .052f, .004f, .048f, 20);
            P(Black, .049f, -.089f, .110f, .010f, .018f);
            P(Black, .043f, -.064f, .010f, .046f, .012f, 15);

            // Handguard, rails & angled foregrip
            if (wood)
            {
                body.Loft(Walnut, (.232f, .028f, -.028f, .029f), (.26f, .038f, -.042f, .034f),
                    (.405f, .034f, -.032f, .031f), (.440f, .026f, -.026f, .026f));
                P(Dark, .348f, .005f, .225f, .009f, .068f);
                P(Black, .440f, 0, .018f, .068f, .062f);
                P(Steel, .480f, .026f, .095f, .019f, .023f);
                P(Dark, .526f, .014f, .021f, .050f, .030f, -26);
                P(Dark, .164f, .055f, .106f, .019f, .036f);
                P(Black, .129f, .068f, .028f, .015f, .039f);
            }
            else
            {
                float end = tan ? .46f : .54f;
                body.Loft(tan ? Sand : Dark, (.208f, .049f, -.035f, .034f), (end, .049f, -.035f, .034f));
                P(Black, (end - .042f) / 2, .052f, end + .042f, .011f, .035f);
                for (float z = -.035f; z < end; z += .014f) P(Dark, z, .061f, .009f, .009f, .043f);
                for (float z = .252f; z < end - .012f; z += .027f) P(Black, z, .025f, .019f, .009f, .069f);
                for (float z = .26f; z < end; z += .014f) P(Dark, z, -.012f, .009f, .032f, .078f);
            }
            // Angled tactical foregrip
            P(Black, .31f, -.058f, .062f, .052f, .036f, 22f);
            P(Dark, .31f, -.082f, .046f, .018f, .038f, 22f);

            // Wide open-window EOTech-style Holographic Reflex Sight centered at OpticCenter (0, 0.116, 0.04)
            Color32 opticBody = tan ? Sand : style == 0 ? Steel : Dark;
            Color32 opticTrim = tan ? Earth : Black;
            P(opticTrim, .04f, .068f, .090f, .015f, .056f);
            P(opticBody, .04f, .076f, .084f, .012f, .068f);
            P(opticBody, .04f, .116f, .038f, .076f, .009f, 0, -.049f);
            P(opticBody, .04f, .116f, .038f, .076f, .009f, 0, .049f);
            P(opticBody, .04f, .156f, .040f, .009f, .107f);
            P(opticTrim, .036f, .116f, .030f, .068f, .005f, 0, -.055f);
            P(opticTrim, .036f, .116f, .030f, .068f, .005f, 0, .055f);
            P(opticTrim, .042f, .161f, .034f, .005f, .092f);
            P(opticTrim, .048f, .096f, .018f, .020f, .010f, 0, .057f);
            P(opticBody, .076f, .083f, .028f, .017f, .054f);

            var reticleColor = style == 0 ? ShellMesh.Mint : OpticDot;
            detail.Ring(reticleColor, .0115f, .0145f, .038f, .041f, .0006f, 0, 360, 28);
            detail.Panel(reticleColor, OpticCenter, new Vector3(.0042f, .0042f, .003f), .0005f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0);
                detail.Panel(reticleColor, OpticCenter + dir * .0175f,
                    new Vector3(i % 2 == 0 ? .008f : .0025f, i % 2 == 0 ? .0025f : .008f, .003f), .0004f);
            }

            // Side tactical laser pod
            P(Black, .40f, .014f, .080f, .024f, .028f, 0, -.046f);
            P(Chrome, .442f, .014f, .014f, .018f, .022f, 0, -.046f);

            // Front sight post + lower rails + fasteners
            float tip = wood ? .625f : tan ? .505f : .565f;
            P(Dark, tip, .020f, .028f, .062f, .028f);
            P(Black, tip + .006f, .052f, .013f, wood ? .038f : .054f, .016f, 8);
            if (!wood) P(Dark, tip - .016f, .055f, .011f, .048f, .015f, 28);
            P(Black, .054f, .024f, .155f, .013f, .070f);
            P(Dark, .028f, .022f, .076f, .009f, .076f);
            P(tan ? Earth : Dark, .094f, -.022f, .285f, .006f, .070f);
            foreach (float z in new[] { -.02f, .013f, .092f, .184f, .215f })
            {
                P(Black, z, -.008f, .012f, .012f, .072f);
                P(Chrome, z, -.008f, .007f, .007f, .074f);
            }

            shell = body.Bake(root, id + "Shell");
            trim = detail.Bake(shell, id + (style == 0 ? "Rotor" : "Coil"));

            // Animated magazine (detaches & inserts during reload)
            var magMesh = new ShellMesh();
            float magRadius = wood ? .265f : .62f;
            float magArc = wood ? 44f : 16f;
            var magPivot = new Vector3(0, -.055f, .153f + magRadius);
            magMesh.Arch(wood ? Dark : Steel, magPivot, magRadius - .044f, magRadius + .044f, .046f, 180, magArc, .004f);
            for (int i = -1; i <= 1; i++)
            {
                float r = magRadius + i * .020f;
                magMesh.Arch(Black, magPivot, r - .004f, r + .004f, .048f, 188 - (wood ? 0 : 4), magArc - (wood ? 11 : 6), .001f);
            }
            magMesh.Arch(Black, magPivot, magRadius - .047f, magRadius + .047f, .050f, 180 + magArc - 2, 2, .002f);
            if (style == 0)
                magMesh.Panel(ShellMesh.Mint, new Vector3(0, -.12f, .125f), new Vector3(.050f, .075f, .010f), .001f, new Vector3(-12, 0, 0));
            mag = magMesh.Bake(shell, id + "Mag");

            // Animated reciprocating bolt / charging handle
            var boltMesh = new ShellMesh();
            boltMesh.Panel(Chrome, new Vector3(.026f, .034f, .09f), new Vector3(.024f, .018f, .11f), .003f);
            boltMesh.Panel(Black, new Vector3(wood ? .048f : -.046f, .040f, wood ? .085f : .055f),
                new Vector3(.036f, .014f, .020f), .002f);
            bolt = boltMesh.Bake(shell, id + "Bolt");

            // Sleek tactical forearm + gloved support hand tucked onto foregrip/rail
            var handMesh = new ShellMesh();
            handMesh.Panel(Sleeve, new Vector3(-.125f, -.175f, .06f), new Vector3(.062f, .064f, .24f), .014f, new Vector3(30, 24, -8));
            handMesh.Panel(Armor, new Vector3(-.095f, -.130f, .14f), new Vector3(.050f, .026f, .105f), .006f, new Vector3(30, 24, -8));
            handMesh.Panel(Black, new Vector3(-.022f, -.058f, .28f), new Vector3(.044f, .044f, .086f), .009f, new Vector3(14, 8, -6));
            handMesh.Panel(Steel, new Vector3(-.018f, -.044f, .29f), new Vector3(.032f, .016f, .062f), .004f, new Vector3(10, 6, -4));
            handMesh.Panel(Black, new Vector3(.004f, -.050f, .295f), new Vector3(.038f, .036f, .070f), .008f, new Vector3(4, 2, 0));
            hand = handMesh.Bake(shell, id + "Hand");

            // Green targeting laser beam + endpoint dot
            var beamMesh = new ShellMesh();
            beamMesh.Panel(LaserGreen, new Vector3(0, 0, .5f), new Vector3(.0042f, .0042f, 1f), .001f);
            laser = beamMesh.Bake(shell, id + "Laser");
            laser.localPosition = new Vector3(-.046f, .014f, .44f);

            var dotMesh = new ShellMesh();
            dotMesh.Ring(LaserCore, 0, .016f, -.004f, .004f, .002f);
            dotMesh.Ring(LaserGreen, .014f, .030f, -.003f, .003f, .001f);
            laserDot = dotMesh.Bake(shell, id + "LaserDot");
            laserDot.localPosition = new Vector3(-.046f, .014f, 4.44f);

            // Multi-lobe muzzle flash
            var light = new ShellMesh();
            Color32 coreFlash = style == 0 ? ShellMesh.Ice : new Color32(255, 242, 188, 255);
            Color32 outerFlash = style == 0 ? ShellMesh.Mint : new Color32(255, 142, 42, 255);
            light.Ring(coreFlash, 0, .038f, 0, .095f, .012f);
            light.Sectors(6, outerFlash, .026f, .096f, .005f, .036f, 0, 15);
            flash = light.Bake(shell, id + (style == 0 ? "Pulse" : "Flash"));
            flash.localPosition = Vector3.forward * .74f;
            flash.gameObject.SetActive(false);
        }
    }
}
#endif
