#if UNITY_EDITOR
using UnityEngine;

namespace RealityStrike.Effects
{
    // Builds high-craftsmanship procedural weapon meshes using smooth StudioShell.shader finish bands:
    //   a=0   : Matte polymer / armor
    //   a=38  : Smooth organic triplanar Desert Blotch Camo (Striker L, matching Video #2!)
    //   a=74  : Smooth silky brushed gunmetal / machined steel (ZERO pixel noise!)
    //   a=125 : Rich satin oil-rubbed walnut wood (Comet M!)
    //   a=168 : Smooth tactical leather gloves (built via separate TacticalHandBuilder!)
    //   a=210 : Brushed anodized copper / rose-gold (Viper 2011 barrel & hammer!)
    //   a=255 : Luminous emissive (optic ring-dot reticle, laser, tritium, muzzle flash)
    static class ArcadeShells
    {
        static readonly Color32 MatteBlack = new(22, 24, 28, 0);
        static readonly Color32 GripCharcoal = new(30, 32, 37, 0);
        static readonly Color32 DesertCamo = new(214, 190, 150, 38);   // Triplanar desert blotch camo!
        static readonly Color32 TanPolymer = new(176, 152, 118, 0);
        static readonly Color32 DarkEarth = new(118, 96, 70, 0);
        static readonly Color32 SlideBlack = new(30, 33, 39, 74);
        static readonly Color32 Gunmetal = new(54, 60, 68, 74);
        static readonly Color32 Steel = new(96, 102, 112, 74);
        static readonly Color32 Chrome = new(156, 162, 174, 74);
        static readonly Color32 Walnut = new(138, 76, 46, 125);
        static readonly Color32 Copper = new(172, 102, 56, 210);
        static readonly Color32 CopperBright = new(206, 130, 76, 210);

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
            BuildRifle(style, root, out shell, out trim, out flash, out handRig,
                out laser, out laserDot, out mag, out bolt, out hammer, out trigger);
        }

