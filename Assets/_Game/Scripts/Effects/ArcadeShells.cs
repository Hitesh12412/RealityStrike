#if UNITY_EDITOR
using UnityEngine;

namespace RealityStrike.Effects
{
    // Builds bespoke, non-toy 3D weapon silhouettes using smooth StudioShell.shader finish bands:
    //   a=0   : Matte polymer / carbon armor
    //   a=38  : Smooth organic triplanar Desert Blotch Camo (Striker L)
    //   a=74  : Smooth silky brushed gunmetal / machined steel
    //   a=125 : Rich satin oil-rubbed walnut wood (Comet M)
    //   a=168 : Smooth tactical leather gloves (built via separate TacticalHandBuilder)
    //   a=210 : Brushed anodized copper / brass / rose-gold
    //   a=255 : Luminous emissive (optic ring-dot reticle, laser, tritium, muzzle flash)
    static class ArcadeShells
    {
        static readonly Color32 MatteBlack = new(20, 22, 26, 0);
        static readonly Color32 GripCharcoal = new(28, 30, 35, 0);
        static readonly Color32 DesertCamo = new(214, 190, 150, 38);
        static readonly Color32 TanPolymer = new(176, 152, 118, 0);
        static readonly Color32 DarkEarth = new(118, 96, 70, 0);
        static readonly Color32 SlideBlack = new(28, 31, 37, 74);
        static readonly Color32 Gunmetal = new(52, 58, 66, 74);
        static readonly Color32 Steel = new(96, 104, 114, 74);
        static readonly Color32 Chrome = new(158, 164, 176, 74);
        static readonly Color32 Walnut = new(134, 72, 42, 125);
        static readonly Color32 WalnutDark = new(102, 54, 32, 125);
        static readonly Color32 Copper = new(172, 102, 56, 210);
        static readonly Color32 CopperBright = new(206, 130, 76, 210);
        static readonly Color32 Brass = new(212, 172, 82, 210);

        static readonly Color32 LaserGreen = new(56, 255, 112, 255);
        static readonly Color32 LaserCore = new(212, 255, 222, 255);
        static readonly Color32 OpticDot = new(255, 52, 42, 255);
        static readonly Color32 TritiumGreen = new(92, 255, 168, 255);
        static readonly Color32 FlashWhite = new(255, 246, 206, 255);
        static readonly Color32 FlashAmber = new(255, 138, 38, 255);

        internal static readonly Vector3 OpticCenter = new(0f, .118f, .04f);

        internal static void Build(int style, Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            if (style == 3)
            {
                BuildViperPistol(root, out shell, out trim, out flash, out handRig,
                    out laser, out laserDot, out mag, out bolt, out hammer, out trigger);
                return;
            }
            if (style == 2)
            {
                BuildCometAK(root, out shell, out trim, out flash, out handRig,
                    out laser, out laserDot, out mag, out bolt, out hammer, out trigger);
                return;
            }
            if (style == 0)
            {
                BuildSunbeamRail(root, out shell, out trim, out flash, out handRig,
                    out laser, out laserDot, out mag, out bolt, out hammer, out trigger);
                return;
            }
            BuildStrikerCarbine(root, out shell, out trim, out flash, out handRig,
                out laser, out laserDot, out mag, out bolt, out hammer, out trigger);
        }

        static void AddBeveledHoloSight(ShellMesh detail, Color32 bodyColor, Color32 trimColor, Color32 reticleColor)
        {
            float zc = .04f;
            detail.Panel(trimColor, new Vector3(0f, .064f, zc), new Vector3(.058f, .012f, .092f), .0025f);
            detail.Panel(bodyColor, new Vector3(0f, .073f, zc + .006f), new Vector3(.068f, .012f, .086f), .003f);
            detail.TubeElliptic(bodyColor, new[]
            {
                new Vector3(-.044f, .068f, zc),
                new Vector3(-.052f, .084f, zc),
                new Vector3(-.052f, .150f, zc),
                new Vector3(-.042f, .160f, zc),
                new Vector3(.042f, .160f, zc),
                new Vector3(.052f, .150f, zc),
                new Vector3(.052f, .084f, zc),
                new Vector3(.044f, .068f, zc)
            }, new[]
            {
                new Vector2(.022f, .0065f),
                new Vector2(.022f, .0065f),
                new Vector2(.022f, .0065f),
                new Vector2(.023f, .0065f),
                new Vector2(.023f, .0065f),
                new Vector2(.022f, .0065f),
                new Vector2(.022f, .0065f),
                new Vector2(.022f, .0065f)
            }, Vector3.forward, 12);
            detail.Panel(trimColor, new Vector3(.056f, .096f, zc + .008f), new Vector3(.010f, .020f, .020f), .004f);
            detail.Panel(bodyColor, new Vector3(0f, .082f, zc + .056f), new Vector3(.052f, .018f, .034f), .004f);
            detail.Panel(trimColor, new Vector3(-.022f, .086f, zc + .064f), new Vector3(.018f, .014f, .018f), .003f);

            for (int s = 0; s < 20; s++)
            {
                float a = s * (360f / 20f) * Mathf.Deg2Rad;
                Vector3 rp = OpticCenter + new Vector3(Mathf.Cos(a) * .0118f, Mathf.Sin(a) * .0118f, 0f);
                detail.Panel(reticleColor, rp, new Vector3(.0042f, .0018f, .002f), .0003f, new Vector3(0f, 0f, s * (360f / 20f) + 90f));
            }
            detail.Panel(reticleColor, OpticCenter, new Vector3(.0032f, .0032f, .002f), .0005f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0);
                detail.Panel(reticleColor, OpticCenter + dir * .016f,
                    new Vector3(i % 2 == 0 ? .006f : .0018f, i % 2 == 0 ? .0018f : .006f, .002f), .0003f);
            }
        }

