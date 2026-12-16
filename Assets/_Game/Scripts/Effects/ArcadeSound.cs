using UnityEngine;

namespace RealityStrike.Effects
{
    // Layer a short noise attack, a falling tone and a delayed tail. No recorded samples.
    public static class ArcadeSound
    {
        const int Rate = 32000;

        public static AudioClip Shot(int style)
        {
            var random = new System.Random(193 + style);
            bool heavy = style == 2;
            float duration = heavy ? .55f : .34f;
            float[] samples = new float[(int)(Rate * duration)];
            float filtered = 0, phase = 0, harmonic = 0;
            int delay = (int)(Rate * (heavy ? .089f : .052f));
            for (int i=0;i<samples.Length;i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(random.NextDouble()*2-1);
                filtered += (noise-filtered)*(heavy ? .24f : .57f);
                float attack = Mathf.Min(1,t*2400);
                float fall = Mathf.Exp(-t * (heavy ? 13 : 21));
                phase += 2*Mathf.PI/Rate * (style == 0 ? 185 + 830*fall :
                    heavy ? 96 + 248*Mathf.Exp(-61*t) : 165 + 390*Mathf.Exp(-85*t));
                harmonic += 2*Mathf.PI/Rate * (heavy ? 357 + 215*fall : 763 + 990*fall);
                float bass = Mathf.Sin(phase) + .58f*Mathf.Sin(phase*2.02f) + .28f*Mathf.Sin(phase*3.04f);
                float snap = (noise-filtered)*Mathf.Exp(-t*92)*1.2f;
                float body = filtered*Mathf.Exp(-t*(heavy ? 16 : 35))*2.4f;
                float tone = Mathf.Sin(harmonic)*Mathf.Exp(-t*24);
                float wave = style == 0 ? .52f*bass*fall + .25f*tone + .12f*snap :
                    snap + body + bass*fall*.72f + tone*(heavy ? .11f : .21f);
                wave = wave * attack + (i>=delay ? samples[i-delay]*.22f : 0);
                samples[i] = .95f*wave/(.74f+Mathf.Abs(wave));
            }
            return Clip("Pulse " + style,samples);
        }

        public static AudioClip Reload(int style)
        {
            var random = new System.Random(77+style);
            var samples = new float[(int)(Rate*1.45f)];
            for(int i=0;i<samples.Length;i++)
            {
                float t = (float)i/Rate;
                float slide = Mathf.Sin(2*Mathf.PI*((115+style*47)*t+175*t*t));
                float noise = (float)(random.NextDouble()*2-1);
                float click = Pop(t-.03f)+Pop(t-.24f)+Pop(t-1.06f)+Pop(t-1.25f);
                samples[i] = .17f*slide*Mathf.Sin(Mathf.PI*t/1.45f)+click*(.45f*noise+.22f*Mathf.Sin(5200*t));
            }
            return Clip("Charge " + style,samples);
        }

        static float Pop(float t) => t<0 ? 0 : Mathf.Exp(-58*t);

        static AudioClip Clip(string label,float[] data)
        {
            var clip = AudioClip.Create(label,data.Length,1,Rate,false);
            clip.SetData(data,0);
            return clip;
        }
    }
}