        // Smooth wide thin-beveled EOTech holographic sight (matches Video #2 reload_12_7s.png!)
        static void AddBeveledHoloSight(ShellMesh detail, Color32 bodyColor, Color32 trimColor, Color32 reticleColor)
        {
            float zc = .04f;
            // Low-profile Picatinny clamp base
            detail.Panel(trimColor, new Vector3(0f, .064f, zc), new Vector3(.058f, .012f, .092f), .0025f);
            detail.Panel(bodyColor, new Vector3(0f, .073f, zc + .006f), new Vector3(.068f, .012f, .086f), .003f);
            // Smooth rounded protective hood loop built via swept TubeElliptic (thin walls, HUGE clear window!)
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
            // Subtle windage dial turret on right flank & front battery housing
            detail.Panel(trimColor, new Vector3(.056f, .096f, zc + .008f), new Vector3(.010f, .020f, .020f), .004f);
            detail.Panel(bodyColor, new Vector3(0f, .082f, zc + .056f), new Vector3(.052f, .018f, .034f), .004f);
            detail.Panel(trimColor, new Vector3(-.022f, .086f, zc + .064f), new Vector3(.018f, .014f, .018f), .003f);

            // Crisp glowing EOTech ring + center dot + 4 micro-ticks centered cleanly around OpticCenter!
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

        // Flagship tactical 2011 semi-auto pistol matching Video 1 (smooth satin gunmetal, copper barrel & hammer,
        // angled slide serrations, flared magwell, crisp iron sights, separate dual leather gloved hand rig!)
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

            // Machined dust cover & steel rail frame
            frame.Loft(Gunmetal,
                (-.072f, .026f, -.004f, .026f),
                (-.020f, .028f, -.012f, .0275f),
                (.185f, .028f, -.014f, .0265f),
                (.316f, .026f, -.013f, .024f));
            // Flush beveled chrome slide rail seam (centered at X=0!)
            F(Chrome, 0f, .027f, .120f, .054f, .004f, .35f, 0, 0, 0, .001f);
            // Picatinny rail slots + sleek compact tactical light/laser pod
            F(SlideBlack, 0f, -.018f, .235f, .034f, .009f, .148f, 0, 0, 0, .0015f);
            for (float z = .175f; z < .300f; z += .020f)
                D(Gunmetal, 0f, -.024f, z, .038f, .005f, .010f, 0, 0, 0, .0008f);
            F(SlideBlack, 0f, -.044f, .248f, .042f, .032f, .112f, 0, 0, 0, .005f);
            F(Gunmetal, 0f, -.036f, .248f, .048f, .014f, .070f, 0, 0, 0, .003f);
            D(Chrome, 0f, -.044f, .306f, .028f, .022f, .009f, 0, 0, 0, .002f);
            D(LaserGreen, 0f, -.044f, .311f, .009f, .009f, .004f, 0, 0, 0, .001f);

            // Smooth curved trigger guard
            frame.Tube(SlideBlack, new[]
            {
                new Vector3(0f, -.010f, .140f),
                new Vector3(0f, -.058f, .134f),
                new Vector3(0f, -.068f, .092f),
                new Vector3(0f, -.066f, .010f),
                new Vector3(0f, -.056f, -.024f),
                new Vector3(0f, -.016f, -.030f)
            }, new[] { .0095f, .009f, .0085f, .0085f, .009f, .0095f }, 14);

            // Swept beavertail grip safety
            frame.TubeElliptic(SlideBlack, new[]
            {
                new Vector3(0f, .002f, -.048f),
                new Vector3(0f, .010f, -.074f),
                new Vector3(0f, .012f, -.104f),
                new Vector3(0f, .005f, -.126f)
            }, new[] { new Vector2(.024f, .016f), new Vector2(.022f, .014f), new Vector2(.017f, .010f), new Vector2(.011f, .006f) },
                Vector3.right, 14);

            // Ambidextrous safeties + copper accents + slide stop
            for (int side = -1; side <= 1; side += 2)
            {
                D(Gunmetal, side * .031f, .018f, -.068f, .010f, .013f, .048f, -8f, 0, 0, .002f);
                D(Copper, side * .034f, .021f, -.062f, .005f, .007f, .024f, -8f, 0, 0, .001f);
            }
            D(Gunmetal, -.031f, .020f, .062f, .009f, .011f, .046f, 0, 0, 0, .002f);
            D(Chrome, 0f, .012f, .105f, .058f, .009f, .009f, 0, 0, 0, .002f);

            // Compact double-stack contoured grip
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

            // Flared competition magwell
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

            // Smooth satin gunmetal reciprocating slide with crisp diagonal serrations & copper lightening cuts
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
            // Low-profile dovetail rear combat sight + front fiber-optic dot
            slideMesh.Panel(SlideBlack, new Vector3(0f, .089f, -.042f), new Vector3(.044f, .009f, .026f), .0018f);
            slideMesh.Panel(SlideBlack, new Vector3(-.0145f, .099f, -.042f), new Vector3(.0135f, .014f, .020f), .0016f);
            slideMesh.Panel(SlideBlack, new Vector3(.0145f, .099f, -.042f), new Vector3(.0135f, .014f, .020f), .0016f);
            slideMesh.Panel(TritiumGreen, new Vector3(-.0145f, .099f, -.053f), new Vector3(.0036f, .0036f, .002f), .0006f);
            slideMesh.Panel(TritiumGreen, new Vector3(.0145f, .099f, -.053f), new Vector3(.0036f, .0036f, .002f), .0006f);
            slideMesh.Panel(SlideBlack, new Vector3(0f, .098f, .312f), new Vector3(.009f, .017f, .020f), .0014f);
            slideMesh.Panel(OpticDot, new Vector3(0f, .101f, .301f), new Vector3(.0046f, .0046f, .003f), .0008f);
            bolt = slideMesh.Bake(shell, "ViperSlide");

            // Machined bronze-copper skeletonized hammer
            var hammerMesh = new ShellMesh();
            hammerMesh.Panel(Copper, new Vector3(0f, .018f, -.016f), new Vector3(.015f, .044f, .022f), .0025f, new Vector3(-32f, 0f, 0f));
            hammerMesh.Panel(CopperBright, new Vector3(0f, .034f, -.036f), new Vector3(.015f, .016f, .028f), .0025f, new Vector3(-16f, 0f, 0f));
            hammerMesh.Panel(MatteBlack, new Vector3(0f, .028f, -.026f), new Vector3(.017f, .011f, .012f), .0008f, new Vector3(-28f, 0f, 0f));
            hammerMesh.Panel(CopperBright, new Vector3(0f, .040f, -.044f), new Vector3(.017f, .009f, .014f), .0016f, new Vector3(-12f, 0f, 0f));
            hammer = hammerMesh.Bake(shell, "ViperHammer");
            hammer.localPosition = new Vector3(0f, .022f, -.060f);

            // Flat skeletonized copper trigger
            var triggerMesh = new ShellMesh();
            triggerMesh.Panel(CopperBright, new Vector3(0f, -.020f, .002f), new Vector3(.012f, .038f, .010f), .002f, new Vector3(-8f, 0, 0));
            triggerMesh.Panel(MatteBlack, new Vector3(0f, -.020f, .002f), new Vector3(.0135f, .018f, .0045f), .0006f, new Vector3(-8f, 0, 0));
            trigger = triggerMesh.Bake(shell, "ViperTrigger");
            trigger.localPosition = new Vector3(0f, -.012f, .048f);

            // Extended double-stack magazine w/ brass top round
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
            magMesh.Panel(SlideBlack, new Vector3(0f, -.246f, -.109f), new Vector3(.056f, .026f, .082f), .004f, new Vector3(19f, 0, 0));
            magMesh.Panel(Copper, new Vector3(0f, -.234f, -.105f), new Vector3(.054f, .006f, .076f), .001f, new Vector3(19f, 0, 0));
            magMesh.Panel(CopperBright, new Vector3(0f, -.012f, -.022f), new Vector3(.018f, .016f, .044f), .004f);
            mag = magMesh.Bake(shell, "ViperMag");

            // Separated articulated dual tactical gloved hands!
            handRig = TacticalHandBuilder.Build(HandStance.PistolDualGrip, "Viper", shell);

            var beamMesh = new ShellMesh();
            beamMesh.Panel(LaserGreen, new Vector3(0, 0, .5f), new Vector3(.0038f, .0038f, 1f), .0008f);
            laser = beamMesh.Bake(shell, "ViperLaser");
            laser.localPosition = new Vector3(0f, -.044f, .312f);

            var dotMesh = new ShellMesh();
            dotMesh.Ring(LaserCore, 0, .015f, -.004f, .004f, .002f);
            dotMesh.Ring(LaserGreen, .013f, .028f, -.003f, .003f, .001f);
            laserDot = dotMesh.Bake(shell, "ViperLaserDot");
            laserDot.localPosition = new Vector3(0f, -.044f, 4.3f);

            var light = new ShellMesh();
            light.Ring(FlashWhite, 0, .036f, 0, .095f, .010f);
            light.Sectors(6, FlashAmber, .024f, .108f, .004f, .042f, 0, 18);
            light.Ring(FlashAmber, .062f, .080f, .012f, .026f, .004f, 0, 360, 24);
            flash = light.Bake(shell, "ViperFlash");
            flash.localPosition = new Vector3(0f, .052f, .352f);
            flash.gameObject.SetActive(false);
        }