        static void AddLaserAndFlash(ShellMesh beamMesh, ShellMesh dotMesh, ShellMesh lightMesh,
            Transform shell, string id, Vector3 laserOrigin, Vector3 flashOrigin,
            Color32 coreFlash, Color32 outerFlash, out Transform laser, out Transform laserDot, out Transform flash)
        {
            beamMesh.Panel(LaserGreen, new Vector3(0, 0, .5f), new Vector3(.0038f, .0038f, 1f), .0008f);
            laser = beamMesh.Bake(shell, id + "Laser");
            laser.localPosition = laserOrigin;

            dotMesh.Ring(LaserCore, 0, .015f, -.004f, .004f, .002f);
            dotMesh.Ring(LaserGreen, .013f, .028f, -.003f, .003f, .001f);
            laserDot = dotMesh.Bake(shell, id + "LaserDot");
            laserDot.localPosition = laserOrigin + Vector3.forward * 4f;

            lightMesh.Ring(coreFlash, 0, .036f, 0, .095f, .010f);
            lightMesh.Sectors(6, outerFlash, .024f, .105f, .004f, .040f, 0, 16);
            lightMesh.Ring(outerFlash, .062f, .078f, .010f, .024f, .003f, 0, 360, 24);
            flash = lightMesh.Bake(shell, id + (coreFlash.b > 220 ? "Pulse" : "Flash"));
            flash.localPosition = flashOrigin;
            flash.gameObject.SetActive(false);
        }

