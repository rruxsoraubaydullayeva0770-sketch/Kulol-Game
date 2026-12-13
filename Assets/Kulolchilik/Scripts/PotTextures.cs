using UnityEngine;

namespace Kulolchilik
{
    /// <summary>Loy va sir (glazur) uchun protsedural teksturalar.</summary>
    public static class PotTextures
    {
        public const int W = 512, Hh = 256;
        public static readonly string[] PatternNames = { "Oddiy", "Chiziq", "Rishton", "To'lqin", "Gul" };

        static Texture2D New()
        {
            var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true);
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return t;
        }

        /// <summary>Ho'l loy: aylanish chiziqlari va dog'lar (aylanishi ko'rinishi uchun).</summary>
        public static Texture2D Clay(Color baseCol, Texture2D reuse = null)
        {
            var t = reuse != null ? reuse : New();
            var px = new Color32[W * Hh];
            for (int y = 0; y < Hh; y++)
            {
                float v = y / (float)Hh;
                float rings = 0.5f + 0.5f * Mathf.Sin(v * 220f + Mathf.Sin(v * 37f) * 2f);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float nu = Mathf.PerlinNoise(u * 14f, v * 40f);
                    float streak = Mathf.PerlinNoise(u * 3f + 11f, v * 90f);
                    float k = 0.86f + 0.1f * rings + 0.12f * (nu - 0.5f) + 0.1f * (streak - 0.5f);
                    if (v > 0.925f) k *= 0.82f; // ichi biroz qoraroq
                    px[y * W + x] = new Color(baseCol.r * k, baseCol.g * k, baseCol.b * k, 1f);
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        static float Band(float v, float a, float b, float aa)
        {
            return Mathf.Clamp01((v - a) / aa + 0.5f) * Mathf.Clamp01((b - v) / aa + 0.5f);
        }

        /// <summary>
        /// Sir bilan bo'yalgan tekstura.
        /// aspect = aylana uzunligi / balandlik (naqsh cho'zilib ketmasligi uchun).
        /// </summary>
        public static Texture2D Glaze(Color baseCol, Color accent, int pattern, float aspect, Texture2D reuse = null)
        {
            var t = reuse != null ? reuse : New();
            var px = new Color32[W * Hh];
            float aaV = 1.5f / Hh;
            aspect = Mathf.Clamp(aspect, 0.8f, 6f);
            int reps = Mathf.Clamp(Mathf.RoundToInt(aspect * 3.2f), 6, 18);

            for (int y = 0; y < Hh; y++)
            {
                float v = y / (float)Hh;
                float vv = v / 0.92f; // tashqi devor 0..1
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float m = 0f; // accent ulushi

                    if (v > 0.925f)
                    {
                        // ichki qism: asosiy rang, biroz qoraroq
                        Color ic = baseCol * 0.85f; ic.a = 1f;
                        px[y * W + x] = ic;
                        continue;
                    }

                    // lab yonidagi ingichka chiziq (hamma naqshlarda)
                    m = Mathf.Max(m, Band(vv, 0.955f, 1.01f, aaV));

                    switch (pattern)
                    {
                        case 1: // Chiziq
                            m = Mathf.Max(m, Band(vv, 0.12f, 0.16f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.45f, 0.53f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.58f, 0.60f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.80f, 0.86f, aaV));
                            break;

                        case 2: // Rishton: bodom (barg) motivlari + zigzag
                        {
                            m = Mathf.Max(m, Band(vv, 0.52f, 0.535f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.865f, 0.88f, aaV));
                            float cu = (u * reps) % 1f - 0.5f;          // -0.5..0.5 bitta motiv ichida
                            float lx = cu * (aspect / reps) * 4f;       // dunyo nisbatiga yaqin
                            float ly = (vv - 0.70f) * 4f;
                            // bodom shakli: ikki doira kesishmasi
                            float d1 = Mathf.Sqrt((lx - 0.28f) * (lx - 0.28f) + ly * ly);
                            float d2 = Mathf.Sqrt((lx + 0.28f) * (lx + 0.28f) + ly * ly);
                            float almond = Mathf.Clamp01((0.5f - Mathf.Max(d1, d2)) * 60f);
                            float dot = Mathf.Clamp01((0.06f - Mathf.Sqrt(lx * lx + ly * ly)) * 80f);
                            m = Mathf.Max(m, almond * (1f - dot));
                            // yon nuqtalar
                            float cu2 = ((u * reps + 0.5f) % 1f - 0.5f) * (aspect / reps) * 4f;
                            float dd = Mathf.Sqrt(cu2 * cu2 + ly * ly);
                            m = Mathf.Max(m, Mathf.Clamp01((0.07f - dd) * 80f));
                            // zigzag pastda
                            float zz = Mathf.Abs(((u * reps * 2f) % 1f) - 0.5f) * 2f; // 0..1 uchburchak
                            float zy = 0.2f + zz * 0.1f;
                            m = Mathf.Max(m, Band(vv, zy - 0.015f, zy + 0.015f, aaV));
                            break;
                        }

                        case 3: // To'lqin
                        {
                            float w1 = 0.62f + 0.07f * Mathf.Sin(u * Mathf.PI * 2f * reps * 0.5f);
                            float w2 = 0.38f + 0.07f * Mathf.Sin(u * Mathf.PI * 2f * reps * 0.5f + Mathf.PI);
                            m = Mathf.Max(m, Band(vv, w1 - 0.025f, w1 + 0.025f, aaV));
                            m = Mathf.Max(m, Band(vv, w2 - 0.025f, w2 + 0.025f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.08f, 0.11f, aaV));
                            break;
                        }

                        case 4: // Gul: olti bargli rozetkalar
                        {
                            float cu = ((u * reps * 0.7f) % 1f - 0.5f) * (aspect / (reps * 0.7f)) * 4f;
                            float ly = (vv - 0.6f) * 4f;
                            float rr = Mathf.Sqrt(cu * cu + ly * ly);
                            float th = Mathf.Atan2(ly, cu);
                            float petal = 0.42f * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(th * 3f)));
                            float flower = Mathf.Clamp01((petal - rr) * 60f);
                            float core = Mathf.Clamp01((0.1f - rr) * 60f);
                            m = Mathf.Max(m, flower * (1f - core * 0.7f));
                            m = Mathf.Max(m, Band(vv, 0.25f, 0.27f, aaV));
                            m = Mathf.Max(m, Band(vv, 0.9f, 0.915f, aaV));
                            break;
                        }
                    }

                    // sirning nozik notekisligi
                    float vr = 0.94f + 0.06f * Mathf.PerlinNoise(u * 30f, vv * 18f);
                    Color c = Color.Lerp(baseCol, accent, m) * vr;
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Devor uchun: issiq suvoq va ko'k koshin hoshiya.</summary>
        public static Texture2D Wall()
        {
            const int s = 256;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            var px = new Color32[s * s];
            Color plaster = KulolUI.Hex("E9D3AE");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s, v = y / (float)s;
                float n = Mathf.PerlinNoise(u * 8f, v * 8f) * 0.6f + Mathf.PerlinNoise(u * 30f, v * 30f) * 0.4f;
                Color c = plaster * (0.88f + 0.14f * n);
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Girih uslubidagi ko'k-firuza koshin (hoshiya uchun).</summary>
        public static Texture2D Tile()
        {
            const int s = 128;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            var px = new Color32[s * s];
            Color bg = KulolUI.Lapis, a1 = KulolUI.Turquoise, a2 = KulolUI.Cream;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float lx = x / (float)s - 0.5f, ly = y / (float)s - 0.5f;
                float d = Mathf.Abs(lx) + Mathf.Abs(ly);               // romb
                float r = Mathf.Sqrt(lx * lx + ly * ly);
                float th = Mathf.Atan2(ly, lx);
                float star = 0.28f + 0.08f * Mathf.Cos(th * 8f);
                Color c = bg;
                if (d > 0.46f) c = a1;
                if (r < star) c = a2;
                if (r < star - 0.05f) c = a1;
                if (r < 0.08f) c = KulolUI.Gold;
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        public static Texture2D Wood()
        {
            const int s = 256;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            var px = new Color32[s * s];
            Color w = KulolUI.Hex("8A5A34");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s, v = y / (float)s;
                float g = Mathf.Sin((u * 20f + Mathf.PerlinNoise(u * 3f, v * 3f) * 6f) * Mathf.PI) * 0.5f + 0.5f;
                Color c = w * (0.8f + 0.25f * g);
                c.a = 1;
                px[y * s + x] = c;
            }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }
    }
}
