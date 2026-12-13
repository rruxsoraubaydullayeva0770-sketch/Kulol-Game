using System;
using UnityEngine;

namespace Kulolchilik
{
    /// <summary>Darajalardagi maqsad shakllar (o'zbek sopol buyumlari).</summary>
    public static class PotShapes
    {
        public const int Samples = 48;
        public const float StartRadius = 0.55f;
        public const float StartHeight = 1.0f;
        public const float MinR = 0.13f, MaxR = 1.0f;
        public const float MinH = 0.3f, MaxH = 2.25f;

        public static float StartVolume => PotMesh.Volume(StartProfile(), StartHeight);

        public struct Shape
        {
            public string Name;
            public string Hint;
            public float Height;
            public Func<float, float> F;
        }

        static float SS(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static readonly Shape[] All =
        {
            new Shape { Name = "Piyola", Height = 0.62f,
                Hint = "Pastki qismini ichkariga bosing, tepasini tashqariga torting",
                F = t => 0.30f + 0.62f * Mathf.Pow(t, 0.75f) },
            new Shape { Name = "Guldon", Height = 1.85f,
                Hint = "Loyni ingichka qiling - u balandga o'sadi, labini kengaytiring",
                F = t => 0.30f + 0.16f * Mathf.Sin(Mathf.PI * Mathf.Min(t / 0.75f, 1f)) + 0.22f * SS(0.75f, 1f, t) },
            new Shape { Name = "Ko'za", Height = 1.45f,
                Hint = "Qornini kengaytiring, bo'ynini toraytiring",
                F = t => 0.26f + 0.42f * Mathf.Exp(-Mathf.Pow((t - 0.38f) / 0.26f, 2f)) + 0.12f * SS(0.82f, 1f, t) },
            new Shape { Name = "Xum", Height = 1.15f,
                Hint = "Keng qorinli katta idish - o'rtasini torting",
                F = t => 0.28f + 0.42f * Mathf.Sin(Mathf.PI * (0.12f + 0.76f * t)) },
            new Shape { Name = "Surohi", Height = 2.0f,
                Hint = "Pastda dumaloq qorin, tepada uzun ingichka bo'yin",
                F = t => 0.22f + 0.46f * Mathf.Exp(-Mathf.Pow((t - 0.25f) / 0.2f, 2f)) + 0.06f * SS(0.88f, 1f, t) },
        };

        /// <summary>Maqsad profilini boshlang'ich loy hajmiga moslab qaytaradi.</summary>
        public static float[] Profile(Shape s)
        {
            var r = new float[Samples];
            for (int i = 0; i < Samples; i++) r[i] = s.F(i / (float)(Samples - 1));
            float v = PotMesh.Volume(r, s.Height);
            float k = Mathf.Sqrt(StartVolume / v);
            for (int i = 0; i < Samples; i++) r[i] = Mathf.Clamp(r[i] * k, MinR, MaxR);
            return r;
        }

        public static float[] StartProfile()
        {
            var r = new float[Samples];
            for (int i = 0; i < Samples; i++)
            {
                float t = i / (float)(Samples - 1);
                // biroz notekis, yangi qo'yilgan loy bo'lagi
                r[i] = StartRadius * (1f - 0.06f * t * t) + 0.015f * Mathf.Sin(t * 9f);
            }
            return r;
        }
    }
}