        // 1. VIPER 2011 — Tactical Semi-Auto Pistol (match copper tilting barrel, serrated slide, flared magwell, brass round)
        static void BuildViperPistol(Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            var frame = new ShellMesh();
            var details = new ShellMesh();
            void F(Color32 c, float x, float y, float z, float w, float h, float l, float rx = 0, float ry = 0, float rz = 0, float bevel = .0025f)
                => frame.Panel(c, new Vector3(x, y, z), new Vector3(w, h, l), bevel, new Vector3(rx, ry, rz));
            void D(Color32 c, float x, float y, float z, float w, float h, float l, float rx = 0, float ry = 0, float rz = 0, float bevel = .0016f)
                => details.Panel(c, new Vector3(x, y, z), new Vector3(w, h, l), bevel, new Vector3(rx, ry, rz));

            frame.Loft(Gunmetal,
                (-.072f, .026f, -.004f, .026f),
                (-.020f, .028f, -.012f, .0275f),
                (.185f, .028f, -.014f, .0265f),
                (.316f, .026f, -.013f, .024f));
            F(Chrome, 0f, .027f, .120f, .054f, .004f, .35f, 0, 0, 0, .001f);
            F(SlideBlack, 0f, -.018f, .235f, .034f, .009f, .148f, 0, 0, 0, .0015f);
            for (float z = .175f; z < .300f; z += .020f)
                D(Gunmetal, 0f, -.024f, z, .038f, .005f, .010f, 0, 0, 0, .0008f);
            F(SlideBlack, 0f, -.044f, .248f, .042f, .032f, .112f, 0, 0, 0, .005f);
            F(Gunmetal, 0f, -.036f, .248f, .048f, .014f, .070f, 0, 0, 0, .003f);
            D(Chrome, 0f, -.044f, .306f, .028f, .022f, .009f, 0, 0, 0, .002f);
            D(LaserGreen, 0f, -.044f, .311f, .009f, .009f, .004f, 0, 0, 0, .001f);

            frame.Tube(SlideBlack, new[]
            {
                new Vector3(0f, -.010f, .140f),
                new Vector3(0f, -.058f, .134f),
                new Vector3(0f, -.068f, .092f),
                new Vector3(0f, -.066f, .010f),
                new Vector3(0f, -.056f, -.024f),
                new Vector3(0f, -.016f, -.030f)
            }, new[] { .0095f, .009f, .0085f, .0085f, .009f, .0095f }, 14);

            frame.TubeElliptic(SlideBlack, new[]
            {
                new Vector3(0f, .002f, -.048f),
                new Vector3(0f, .010f, -.074f),
                new Vector3(0f, .012f, -.104f),
                new Vector3(0f, .005f, -.126f)
            }, new[] { new Vector2(.024f, .016f), new Vector2(.022f, .014f), new Vector2(.017f, .010f), new Vector2(.011f, .006f) },
                Vector3.right, 14);

            for (int side = -1; side <= 1; side += 2)
            {
                D(Gunmetal, side * .031f, .018f, -.068f, .010f, .013f, .048f, -8f, 0, 0, .002f);
                D(Copper, side * .034f, .021f, -.062f, .005f, .007f, .024f, -8f, 0, 0, .001f);
            }
            D(Gunmetal, -.031f, .020f, .062f, .009f, .011f, .046f, 0, 0, 0, .002f);
            D(Chrome, 0f, .012f, .105f, .058f, .009f, .009f, 0, 0, 0, .002f);

            frame.TubeElliptic(GripCharcoal, new[]
            {
                new Vector3(0f, -.016f, -.026f),
                new Vector3(0f, -.062f, -.043f),
                new Vector3(0f, -.112f, -.061f),
                new Vector3(0f, -.162f, -.079f),
                new Vector3(0f, -.206f, -.095f)
            }, new[]
            {
                new Vector2(.025f, .036f),
                new Vector2(.027f, .038f),
                new Vector2(.0275f, .039f),
                new Vector2(.028f, .040f),
                new Vector2(.0285f, .041f)
            }, Vector3.right, 16);
            for (int side = -1; side <= 1; side += 2)
                D(Gunmetal, side * .026f, -.114f, -.062f, .004f, .135f, .052f, 19f, 0, 0, .0018f);

            F(SlideBlack, 0f, -.212f, -.097f, .068f, .022f, .096f, 19f, 0, 0, .005f);
            D(Copper, 0f, -.220f, -.100f, .070f, .005f, .098f, 19f, 0, 0, .001f);

            shell = frame.Bake(root, "ViperShell");
            var barrelMesh = new ShellMesh();
            barrelMesh.Ring(Copper, .009f, .0168f, .002f, .336f, .0018f, 0, 360, 24);
            barrelMesh.Ring(CopperBright, .0158f, .0205f, .002f, .106f, .002f, 0, 360, 20);
            barrelMesh.Ring(MatteBlack, 0f, .0095f, .326f, .337f, .0008f, 0, 360, 16);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                barrelMesh.Panel(CopperBright,
                    new Vector3(Mathf.Cos(a) * .0168f, Mathf.Sin(a) * .0168f, .210f),
                    new Vector3(.0042f, .0042f, .148f), .001f, new Vector3(0, 0, i * 60f));
            }
            barrelMesh.Bake(shell, "ViperBarrel").localPosition = new Vector3(0f, .052f, 0f);
            trim = details.Bake(shell, "ViperTrim");