        // Upgraded rifles with smooth PBR finishes, wide beveled EOTech holo window, & separated TacticalHandRig!
        static void BuildRifle(int style, Transform root, out Transform shell, out Transform trim,
            out Transform flash, out TacticalHandRig handRig, out Transform laser,
            out Transform laserDot, out Transform mag, out Transform bolt, out Transform hammer,
            out Transform trigger)
        {
            bool wood = style == 2, tan = style == 1;
            string id = wood ? "Comet" : tan ? "Striker" : "Sunbeam";
            var body = new ShellMesh();
            var detail = new ShellMesh();

            // Smooth organic triplanar desert blotch camo across Striker L (matching Video #2 reload_1_5s / reload_11s!)
            Color32 paint = tan ? DesertCamo : style == 0 ? Gunmetal : Steel;
            Color32 rear = wood ? Walnut : tan ? DesertCamo : Gunmetal;
            Color32 accent = tan ? DarkEarth : Gunmetal;
            void P(Color32 c, float z, float y, float length, float height, float width, float angle = 0, float x = 0, float bevel = .0028f)
                => detail.Panel(c, new Vector3(x, y, z), new Vector3(width, height, length), bevel, new Vector3(angle, 0, 0));

            // Barrel + machined muzzle brake + flash suppressor grooves
            body.Ring(Gunmetal, 0, .0135f, .22f, .71f, .002f, 0, 360, 24);
            body.Ring(SlideBlack, 0, .0195f, .655f, .742f, .002f, 0, 360, 24);
            for (int i = 0; i < 4; i++) body.Ring(Chrome, 0, .021f, .664f + i * .011f, .669f + i * .011f, .001f, 0, 360, 20);

            // Monolithic upper receiver & lower receiver
            body.Loft(paint,
                (-.068f, .036f, -.038f, .0275f),
                (-.035f, .051f, -.049f, .036f),
                (.225f, .051f, -.049f, .036f),
                (.254f, .038f, -.034f, .031f));
            body.Loft(tan ? DesertCamo : Gunmetal,
                (.075f, -.024f, -.054f, .029f),
                (.105f, -.024f, -.088f, .033f),
                (.212f, -.024f, -.078f, .033f),
                (.225f, -.024f, -.042f, .031f));

            // Contoured buttstock + rubber recoil pad
            body.Loft(rear,
                (-.392f, .020f, -.148f, .025f),
                (-.355f, .032f, -.138f, .029f),
                (-.215f, wood ? .018f : .035f, wood ? -.062f : -.074f, .028f),
                (-.14f, .018f, -.040f, .025f),
                (-.055f, .026f, -.029f, .022f));
            P(MatteBlack, -.398f, -.063f, .020f, .168f, .056f, 0, 0, .005f);

            // Receiver accents & machined side vents (Video #2 reload_11s.png!)
            if (tan)
            {
                for (int i = 0; i < 4; i++)
                {
                    P(MatteBlack, .28f + i * .048f, .012f, .024f, .014f, .073f, 0, 0, .002f);
                    P(DarkEarth, .06f + i * .044f, .018f, .016f, .020f, .076f, 0, 0, .002f);
                }
                // Folding stock hinge block & brass deflector
                P(DarkEarth, -.082f, 0, .022f, .082f, .068f, 0, 0, .004f);
                P(TanPolymer, -.018f, .020f, .030f, .026f, .078f, 18f, .012f, .003f);
            }
            else if (style == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    P(ShellMesh.Mint, .02f + i * .046f, .022f, .026f, .012f, .075f, -18f, 0, .0015f);
                    P(ShellMesh.Mint, .26f + i * .055f, .016f, .032f, .010f, .071f, -18f, 0, .0015f);
                }
                P(Chrome, -.12f, .026f, .18f, .018f, .064f, 0, 0, .003f);
            }

