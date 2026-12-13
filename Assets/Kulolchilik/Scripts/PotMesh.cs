using System.Collections.Generic;
using UnityEngine;

namespace Kulolchilik
{
    /// <summary>
    /// Aylanma jism (lathe) mesh yasovchi: tashqi devor, lab (rim), ichki devor va tub.
    /// Profil = balandlik bo'yicha teng taqsimlangan radiuslar.
    /// </summary>
    public static class PotMesh
    {
        public const int Segments = 56;

        static readonly List<Vector3> V = new List<Vector3>();
        static readonly List<Vector3> N = new List<Vector3>();
        static readonly List<Vector2> UV = new List<Vector2>();
        static readonly List<int> T = new List<int>();

        public static float Sample(float[] r, float H, float y)
        {
            if (y <= 0f) return r[0];
            if (y >= H) return r[r.Length - 1];
            float f = y / H * (r.Length - 1);
            int i = Mathf.Min((int)f, r.Length - 2);
            return Mathf.Lerp(r[i], r[i + 1], f - i);
        }

        public static void Build(Mesh mesh, float[] r, float H, float wall = 0.07f, float bottom = 0.1f)
        {
            V.Clear(); N.Clear(); UV.Clear(); T.Clear();
            int n = r.Length;
            int cols = Segments + 1;
            float dy = H / (n - 1);
            bottom = Mathf.Min(bottom, H * 0.4f);

            // --- Tashqi devor ---
            int outerStart = V.Count;
            for (int i = 0; i < n; i++)
            {
                float y = i * dy;
                float rp = r[Mathf.Min(i + 1, n - 1)], rm = r[Mathf.Max(i - 1, 0)];
                float span = (Mathf.Min(i + 1, n - 1) - Mathf.Max(i - 1, 0)) * dy;
                float slope = (rp - rm) / Mathf.Max(span, 1e-4f);
                for (int j = 0; j < cols; j++)
                {
                    float a = j / (float)Segments * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    V.Add(new Vector3(r[i] * c, y, r[i] * s));
                    N.Add(new Vector3(c, -slope, s).normalized);
                    UV.Add(new Vector2(j / (float)Segments, y / H * 0.92f));
                }
            }
            for (int i = 0; i < n - 1; i++) Strip(outerStart + i * cols, outerStart + (i + 1) * cols, cols, false);

            // --- Ichki devor (pastdan yuqoriga) ---
            int innerStart = V.Count;
            int m = Mathf.Max(6, n / 2);
            float[] ri = new float[m];
            float[] yi = new float[m];
            for (int k = 0; k < m; k++)
            {
                yi[k] = Mathf.Lerp(bottom, H, k / (float)(m - 1));
                ri[k] = Mathf.Max(Sample(r, H, yi[k]) - wall, 0.025f);
            }
            for (int k = 0; k < m; k++)
            {
                float rp = ri[Mathf.Min(k + 1, m - 1)], rm = ri[Mathf.Max(k - 1, 0)];
                float span = yi[Mathf.Min(k + 1, m - 1)] - yi[Mathf.Max(k - 1, 0)];
                float slope = (rp - rm) / Mathf.Max(span, 1e-4f);
                for (int j = 0; j < cols; j++)
                {
                    float a = j / (float)Segments * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    V.Add(new Vector3(ri[k] * c, yi[k], ri[k] * s));
                    N.Add(new Vector3(-c, slope, -s).normalized);
                    UV.Add(new Vector2(j / (float)Segments, 0.95f + 0.04f * k / (m - 1)));
                }
            }
            for (int k = 0; k < m - 1; k++) Strip(innerStart + k * cols, innerStart + (k + 1) * cols, cols, true);

            // --- Lab (rim): tashqi yuqori -> ichki yuqori, normal yuqoriga ---
            int rimOuter = V.Count;
            float rTop = r[n - 1];
            for (int j = 0; j < cols; j++)
            {
                float a = j / (float)Segments * Mathf.PI * 2f;
                V.Add(new Vector3(rTop * Mathf.Cos(a), H, rTop * Mathf.Sin(a)));
                N.Add(Vector3.up);
                UV.Add(new Vector2(j / (float)Segments, 0.93f));
            }
            int rimInner = V.Count;
            for (int j = 0; j < cols; j++)
            {
                float a = j / (float)Segments * Mathf.PI * 2f;
                V.Add(new Vector3(ri[m - 1] * Mathf.Cos(a), H, ri[m - 1] * Mathf.Sin(a)));
                N.Add(Vector3.up);
                UV.Add(new Vector2(j / (float)Segments, 0.94f));
            }
            Strip(rimOuter, rimInner, cols, false);

            // --- Ichki tub (yuqoriga qaragan) ---
            int ring = V.Count;
            for (int j = 0; j < cols; j++)
            {
                float a = j / (float)Segments * Mathf.PI * 2f;
                V.Add(new Vector3(ri[0] * Mathf.Cos(a), bottom, ri[0] * Mathf.Sin(a)));
                N.Add(Vector3.up);
                UV.Add(new Vector2(j / (float)Segments, 0.96f));
            }
            int center = V.Count;
            V.Add(new Vector3(0, bottom, 0)); N.Add(Vector3.up); UV.Add(new Vector2(0.5f, 0.97f));
            for (int j = 0; j < Segments; j++) { T.Add(center); T.Add(ring + j + 1); T.Add(ring + j); }

            // --- Tashqi tub (pastga qaragan) ---
            int ringB = V.Count;
            for (int j = 0; j < cols; j++)
            {
                float a = j / (float)Segments * Mathf.PI * 2f;
                V.Add(new Vector3(r[0] * Mathf.Cos(a), 0, r[0] * Mathf.Sin(a)));
                N.Add(Vector3.down);
                UV.Add(new Vector2(j / (float)Segments, 0.0f));
            }
            int centerB = V.Count;
            V.Add(Vector3.zero); N.Add(Vector3.down); UV.Add(new Vector2(0.5f, 0f));
            for (int j = 0; j < Segments; j++) { T.Add(centerB); T.Add(ringB + j); T.Add(ringB + j + 1); }

            mesh.Clear();
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetUVs(0, UV);
            mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();
        }

