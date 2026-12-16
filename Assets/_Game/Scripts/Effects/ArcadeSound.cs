using UnityEngine;

namespace RealityStrike.Effects
{
    // Synthesizes distinct per-weapon ballistic/energy shots, staged reloads, empty clicks and hit confirms.
    public static class ArcadeSound
    {
        const int Rate = 32000;

        public static AudioClip Shot(int style)
        {
            var random = new System.Random(211 + style * 37);
            float duration = style == 2 ? .58f : style == 3 ? .42f : style == 1 ? .36f : .40f;
            var samples = new float[(int)(Rate * duration)];
            float lp = 0f, hpPrev = 0f, phase = 0f, harmonic = 0f, sub = 0f;
            int echo1 = (int)(Rate * (style == 2 ? .085f : style == 3 ? .062f : .052f));
            int echo2 = (int)(Rate * (style == 2 ? .145f : style == 3 ? .115f : .095f));

            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (style == 2 ? .22f : style == 3 ? .42f : style == 1 ? .48f : .65f);
                float high = noise - hpPrev;
                hpPrev = noise * .75f;
                float attack = Mathf.Min(1f, t * 3200f);

                float wave;
                if (style == 0) // Sunbeam: magnetic plasma rifle crack + harmonic energy tail
                {
                    phase += 2f * Mathf.PI / Rate * (165f + 1150f * Mathf.Exp(-t * 28f));
                    harmonic += 2f * Mathf.PI / Rate * (920f + 1450f * Mathf.Exp(-t * 16f));
                    float crack = (high * .55f + noise * .25f) * Mathf.Exp(-t * 75f);
                    float plasma = (Mathf.Sin(phase) + .45f * Mathf.Sin(phase * 2.1f)) * Mathf.Exp(-t * 15f);
                    float shimmer = Mathf.Sin(harmonic) * Mathf.Exp(-t * 19f);
                    wave = .45f * crack + .58f * plasma + .32f * shimmer;
                }
                else if (style == 3) // Viper 2011: crisp tactical 9mm/.45 snap + heavy punch + slide cycle clack
                {
                    phase += 2f * Mathf.PI / Rate * (135f + 620f * Mathf.Exp(-t * 88f));
                    sub += 2f * Mathf.PI / Rate * (68f + 110f * Mathf.Exp(-t * 48f));
                    float crack = (noise * .92f + high * .78f) * Mathf.Exp(-t * 125f);
                    float bark = lp * Mathf.Exp(-t * 28f) * 2.7f;
                    float punch = (Mathf.Sin(phase) * .62f + Mathf.Sin(sub) * .78f) * Mathf.Exp(-t * 24f);
                    float slideBack = t > .026f ? (high * .55f + Mathf.Sin(2f * Mathf.PI * 2650f * t) * .28f) * Mathf.Exp(-(t - .026f) * 165f) : 0f;
                    float slideReturn = t > .068f ? (high * .42f + Mathf.Sin(2f * Mathf.PI * 1980f * t) * .24f) * Mathf.Exp(-(t - .068f) * 150f) : 0f;
                    wave = .95f * crack + .78f * bark + .75f * punch + .52f * slideBack + .38f * slideReturn;
                }
                else if (style == 1) // Striker L: crisp 5.56 tactical carbine snap + bolt clack
                {
                    phase += 2f * Mathf.PI / Rate * (145f + 460f * Mathf.Exp(-t * 95f));
                    sub += 2f * Mathf.PI / Rate * (78f + 120f * Mathf.Exp(-t * 55f));
                    float transient = (noise * .8f + high * .6f) * Mathf.Exp(-t * 145f);
                    float midBark = lp * Mathf.Exp(-t * 36f) * 2.2f;
                    float chest = (Mathf.Sin(phase) * .55f + Mathf.Sin(sub) * .65f) * Mathf.Exp(-t * 26f);
                    float boltClack = t > .022f ? (high * .45f + Mathf.Sin(2f * Mathf.PI * 2400f * t) * .22f) * Mathf.Exp(-(t - .022f) * 190f) : 0f;
                    wave = .88f * transient + .65f * midBark + .62f * chest + .45f * boltClack;
                }
                else // Comet M: heavy 7.62 rifle thump + steel AK bolt slam
                {
                    phase += 2f * Mathf.PI / Rate * (92f + 290f * Mathf.Exp(-t * 62f));
                    sub += 2f * Mathf.PI / Rate * (54f + 75f * Mathf.Exp(-t * 34f));
                    float transient = (noise * .9f + lp * .7f) * Mathf.Exp(-t * 88f);
                    float heavyBark = lp * Mathf.Exp(-t * 18f) * 2.9f;
                    float chest = (Mathf.Sin(phase) * .7f + Mathf.Sin(sub) * .85f) * Mathf.Exp(-t * 14f);
                    float steelBolt = t > .034f ? (noise * .5f + Mathf.Sin(2f * Mathf.PI * 1650f * t) * .35f) * Mathf.Exp(-(t - .034f) * 135f) : 0f;
                    wave = .82f * transient + .78f * heavyBark + .76f * chest + .55f * steelBolt;
                }

                float room = (i >= echo1 ? samples[i - echo1] * .24f : 0f) + (i >= echo2 ? samples[i - echo2] * .12f : 0f);
                wave = wave * attack + room;
                samples[i] = .92f * wave / (.68f + Mathf.Abs(wave));
            }
            return Clip("Shot_" + style, samples);
        }