            if (!wood)
            {
                P(tan ? DesertCamo : Steel, -.246f, .015f, .225f, .048f, .062f, 0, 0, .005f);
                P(accent, -.315f, -.064f, .065f, .013f, .059f, -18, 0, .003f);
            }

            // Contoured pistol grip & curved trigger guard
            P(wood ? Walnut : GripCharcoal, -.042f, -.112f, .059f, .160f, .046f, 20, 0, .006f);
            P(SlideBlack, .049f, -.089f, .110f, .010f, .018f, 0, 0, .003f);
            P(SlideBlack, .043f, -.064f, .010f, .046f, .012f, 15, 0, .002f);

            // Handguard, rails & angled foregrip
            if (wood)
            {
                body.Loft(Walnut, (.232f, .028f, -.028f, .029f), (.26f, .038f, -.042f, .034f),
                    (.405f, .034f, -.032f, .031f), (.440f, .026f, -.026f, .026f));
                P(Gunmetal, .348f, .005f, .225f, .009f, .068f);
                P(SlideBlack, .440f, 0, .018f, .068f, .062f);
                P(Steel, .480f, .026f, .095f, .019f, .023f);
                P(Gunmetal, .526f, .014f, .021f, .050f, .030f, -26);
                P(Gunmetal, .164f, .055f, .106f, .019f, .036f);
                P(SlideBlack, .129f, .068f, .028f, .015f, .039f);
            }
            else
            {
                float end = tan ? .48f : .54f;
                body.Loft(tan ? DesertCamo : Gunmetal, (.208f, .051f, -.035f, .035f), (end, .051f, -.035f, .034f));
                P(SlideBlack, (end - .042f) / 2, .054f, end + .042f, .011f, .035f, 0, 0, .002f);
                for (float z = -.035f; z < end; z += .016f) P(accent, z, .062f, .009f, .008f, .042f, 0, 0, .0016f);
                for (float z = .252f; z < end - .012f; z += .028f) P(SlideBlack, z, .026f, .019f, .008f, .070f, 0, 0, .0016f);
                for (float z = .26f; z < end; z += .016f) P(accent, z, -.012f, .009f, .030f, .078f, 0, 0, .0016f);
            }
            P(SlideBlack, .31f, -.058f, .062f, .052f, .036f, 22f, 0, .005f);
            P(Gunmetal, .31f, -.082f, .046f, .018f, .038f, 22f, 0, .004f);

            // Wide thin beveled EOTech holographic sight (matches Video #2 reload_12_7s.png!)
            Color32 opticBody = tan ? DesertCamo : style == 0 ? Steel : Gunmetal;
            Color32 opticTrim = tan ? DarkEarth : SlideBlack;
            AddBeveledHoloSight(detail, opticBody, opticTrim, style == 0 ? ShellMesh.Mint : OpticDot);

