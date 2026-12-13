using UnityEngine;

namespace Kulolchilik
{
    /// <summary>Hech qanday audio fayl kerak emas: barcha tovushlar kod orqali yaratiladi.</summary>
    public class GameAudio : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource hum, squish, fx;
        AudioClip click, water, success, fire, coin, fail;

        public float WheelSpeed01 { get; set; }
        public float Squish01 { get; set; }

        void Awake()
        {
            hum = gameObject.AddComponent<AudioSource>();
            hum.clip = Make("hum", 2f, HumSample); hum.loop = true; hum.volume = 0f; hum.Play();
            squish = gameObject.AddComponent<AudioSource>();
            squish.clip = Make("squish", 1f, SquishSample); squish.loop = true; squish.volume = 0f; squish.Play();
            fx = gameObject.AddComponent<AudioSource>();

            click = Make("click", 0.07f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 880f) * Mathf.Exp(-t * 60f) * 0.5f);
            water = Make("water", 0.9f, WaterSample);
            fire = Make("fire", 2.8f, FireSample);
            success = Make("success", 1.1f, SuccessSample);
            coin = Make("coin", 0.35f, (t, i) =>
            {
                float f = t < 0.08f ? 988f : 1319f;
                return Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * f)) * 0.12f * Mathf.Exp(-t * 9f);
            });
            fail = Make("fail", 0.6f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * (330f - t * 200f)) * 0.3f * Mathf.Exp(-t * 4f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            hum.volume = Mathf.MoveTowards(hum.volume, WheelSpeed01 * 0.22f, dt);
            hum.pitch = 0.7f + WheelSpeed01 * 0.5f;
            squish.volume = Mathf.MoveTowards(squish.volume, Squish01 * 0.35f, dt * 3f);
        }

        public void Click() => fx.PlayOneShot(click);
        public void Water() => fx.PlayOneShot(water);
        public void Fire() => fx.PlayOneShot(fire, 0.8f);
        public void Success() => fx.PlayOneShot(success);
        public void Coin() => fx.PlayOneShot(coin);
        public void Fail() => fx.PlayOneShot(fail);

        delegate float SampleFn(float t, int i);

        static AudioClip Make(string name, float seconds, SampleFn fn)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)Rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static uint seed = 12345;
        static float Noise()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
        }

        static float brown;
        static float HumSample(float t, int i)
        {
            brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f) * 0.995f;
            return Mathf.Sin(t * 2f * Mathf.PI * 55f) * 0.35f + Mathf.Sin(t * 2f * Mathf.PI * 110f) * 0.15f + brown * 0.25f;
        }

        static float sq;
        static float SquishSample(float t, int i)
        {
            sq = Mathf.Lerp(sq, Noise(), 0.08f);
            float am = 0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 6f);
            return sq * am * 1.4f;
        }

        static float WaterSample(float t, int i)
        {
            float env = Mathf.Clamp01(t * 20f) * Mathf.Exp(-t * 3.5f);
            float bubble = Mathf.Sin(t * 2f * Mathf.PI * (600f + 400f * Mathf.Sin(t * 37f))) * 0.15f;
            return (Noise() * 0.35f + bubble) * env;
        }

        static float FireSample(float t, int i)
        {
            float env = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((2.8f - t) * 2f);
            float crackle = (Noise() > 0.995f) ? Noise() * 0.9f : 0f;
            brown = Mathf.Clamp(brown + Noise() * 0.03f, -1f, 1f) * 0.99f;
            return (brown * 0.4f + crackle) * env;
        }

        static float SuccessSample(float t, int i)
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float s = 0;
            for (int k = 0; k < 4; k++)
            {
                float st = t - k * 0.12f;
                if (st < 0) continue;
                s += Mathf.Sin(st * 2f * Mathf.PI * notes[k]) * Mathf.Exp(-st * 4f) * 0.22f;
                s += Mathf.Sin(st * 2f * Mathf.PI * notes[k] * 2f) * Mathf.Exp(-st * 6f) * 0.06f;
            }
            return s;
        }
    }
}