        public static AudioClip Reload(int style)
        {
            var random = new System.Random(91 + style * 29);
            float duration = 1.48f;
            var samples = new float[(int)(Rate * duration)];
            float pitchBase = style == 0 ? 190f : style == 3 ? 215f : style == 1 ? 155f : 115f;

            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                // Stage 1: latch click (.16s) + slide out (.24s)
                float magRelease = Click(t - .16f, 95f) * (.55f * noise + .45f * Mathf.Sin(2f * Mathf.PI * 2600f * t));
                float slideOut = Env(t, .22f, .44f) * (.18f * noise + .08f * Mathf.Sin(2f * Mathf.PI * 420f * t));
                // Stage 2: firm mag insert + lock slap (.88s - .98s)
                float magInsert = Click(t - .88f, 45f) * (.65f * Mathf.Sin(2f * Mathf.PI * (pitchBase * 1.4f) * t) + .45f * noise);
                float magLock = Click(t - .98f, 110f) * (.55f * noise + .4f * Mathf.Sin(2f * Mathf.PI * 3100f * t));
                // Stage 3: charging handle / bolt rack (1.14s pull, 1.26s forward slam)
                float boltPull = Click(t - 1.14f, 75f) * (.52f * noise + .38f * Mathf.Sin(2f * Mathf.PI * (1850f - style * 240f) * t));
                float boltSlam = Click(t - (style == 3 ? 1.24f : 1.26f), style == 3 ? 72f : 65f) * (.76f * noise + .58f * Mathf.Sin(2f * Mathf.PI * (style == 3 ? 2550f : 2200f - style * 350f) * t));
                float energyCharge = style == 0
                    ? Env(t, .95f, 1.44f) * .22f * Mathf.Sin(2f * Mathf.PI * ((320f + 780f * (t - .95f)) * t))
                    : 0f;

                float wave = .55f * magRelease + slideOut + .68f * magInsert + .62f * magLock + .60f * boltPull + .82f * boltSlam + energyCharge;
                samples[i] = .90f * wave / (.72f + Mathf.Abs(wave));
            }
            return Clip("Reload_" + style, samples);
        }

        public static AudioClip Empty()
        {
            var random = new System.Random(503);
            var samples = new float[(int)(Rate * .09f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float wave = Mathf.Exp(-t * 140f) * (.45f * noise + .55f * Mathf.Sin(2f * Mathf.PI * 3400f * t));
                samples[i] = .75f * wave;
            }
            return Clip("DryFire", samples);
        }

        public static AudioClip Hit(bool crit = false)
        {
            var random = new System.Random(719);
            var samples = new float[(int)(Rate * .18f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float tick = Mathf.Exp(-t * 110f) * (.45f * noise + .55f * Mathf.Sin(2f * Mathf.PI * (crit ? 2650f : 1980f) * t));
                float chime = Mathf.Exp(-t * 22f) * .45f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, crit ? 1680f : 1340f, Mathf.Sqrt(t / .18f)) * t);
                samples[i] = .85f * (tick + chime);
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