            var slideMesh = new ShellMesh();
            slideMesh.Loft(SlideBlack,
                (-.066f, .084f, .027f, .0285f),
                (-.045f, .088f, .027f, .029f),
                (.112f, .088f, .027f, .029f),
                (.322f, .086f, .027f, .027f),
                (.334f, .078f, .031f, .024f));
            slideMesh.Panel(Gunmetal, new Vector3(0f, .087f, .128f), new Vector3(.042f, .007f, .372f), .0025f);
            for (int i = 0; i < 3; i++)
            {
                float z = .186f + i * .036f;
                for (int side = -1; side <= 1; side += 2)
                    slideMesh.Panel(Copper, new Vector3(side * .0285f, .064f, z), new Vector3(.005f, .016f, .022f), .001f, new Vector3(-14f, 0, 0));
            }
            slideMesh.Panel(CopperBright, new Vector3(.008f, .085f, .054f), new Vector3(.034f, .010f, .074f), .0018f);
            slideMesh.Panel(CopperBright, new Vector3(.027f, .067f, .054f), new Vector3(.008f, .028f, .072f), .0015f);
            slideMesh.Serrations(Gunmetal, .029f, .058f, -.048f, 9, .0105f, .042f, .0055f, .0055f, -20f);
            slideMesh.Serrations(Gunmetal, .029f, .058f, .240f, 6, .0115f, .038f, .005f, .0055f, -20f);
            slideMesh.Panel(MatteBlack, new Vector3(0f, .057f, -.068f), new Vector3(.046f, .050f, .008f), .0025f);
            slideMesh.Panel(Gunmetal, new Vector3(0f, .068f, -.071f), new Vector3(.018f, .016f, .004f), .001f);
            slideMesh.Panel(SlideBlack, new Vector3(0f, .089f, -.042f), new Vector3(.044f, .009f, .026f), .0018f);
            slideMesh.Panel(SlideBlack, new Vector3(-.0145f, .099f, -.042f), new Vector3(.0135f, .014f, .020f), .0016f);
            slideMesh.Panel(SlideBlack, new Vector3(.0145f, .099f, -.042f), new Vector3(.0135f, .014f, .020f), .0016f);
            slideMesh.Panel(TritiumGreen, new Vector3(-.0145f, .099f, -.053f), new Vector3(.0036f, .0036f, .002f), .0006f);
            slideMesh.Panel(TritiumGreen, new Vector3(.0145f, .099f, -.053f), new Vector3(.0036f, .0036f, .002f), .0006f);
            slideMesh.Panel(SlideBlack, new Vector3(0f, .098f, .312f), new Vector3(.009f, .017f, .020f), .0014f);
            slideMesh.Panel(OpticDot, new Vector3(0f, .101f, .301f), new Vector3(.0046f, .0046f, .003f), .0008f);
            bolt = slideMesh.Bake(shell, "ViperSlide");

            var hammerMesh = new ShellMesh();
            hammerMesh.Panel(Copper, new Vector3(0f, .018f, -.016f), new Vector3(.015f, .044f, .022f), .0025f, new Vector3(-32f, 0f, 0f));
            hammerMesh.Panel(CopperBright, new Vector3(0f, .034f, -.036f), new Vector3(.015f, .016f, .028f), .0025f, new Vector3(-16f, 0f, 0f));
            hammerMesh.Panel(MatteBlack, new Vector3(0f, .028f, -.026f), new Vector3(.017f, .011f, .012f), .0008f, new Vector3(-28f, 0f, 0f));
            hammerMesh.Panel(CopperBright, new Vector3(0f, .040f, -.044f), new Vector3(.017f, .009f, .014f), .0016f, new Vector3(-12f, 0f, 0f));
            hammer = hammerMesh.Bake(shell, "ViperHammer");
            hammer.localPosition = new Vector3(0f, .022f, -.060f);

            var triggerMesh = new ShellMesh();
            triggerMesh.Panel(CopperBright, new Vector3(0f, -.020f, .002f), new Vector3(.012f, .038f, .010f), .002f, new Vector3(-8f, 0, 0));
            triggerMesh.Panel(MatteBlack, new Vector3(0f, -.020f, .002f), new Vector3(.0135f, .018f, .0045f), .0006f, new Vector3(-8f, 0, 0));
            trigger = triggerMesh.Bake(shell, "ViperTrigger");
            trigger.localPosition = new Vector3(0f, -.012f, .048f);

            var magMesh = new ShellMesh();
            magMesh.TubeElliptic(Gunmetal, new[]
            {
                new Vector3(0f, -.018f, -.027f),
                new Vector3(0f, -.110f, -.060f),
                new Vector3(0f, -.212f, -.097f),
                new Vector3(0f, -.240f, -.107f)
            }, new[]
            {
                new Vector2(.020f, .029f),
                new Vector2(.021f, .030f),
                new Vector2(.021f, .030f),
                new Vector2(.024f, .034f)
            }, Vector3.right, 14);
            // Visible brass 9mm/.45 cartridge at top feed lips + copper basepad
            magMesh.Ring(Brass, 0f, .0095f, -.046f, -.004f, .0015f, 0, 360, 14);
            magMesh.Panel(CopperBright, new Vector3(0f, -.008f, -.002f), new Vector3(.012f, .012f, .016f), .003f);
            magMesh.Panel(SlideBlack, new Vector3(0f, -.246f, -.109f), new Vector3(.056f, .026f, .082f), .004f, new Vector3(19f, 0, 0));
            magMesh.Panel(Copper, new Vector3(0f, -.234f, -.105f), new Vector3(.054f, .006f, .076f), .001f, new Vector3(19f, 0, 0));
            mag = magMesh.Bake(shell, "ViperMag");