        static void Strip(int r0, int r1, int cols, bool flip)
        {
            for (int j = 0; j < cols - 1; j++)
            {
                int a = r0 + j, b = r0 + j + 1, c = r1 + j, d = r1 + j + 1;
                if (!flip)
                {
                    T.Add(a); T.Add(c); T.Add(d);
                    T.Add(a); T.Add(d); T.Add(b);
                }
                else
                {
                    T.Add(a); T.Add(d); T.Add(c);
                    T.Add(a); T.Add(b); T.Add(d);
                }
            }
        }

        // ---------- Profil yordamchilari ----------

        public static float Volume(float[] r, float H)
        {
            float s = 0;
            for (int i = 0; i < r.Length; i++) s += r[i] * r[i];
            return Mathf.PI * H * s / r.Length;
        }

        /// <summary>0..1 o'xshashlik: ikki siluet orasidagi o'rtacha farq.</summary>
        public static float Similarity(float[] a, float Ha, float[] b, float Hb)
        {
            float maxH = Mathf.Max(Ha, Hb);
            const int S = 64;
            float err = 0;
            for (int s = 0; s < S; s++)
            {
                float y = (s + 0.5f) / S * maxH;
                float ra = y <= Ha ? Sample(a, Ha, y) : 0f;
                float rb = y <= Hb ? Sample(b, Hb, y) : 0f;
                err += Mathf.Abs(ra - rb);
            }
            err /= S;
            return Mathf.Clamp01(1f - err / 0.45f);
        }
    }
}
