using UnityEngine;

namespace RealityStrike.Effects
{
    // Synthesizes 44.1 kHz realistic ballistic/rail shots (supersonic crack, gas blast, mechanical action,
    // multi-tap acoustic room tail), staged metallic reloads, dry-fire clicks, and tactile armor hit impacts.
    public static class ArcadeSound
    {
        const int Rate = 44100;

        public static AudioClip Shot(int style)
        {
            var random = new System.Random(211 + style * 37);
            float duration = style == 2 ? .62f : style == 1 ? .46f : style == 3 ? .48f : .54f;
            var dry = new float[(int)(Rate * duration)];
            var samples = new float[dry.Length];

            float lpLow = 0f, lpMid = 0f, lpCrack = 0f, hpPrev = 0f;
            float bp1 = 0f, bp2 = 0f;
            float phase = 0f, sub = 0f, harm = 0f;

            // Different filter coefficients & acoustic characters per firearm
            float lowCut = style == 2 ? .045f : style == 3 ? .062f : style == 1 ? .075f : .055f;
            float midCut = style == 2 ? .18f : style == 3 ? .28f : style == 1 ? .34f : .24f;
            float crackCut = style == 2 ? .55f : .72f;

            for (int i = 0; i < dry.Length; i++)
            {
                float t = (float)i / Rate;
                float n1 = (float)(random.NextDouble() * 2.0 - 1.0);
                float n2 = (float)(random.NextDouble() * 2.0 - 1.0);
                float noise = .65f * n1 + .35f * n2;

                lpLow += (noise - lpLow) * lowCut;
                lpMid += (noise - lpMid) * midCut;
                lpCrack += (noise - lpCrack) * crackCut;
                float high = noise - hpPrev;
                hpPrev = noise * .78f;

                float attack = Mathf.Min(1f, t * 4800f);
                float wave;

                if (style == 0) // Sunbeam: heavy military railcarbine capacitor discharge + EM thump
                {
                    phase += 2f * Mathf.PI / Rate * (115f + 780f * Mathf.Exp(-t * 58f));
                    sub += 2f * Mathf.PI / Rate * (62f + 40f * Mathf.Exp(-t * 42f));
                    harm += 2f * Mathf.PI / Rate * (640f + 980f * Mathf.Exp(-t * 14f));
                    float arcCrack = (high * .85f + lpCrack * .45f) * Mathf.Exp(-t * 140f);
                    float emThump = (Mathf.Sin(sub) * .95f + Mathf.Sin(phase) * .45f) * Mathf.Exp(-t * 28f);
                    float railBlast = lpMid * Mathf.Exp(-t * 22f) * 1.9f;
                    float turbine = Mathf.Sin(harm) * Mathf.Exp(-t * 13f) * .22f;
                    wave = .95f * arcCrack + .90f * emThump + .65f * railBlast + turbine;
                }
                else if (style == 3) // Viper 2011: sharp 9mm/.45 supersonic muzzle crack + fast steel slide snap
                {
                    // Short non-tonal pressure impulse (no "pew" chirp!)
                    sub += 2f * Mathf.PI / Rate * (58f + 52f * Mathf.Exp(-t * 120f));
                    float supersonicCrack = (noise * 1.15f + high * .95f) * Mathf.Exp(-t * 220f);
                    float muzzlePop = (lpCrack * 1.4f + lpMid * 2.2f) * Mathf.Exp(-t * 46f);
                    float chestThump = (lpLow * 3.8f + Mathf.Sin(sub) * .55f) * Mathf.Exp(-t * 34f);

                    // Bandpass-filtered steel slide cycle (24ms recoil back, 64ms battery return)
                    bp1 += ((high - bp1) * .38f);
                    bp2 += ((bp1 - bp2) * .28f);
                    float metalNoise = bp1 - bp2;
                    float slideBack = Click(t - .022f, 160f) * (metalNoise * 2.6f + high * .42f);
                    float slideReturn = Click(t - .062f, 140f) * (metalNoise * 2.1f + lpMid * .5f);
                    wave = 1.05f * supersonicCrack + .85f * muzzlePop + .82f * chestThump + .65f * slideBack + .48f * slideReturn;
                }
                else if (style == 1) // Striker L: tight 5.56x45mm NATO carbine crack + crisp bolt carrier snap
                {
                    sub += 2f * Mathf.PI / Rate * (66f + 48f * Mathf.Exp(-t * 140f));
                    float whipCrack = (high * 1.25f + noise * .95f) * Mathf.Exp(-t * 260f);
                    float gasBark = (lpCrack * 1.2f + lpMid * 2.4f) * Mathf.Exp(-t * 42f);
                    float pressure = (lpLow * 3.5f + Mathf.Sin(sub) * .48f) * Mathf.Exp(-t * 36f);
                    bp1 += ((high - bp1) * .42f);
                    bp2 += ((bp1 - bp2) * .30f);
                    float metalNoise = bp1 - bp2;
                    float boltCycle = Click(t - .019f, 175f) * (metalNoise * 2.4f + high * .35f);
                    wave = 1.12f * whipCrack + .88f * gasBark + .76f * pressure + .55f * boltCycle;
                }
                else // Comet M: heavy 7.62x39mm boom + deep propellant roar + stamped steel AK bolt clank
                {
                    sub += 2f * Mathf.PI / Rate * (48f + 44f * Mathf.Exp(-t * 95f));
                    float crack = (noise * 1.05f + high * .82f) * Mathf.Exp(-t * 165f);
                    float deepRoar = (lpMid * 2.9f + lpLow * 4.8f) * Mathf.Exp(-t * 24f);
                    float subPunch = Mathf.Sin(sub) * .78f * Mathf.Exp(-t * 22f);
                    bp1 += ((high - bp1) * .26f);
                    bp2 += ((bp1 - bp2) * .18f);
                    float heavyMetal = bp1 - bp2;
                    float akBoltBack = Click(t - .028f, 120f) * (heavyMetal * 3.1f + lpMid * .65f);
                    float akBoltClose = Click(t - .078f, 115f) * (heavyMetal * 2.4f + lpLow * .9f);
                    wave = .92f * crack + .95f * deepRoar + .78f * subPunch + .68f * akBoltBack + .52f * akBoltClose;
                }

                dry[i] = wave * attack;
            }

            // Multi-tap indoor/arena acoustic reflections + low-passed reverb tail
            int[] taps = {
                (int)(Rate * .018f), (int)(Rate * .037f), (int)(Rate * .061f),
                (int)(Rate * .097f), (int)(Rate * .148f), (int)(Rate * .215f)
            };
            float[] gains = { .26f, .20f, .15f, .11f, .07f, .04f };
            float tailLp = 0f;
            for (int i = 0; i < dry.Length; i++)
            {
                float refl = 0f;
                for (int k = 0; k < taps.Length; k++)
                    if (i >= taps[k]) refl += dry[i - taps[k]] * gains[k];
                tailLp += (refl - tailLp) * .22f;
                float combined = dry[i] + tailLp * .88f;
                samples[i] = .92f * combined / (.64f + Mathf.Abs(combined));
            }
            return Clip("Shot_" + style, samples);
        }