            handRig = TacticalHandBuilder.Build(HandStance.PistolDualGrip, "Viper", shell);

            AddLaserAndFlash(new ShellMesh(), new ShellMesh(), new ShellMesh(), shell, "Viper",
                new Vector3(0f, -.044f, .312f), new Vector3(0f, .052f, .352f),
                FlashWhite, FlashAmber, out laser, out laserDot, out flash);
        }

        // 2. STRIKER L — FN SCAR-L Tactical Carbine (monolithic CNC receiver, folding UGG stock, EOTech optic, PMAG)
        static void BuildStrikerCarbine(Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            var body = new ShellMesh();
            var detail = new ShellMesh();
            void P(Color32 c, float z, float y, float length, float height, float width, float angle = 0, float x = 0, float bevel = .0026f)
                => detail.Panel(c, new Vector3(x, y, z), new Vector3(width, height, length), bevel, new Vector3(angle, 0, 0));

            // Heavy fluted barrel + gas block + 3-prong flash suppressor
            body.Ring(Gunmetal, 0, .0125f, .24f, .68f, .002f, 0, 360, 24);
            body.Ring(SlideBlack, 0, .0185f, .65f, .74f, .002f, 0, 360, 24);
            for (int i = 0; i < 3; i++)
                detail.Panel(Chrome, new Vector3(0f, 0f, .71f), new Vector3(.010f, .036f, .052f), .002f, new Vector3(0f, 0f, i * 60f));

            // Monolithic SCAR-L upper receiver + integral full-length Picatinny rail
            body.Loft(DesertCamo,
                (-.072f, .036f, -.036f, .028f),
                (-.035f, .052f, -.048f, .036f),
                (.470f, .052f, -.044f, .035f),
                (.495f, .040f, -.032f, .030f));
            // Lower receiver & flared STANAG magwell
            body.Loft(TanPolymer,
                (-.040f, -.022f, -.052f, .029f),
                (.085f, -.022f, -.056f, .032f),
                (.110f, -.022f, -.092f, .034f),
                (.215f, -.022f, -.084f, .034f),
                (.230f, -.022f, -.044f, .031f));

            // Folding UGG-boot SCAR buttstock with adjustable cheek riser + rubber pad
            body.Loft(DesertCamo,
                (-.395f, .022f, -.145f, .025f),
                (-.350f, .036f, -.132f, .029f),
                (-.215f, .042f, -.068f, .028f),
                (-.135f, .026f, -.042f, .026f),
                (-.062f, .028f, -.032f, .024f));
            P(DarkEarth, -.080f, 0f, .024f, .084f, .068f, 0, 0, .004f);
            P(TanPolymer, -.230f, .046f, .195f, .026f, .056f, 0, 0, .006f);
            P(MatteBlack, -.402f, -.060f, .022f, .165f, .056f, 0, 0, .005f);

            // Top Picatinny rail teeth + M-LOK side vents + brass deflector + pistol grip + stubby foregrip
            P(SlideBlack, .205f, .056f, .54f, .010f, .036f, 0, 0, .002f);
            for (float z = -.04f; z < .47f; z += .018f)
                P(DarkEarth, z, .063f, .010f, .008f, .042f, 0, 0, .0016f);
            for (int i = 0; i < 4; i++)
            {
                P(MatteBlack, .265f + i * .052f, .012f, .030f, .015f, .073f, 0, 0, .002f);
                P(DarkEarth, .055f + i * .044f, .016f, .018f, .022f, .076f, 0, 0, .002f);
            }
            P(TanPolymer, -.016f, .020f, .032f, .028f, .078f, 18f, .012f, .003f);
            P(GripCharcoal, -.042f, -.112f, .058f, .158f, .045f, 20f, 0, .006f);
            P(SlideBlack, .049f, -.089f, .110f, .010f, .018f, 0, 0, .003f);
            P(SlideBlack, .043f, -.064f, .010f, .046f, .012f, 15f, 0, .002f);
            P(SlideBlack, .315f, -.062f, .054f, .064f, .036f, 16f, 0, .005f);
            P(DarkEarth, .315f, -.092f, .048f, .016f, .038f, 16f, 0, .004f);

            // Side PEQ-15 tactical laser box + flip-up front sight
            P(TanPolymer, .41f, .014f, .092f, .026f, .032f, 0, -.048f, .004f);
            P(Chrome, .458f, .014f, .014f, .018f, .022f, 0, -.048f, .003f);
            P(DarkEarth, .512f, .020f, .030f, .060f, .030f);
            P(SlideBlack, .520f, .056f, .014f, .052f, .016f, 8f);

            AddBeveledHoloSight(detail, DesertCamo, DarkEarth, OpticDot);

            shell = body.Bake(root, "StrikerShell");
            trim = detail.Bake(shell, "StrikerCoil");

            var magMesh = new ShellMesh();
            var magPivot = new Vector3(0, -.055f, .153f + .62f);
            magMesh.Arch(TanPolymer, magPivot, .62f - .044f, .62f + .044f, .046f, 180f, 16f, .004f);
            for (int i = -1; i <= 1; i++)
                magMesh.Arch(DarkEarth, magPivot, .62f + i * .020f - .004f, .62f + i * .020f + .004f, .048f, 184f, 10f, .001f);
            magMesh.Panel(Brass, new Vector3(0f, -.040f, .155f), new Vector3(.018f, .012f, .046f), .003f);
            mag = magMesh.Bake(shell, "StrikerMag");

            var boltMesh = new ShellMesh();
            boltMesh.Panel(Chrome, new Vector3(.026f, .032f, .085f), new Vector3(.024f, .018f, .115f), .003f);
            boltMesh.Panel(SlideBlack, new Vector3(-.046f, .038f, .055f), new Vector3(.036f, .014f, .020f), .002f);
            bolt = boltMesh.Bake(shell, "StrikerBolt");

            var trigMesh = new ShellMesh();
            trigMesh.Panel(Copper, new Vector3(0f, -.016f, .002f), new Vector3(.009f, .034f, .009f), .0015f, new Vector3(12f, 0, 0));
            trigger = trigMesh.Bake(shell, "StrikerTrigger");
            trigger.localPosition = new Vector3(0f, -.044f, .032f);
            hammer = null;

            handRig = TacticalHandBuilder.Build(HandStance.RifleGrip, "Striker", shell);

            AddLaserAndFlash(new ShellMesh(), new ShellMesh(), new ShellMesh(), shell, "Striker",
                new Vector3(-.048f, .014f, .458f), Vector3.forward * .74f,
                FlashWhite, FlashAmber, out laser, out laserDot, out flash);
        }

        // 3. COMET M — Modernized AKM 7.62x39 (stamped receiver, ribbed dust cover, elevated gas tube, walnut furniture, banana mag)
        static void BuildCometAK(Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            var body = new ShellMesh();
            var detail = new ShellMesh();
            void P(Color32 c, float z, float y, float length, float height, float width, float angle = 0, float x = 0, float bevel = .0026f)
                => detail.Panel(c, new Vector3(x, y, z), new Vector3(width, height, length), bevel, new Vector3(angle, 0, 0));

            // Exposed AK barrel + elevated AK gas tube + slant compensator
            body.Ring(Gunmetal, 0, .0125f, .24f, .70f, .002f, 0, 360, 24);
            body.Ring(SlideBlack, 0, .0175f, .69f, .755f, .002f, 0, 360, 20);
            detail.Panel(SlideBlack, new Vector3(0f, .004f, .748f), new Vector3(.024f, .024f, .028f), .003f, new Vector3(-28f, 0, 0));
            // Characteristic upper gas tube above barrel
            body.Ring(Gunmetal, 0, .0115f, .22f, .515f, .002f, 0, 360, 18);
            P(Gunmetal, .37f, .034f, .29f, .022f, .024f, 0, 0, .006f);
            P(SlideBlack, .515f, .022f, .032f, .048f, .028f, 18f, 0, .003f);

            // Stamped steel AK receiver + ribbed dust cover
            body.Loft(Gunmetal,
                (-.078f, .032f, -.042f, .026f),
                (-.040f, .048f, -.046f, .032f),
                (.215f, .048f, -.046f, .032f),
                (.235f, .034f, -.036f, .029f));
            // Ribbed top dust cover
            P(SlideBlack, .078f, .054f, .285f, .016f, .054f, 0, 0, .006f);
            for (float z = -.02f; z < .17f; z += .034f)
                P(Steel, z, .062f, .012f, .005f, .048f, 0, 0, .0015f);

            // Classic sloped AKM walnut stock + steel buttplate
            body.Loft(Walnut,
                (-.405f, .004f, -.148f, .024f),
                (-.345f, .016f, -.132f, .027f),
                (-.210f, .016f, -.068f, .026f),
                (-.085f, .024f, -.042f, .025f));
            P(SlideBlack, -.410f, -.072f, .018f, .156f, .050f, 0, 0, .004f);
            P(Steel, -.092f, -.008f, .028f, .068f, .056f, 0, 0, .003f);

            // Rich walnut pistol grip + classic upper/lower walnut handguard with steel retainer
            P(WalnutDark, -.040f, -.112f, .054f, .156f, .042f, 22f, 0, .006f);
            body.Loft(Walnut, (.236f, .030f, -.026f, .030f), (.28f, .040f, -.040f, .035f),
                (.420f, .038f, -.034f, .032f), (.452f, .028f, -.026f, .028f));
            P(SlideBlack, .456f, .004f, .020f, .068f, .062f, 0, 0, .003f);
            P(SlideBlack, .046f, -.084f, .105f, .009f, .016f, 0, 0, .0025f);
            // Hooded AK front sight tower + rear tangent leaf sight + right selector bar
            P(SlideBlack, .645f, .028f, .024f, .072f, .026f, -8f, 0, .002f);
            P(OpticDot, .645f, .062f, .006f, .014f, .004f, 0, 0, .0008f);
            P(Steel, .185f, .058f, .085f, .014f, .030f, 0, 0, .002f);
            P(Steel, .085f, .012f, .145f, .014f, .008f, 0, .034f, .0015f);

            // Side-mounted dovetail rail + low-profile reflex optic
            P(Gunmetal, .040f, .024f, .115f, .032f, .012f, 0, -.036f, .002f);
            P(SlideBlack, .040f, .052f, .086f, .028f, .046f, 0, -.020f, .003f);
            AddBeveledHoloSight(detail, SlideBlack, Gunmetal, OpticDot);

            // Underbarrel rail laser module
            P(SlideBlack, .465f, -.026f, .078f, .022f, .028f, 0, 0, .004f);
            P(Chrome, .506f, -.026f, .012f, .016f, .020f, 0, 0, .003f);

            shell = body.Bake(root, "CometShell");
            trim = detail.Bake(shell, "CometCoil");

            // Iconic curved 7.62 banana steel magazine with stamped vertical ribs
            var magMesh = new ShellMesh();
            float magRadius = .255f;
            float magArc = 46f;
            var magPivot = new Vector3(0, -.055f, .153f + magRadius);
            magMesh.Arch(Steel, magPivot, magRadius - .044f, magRadius + .044f, .044f, 180f, magArc, .004f);
            for (int i = -1; i <= 1; i++)
            {
                float r = magRadius + i * .019f;
                magMesh.Arch(Gunmetal, magPivot, r - .004f, r + .004f, .046f, 188f, magArc - 11f, .001f);
            }
            magMesh.Arch(SlideBlack, magPivot, magRadius - .047f, magRadius + .047f, .048f, 180f + magArc - 2f, 2f, .002f);
            magMesh.Panel(Brass, new Vector3(0f, -.036f, .155f), new Vector3(.018f, .012f, .048f), .003f);
            mag = magMesh.Bake(shell, "CometMag");

            // Right-side hooked AK charging handle & steel bolt carrier
            var boltMesh = new ShellMesh();
            boltMesh.Panel(Chrome, new Vector3(.028f, .028f, .095f), new Vector3(.022f, .018f, .118f), .003f);
            boltMesh.Panel(Steel, new Vector3(.048f, .026f, .090f), new Vector3(.032f, .014f, .020f), .0025f);
            bolt = boltMesh.Bake(shell, "CometBolt");

            var trigMesh = new ShellMesh();
            trigMesh.Panel(Steel, new Vector3(0f, -.016f, .002f), new Vector3(.009f, .034f, .009f), .0015f, new Vector3(12f, 0, 0));
            trigger = trigMesh.Bake(shell, "CometTrigger");
            trigger.localPosition = new Vector3(0f, -.044f, .032f);
            hammer = null;

            handRig = TacticalHandBuilder.Build(HandStance.RifleGrip, "Comet", shell);

            AddLaserAndFlash(new ShellMesh(), new ShellMesh(), new ShellMesh(), shell, "Comet",
                new Vector3(0f, -.026f, .506f), Vector3.forward * .755f,
                FlashWhite, FlashAmber, out laser, out laserDot, out flash);
        }

        // 4. SUNBEAM — Military Directed-Energy Rail Carbine (split accelerator rails, plasma coils, thumbhole stock, energy cell)
        static void BuildSunbeamRail(Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            var body = new ShellMesh();
            var detail = new ShellMesh();
            void P(Color32 c, float z, float y, float length, float height, float width, float angle = 0, float x = 0, float bevel = .0025f)
                => detail.Panel(c, new Vector3(x, y, z), new Vector3(width, height, length), bevel, new Vector3(angle, 0, 0));

            // Twin split electromagnetic accelerator rails with glowing cyan core channel
            body.Loft(Gunmetal,
                (-.075f, .034f, -.042f, .030f),
                (.180f, .048f, -.046f, .036f),
                (.240f, .042f, -.036f, .032f));
            P(SlideBlack, .475f, .038f, .47f, .020f, .046f, 0, 0, .004f);
            P(SlideBlack, .475f, -.016f, .47f, .020f, .046f, 0, 0, .004f);
            P(Chrome, .480f, .011f, .44f, .016f, .024f, 0, 0, .002f);
            for (int i = 0; i < 6; i++)
            {
                float z = .26f + i * .065f;
                P(ShellMesh.Mint, z, .011f, .034f, .022f, .038f, 0, 0, .002f);
                P(Steel, z + .028f, .011f, .014f, .054f, .054f, 0, 0, .0025f);
            }
            // Emitter muzzle shroud
            P(Gunmetal, .725f, .011f, .048f, .062f, .054f, 0, 0, .005f);
            P(ShellMesh.Ice, .748f, .011f, .012f, .026f, .026f, 0, 0, .003f);

            // Precision angled carbon stock + thumbhole strut
            body.Loft(MatteBlack,
                (-.390f, .016f, -.142f, .024f),
                (-.220f, .032f, -.070f, .027f),
                (-.075f, .028f, -.038f, .026f));
            P(Steel, -.235f, .038f, .185f, .018f, .046f, 0, 0, .004f);
            P(GripCharcoal, -.042f, -.112f, .058f, .158f, .044f, 20f, 0, .006f);
            P(SlideBlack, -.155f, -.156f, .190f, .022f, .034f, -12f, 0, .004f);
            P(SlideBlack, .049f, -.089f, .110f, .010f, .018f, 0, 0, .003f);
            P(SlideBlack, .315f, -.058f, .060f, .052f, .036f, 20f, 0, .005f);

            // Glowing plasma cooling fins along receiver flanks
            for (int i = 0; i < 4; i++)
                P(ShellMesh.Mint, .01f + i * .048f, .022f, .026f, .011f, .076f, -18f, 0, .0015f);

            AddBeveledHoloSight(detail, Steel, SlideBlack, ShellMesh.Mint);

            P(SlideBlack, .42f, .014f, .084f, .024f, .030f, 0, -.046f, .004f);
            P(Chrome, .464f, .014f, .014f, .018f, .022f, 0, -.046f, .003f);

            shell = body.Bake(root, "SunbeamShell");
            trim = detail.Bake(shell, "SunbeamRotor");

            // Glowing cyan energy cell magazine
            var magMesh = new ShellMesh();
            magMesh.Panel(Steel, new Vector3(0f, -.110f, .148f), new Vector3(.044f, .135f, .078f), .004f, new Vector3(-12f, 0, 0));
            magMesh.Panel(ShellMesh.Mint, new Vector3(0f, -.115f, .148f), new Vector3(.048f, .085f, .016f), .0015f, new Vector3(-12f, 0, 0));
            magMesh.Panel(SlideBlack, new Vector3(0f, -.180f, .132f), new Vector3(.050f, .020f, .084f), .003f, new Vector3(-12f, 0, 0));
            mag = magMesh.Bake(shell, "SunbeamMag");

            var boltMesh = new ShellMesh();
            boltMesh.Panel(Chrome, new Vector3(.026f, .034f, .09f), new Vector3(.022f, .016f, .105f), .003f);
            boltMesh.Panel(ShellMesh.Mint, new Vector3(-.044f, .038f, .055f), new Vector3(.034f, .012f, .020f), .002f);
            bolt = boltMesh.Bake(shell, "SunbeamBolt");

            var trigMesh = new ShellMesh();
            trigMesh.Panel(ShellMesh.Mint, new Vector3(0f, -.016f, .002f), new Vector3(.009f, .034f, .009f), .0015f, new Vector3(12f, 0, 0));
            trigger = trigMesh.Bake(shell, "SunbeamTrigger");
            trigger.localPosition = new Vector3(0f, -.044f, .032f);
            hammer = null;

            handRig = TacticalHandBuilder.Build(HandStance.RifleGrip, "Sunbeam", shell);

            AddLaserAndFlash(new ShellMesh(), new ShellMesh(), new ShellMesh(), shell, "Sunbeam",
                new Vector3(-.046f, .014f, .464f), Vector3.forward * .755f,
                ShellMesh.Ice, ShellMesh.Mint, out laser, out laserDot, out flash);
        }
    }
}
#endif
