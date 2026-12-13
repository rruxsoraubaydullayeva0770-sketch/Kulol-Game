using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kulolchilik
{
    /// <summary>
    /// UI yordamchilari: protsedural spritelar (yumaloq burchak, doira, yulduz) va
    /// tugma/matn/panel yaratish funksiyalari.
    /// </summary>
    public static class KulolUI
    {
        public static readonly Color Terracotta = Hex("C8643B");
        public static readonly Color Lapis = Hex("1F4E9E");
        public static readonly Color Turquoise = Hex("2BA39A");
        public static readonly Color Cream = Hex("F6E9D2");
        public static readonly Color DarkBrown = Hex("3B2518");
        public static readonly Color Gold = Hex("E2A93B");
        public static readonly Color Leaf = Hex("5E8C3A");

        static Sprite _rounded, _circle, _star, _ring;
        static Font _font;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Sprite Rounded
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int s = 64; const float rad = 28f;
                var tex = NewTex(s, s);
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, rad, s - rad);
                    float cy = Mathf.Clamp(y + 0.5f, rad, s - rad);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(rad - d + 0.5f);
                    px[y * s + x] = new Color(1, 1, 1, a);
                }
                tex.SetPixels32(px); tex.Apply();
                _rounded = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(30, 30, 30, 30));
                return _rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                _circle = MakeRadial(128, (d) => Mathf.Clamp01(62f - d + 0.5f));
                return _circle;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (_ring != null) return _ring;
                _ring = MakeRadial(128, (d) => Mathf.Clamp01(62f - d + 0.5f) * Mathf.Clamp01(d - 50f + 0.5f));
                return _ring;
            }
        }

        public static Sprite Star
        {
            get
            {
                if (_star != null) return _star;
                const int s = 128;
                var tex = NewTex(s, s);
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float ang = Mathf.PI / 2f + i * Mathf.PI / 5f;
                    float r = (i % 2 == 0) ? 60f : 25f;
                    pts[i] = new Vector2(64 + Mathf.Cos(ang) * r, 64 + Mathf.Sin(ang) * r);
                }
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // 4x supersampling for soft edges
                    int hit = 0;
                    for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                        if (InPoly(new Vector2(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f), pts)) hit++;
                    px[y * s + x] = new Color(1, 1, 1, hit / 4f);
                }
                tex.SetPixels32(px); tex.Apply();
                _star = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return _star;
            }
        }

        static Sprite MakeRadial(int s, Func<float, float> alpha)
        {
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f));
                px[y * s + x] = new Color(1, 1, 1, alpha(d));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        static bool InPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                    inside = !inside;
            }
            return inside;
        }

        // ---------- Element yaratish ----------

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Anchor(this RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt)
        {
            return rt.Anchor(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void AddShadow(Graphic g, float dist = 6f, float alpha = 0.35f)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, alpha);
            sh.effectDistance = new Vector2(0, -dist);
        }

        public static Button Btn(string name, Transform parent, string text, Color bg, Color fg, int fontSize,
            Action onClick, Sprite sprite = null)
        {
            var img = Img(name, parent, sprite ?? Rounded, bg, true);
            AddShadow(img);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 1f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            b.targetGraphic = img;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<ButtonPop>();
            if (!string.IsNullOrEmpty(text))
            {
                var t = Label("Text", img.transform, text, fontSize, fg);
                t.rectTransform.Stretch();
            }
            return b;
        }
    }

    /// <summary>Tugmani bosganda yengil "sakrash" animatsiyasi.</summary>
    public class ButtonPop : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler,
        UnityEngine.EventSystems.IPointerUpHandler
    {
        float target = 1f;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { target = 0.92f; }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { target = 1f; }
        void OnDisable() { target = 1f; transform.localScale = Vector3.one; }
        void Update()
        {
            float s = Mathf.Lerp(transform.localScale.x, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