        public static AudioClip Reload(int style)
        {
            var random = new System.Random(91 + style * 29);
            float duration = 1.48f;
            var samples = new float[(int)(Rate * duration)];
            float lp = 0f, hpPrev = 0f;
            float baseTone = style == 0 ? 220f : style == 3 ? 250f : style == 1 ? 185f : 145f;

            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * .22f;
                float high = noise - hpPrev;
                hpPrev = noise * .76f;

                // Normalized reload beats converted to the 1.5 second game clock.
                float magRelease = Click(t - .21f, 115f) * (.68f * high + .32f * noise);
                float slideOut = Env(t, .22f, .44f) * (.22f * lp + .10f * high);
                float magInsert = Click(t - 1.02f, 62f) * (.75f * lp * 2.2f + .38f * noise + .32f * Mathf.Sin(2f * Mathf.PI * baseTone * t));
                float magLock = Click(t - 1.065f, 130f) * (.66f * high + .28f * Mathf.Sin(2f * Mathf.PI * 2950f * t));
                float boltPull = Click(t - 1.23f, 88f) * (.62f * high + .42f * lp * 1.8f);
                float boltSlam = Click(t - 1.39f, style == 3 ? 84f : 74f)
                    * (.82f * high + .72f * lp * 2.1f + .36f * Mathf.Sin(2f * Mathf.PI * (style == 3 ? 2450f : 1950f - style * 260f) * t));
                float energyCharge = style == 0
                    ? Env(t, .95f, 1.44f) * .18f * Mathf.Sin(2f * Mathf.PI * ((300f + 720f * (t - .95f)) * t))
                    : 0f;

                float wave = .58f * magRelease + slideOut + .72f * magInsert + .64f * magLock + .62f * boltPull + .86f * boltSlam + energyCharge;
                samples[i] = .90f * wave / (.70f + Mathf.Abs(wave));
            }
            return Clip("Reload_" + style, samples);
        }

        public static AudioClip Empty()
        {
            var random = new System.Random(503);
            var samples = new float[(int)(Rate * .09f)];
            float hpPrev = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float high = noise - hpPrev;
                hpPrev = noise * .75f;
                float wave = Mathf.Exp(-t * 165f) * (.62f * high + .42f * Mathf.Sin(2f * Mathf.PI * 3100f * t));
                samples[i] = .76f * wave;
            }
            return Clip("DryFire", samples);
        }

        public static AudioClip Hit(bool crit = false)
        {
            var random = new System.Random(719);
            var samples = new float[(int)(Rate * .20f)];
            float lp = 0f, hpPrev = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * .18f;
                float high = noise - hpPrev;
                hpPrev = noise * .76f;

                // Crisp armor/drone impact thud + sharp tactile hit confirmation click
                float impactThud = Mathf.Exp(-t * 48f) * (lp * 2.6f + Mathf.Sin(2f * Mathf.PI * (crit ? 145f : 120f) * t) * .55f);
                float crispTick = Mathf.Exp(-t * 145f) * (.58f * high + .48f * Mathf.Sin(2f * Mathf.PI * (crit ? 2450f : 1820f) * t));
                float critConfirm = crit ? Mathf.Exp(-Mathf.Max(0f, t - .045f) * 95f) * (t > .045f ? .52f * Mathf.Sin(2f * Mathf.PI * 2850f * t) : 0f) : 0f;
                float wave = impactThud + crispTick + critConfirm;
                samples[i] = .86f * wave / (.65f + Mathf.Abs(wave));
            }
            return Clip(crit ? "HitCrit" : "HitTick", samples);
        }

        static float Click(float t, float decay) => t < 0f ? 0f : Mathf.Exp(-decay * t);
        static float Env(float t, float start, float end) =>
            t < start || t > end ? 0f : Mathf.Sin(Mathf.PI * (t - start) / (end - start));

        static AudioClip Clip(string label, float[] data)
        {
            var clip = AudioClip.Create(label, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