            // Compact side tactical laser pod (tan on Striker L matching Video #2!)
            P(tan ? TanPolymer : SlideBlack, .42f, .014f, .084f, .024f, .030f, 0, -.046f, .004f);
            P(Chrome, .464f, .014f, .014f, .018f, .022f, 0, -.046f, .003f);

            float tip = wood ? .625f : tan ? .515f : .565f;
            P(accent, tip, .020f, .028f, .062f, .028f);
            P(SlideBlack, tip + .006f, .052f, .013f, wood ? .038f : .054f, .016f, 8);
            if (!wood) P(accent, tip - .016f, .055f, .011f, .048f, .015f, 28);
            foreach (float z in new[] { -.02f, .013f, .092f, .184f, .215f })
            {
                P(SlideBlack, z, -.008f, .012f, .012f, .073f, 0, 0, .002f);
                P(Chrome, z, -.008f, .007f, .007f, .075f, 0, 0, .0015f);
            }

            shell = body.Bake(root, id + "Shell");
            trim = detail.Bake(shell, id + (style == 0 ? "Rotor" : "Coil"));

            var magMesh = new ShellMesh();
            float magRadius = wood ? .265f : .62f;
            float magArc = wood ? 44f : 16f;
            var magPivot = new Vector3(0, -.055f, .153f + magRadius);
            magMesh.Arch(wood ? Gunmetal : (tan ? TanPolymer : Steel), magPivot, magRadius - .044f, magRadius + .044f, .046f, 180, magArc, .004f);
            for (int i = -1; i <= 1; i++)
            {
                float r = magRadius + i * .020f;
                magMesh.Arch(accent, magPivot, r - .004f, r + .004f, .048f, 188 - (wood ? 0 : 4), magArc - (wood ? 11 : 6), .001f);
            }
            magMesh.Arch(SlideBlack, magPivot, magRadius - .047f, magRadius + .047f, .050f, 180 + magArc - 2, 2, .002f);
            if (style == 0)
                magMesh.Panel(ShellMesh.Mint, new Vector3(0, -.12f, .125f), new Vector3(.050f, .075f, .010f), .001f, new Vector3(-12, 0, 0));
            mag = magMesh.Bake(shell, id + "Mag");

            var boltMesh = new ShellMesh();
            boltMesh.Panel(Chrome, new Vector3(.026f, .034f, .09f), new Vector3(.024f, .018f, .11f), .003f);
            boltMesh.Panel(SlideBlack, new Vector3(wood ? .048f : -.046f, .040f, wood ? .085f : .055f),
                new Vector3(.036f, .014f, .020f), .002f);
            bolt = boltMesh.Bake(shell, id + "Bolt");

            var trigMesh = new ShellMesh();
            trigMesh.Panel(style == 0 ? ShellMesh.Mint : Copper, new Vector3(0f, -.016f, .002f), new Vector3(.009f, .034f, .009f), .0015f, new Vector3(12f, 0, 0));
            trigger = trigMesh.Bake(shell, id + "Trigger");
            trigger.localPosition = new Vector3(0f, -.044f, .032f);
            hammer = null;

            // Separated articulated dual gloved hands!
            handRig = TacticalHandBuilder.Build(HandStance.RifleGrip, id, shell);

            var beamMesh = new ShellMesh();
            beamMesh.Panel(LaserGreen, new Vector3(0, 0, .5f), new Vector3(.0042f, .0042f, 1f), .001f);
            laser = beamMesh.Bake(shell, id + "Laser");
            laser.localPosition = new Vector3(-.046f, .014f, .46f);

            var dotMesh = new ShellMesh();
            dotMesh.Ring(LaserCore, 0, .016f, -.004f, .004f, .002f);
            dotMesh.Ring(LaserGreen, .014f, .030f, -.003f, .003f, .001f);
            laserDot = dotMesh.Bake(shell, id + "LaserDot");
            laserDot.localPosition = new Vector3(-.046f, .014f, 4.44f);

            var light = new ShellMesh();
            Color32 coreFlash = style == 0 ? ShellMesh.Ice : FlashWhite;
            Color32 outerFlash = style == 0 ? ShellMesh.Mint : FlashAmber;
            light.Ring(coreFlash, 0, .038f, 0, .095f, .012f);
            light.Sectors(6, outerFlash, .026f, .098f, .005f, .038f, 0, 15);
            light.Ring(outerFlash, .064f, .080f, .010f, .022f, .003f, 0, 360, 24);
            flash = light.Bake(shell, id + (style == 0 ? "Pulse" : "Flash"));
            flash.localPosition = Vector3.forward * .74f;
            flash.gameObject.SetActive(false);
        }
    }
}
#endif
