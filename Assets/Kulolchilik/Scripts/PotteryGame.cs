using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Kulolchilik
{
    /// <summary>
    /// "Kulol Usta" — kulolchilik mobil o'yini.
    /// Butun sahna (charx, xona, yorug'lik, UI) shu skript tomonidan kod orqali quriladi.
    /// Bosqichlar: Menyu -> Shakl berish -> Xumdonda pishirish -> Sir bilan bezash -> Natija.
    /// </summary>
    public class PotteryGame : MonoBehaviour
    {
        [Header("Materiallar (Kulolchilik > Sahnani yaratish avtomatik to'ldiradi)")]
        public Material litTemplate;
        public Material unlitTemplate;

        enum Phase { Menu, Shaping, Firing, Painting, Result }
        Phase phase = Phase.Menu;

        // ---------- Sahna ----------
        Camera cam;
        Vector3 camPosTarget, camLookTarget, camLook;
        float camFovTarget = 50f;
        Transform potTr, wheelHead;
        Mesh potMesh;
        Material potMat;
        Light kilnLight;
        LineRenderer ghost;
        Transform finger;
        ParticleSystem clayPS, waterPS, sparkPS;
        GameAudio sfx;
        const float BaseY = 0.62f;

        // ---------- Holat ----------
        float[] prof, target;
        float H, V0, targetH;
        int level;
        float wheelSpeed, wheelTarget, wheelAngle;
        float wet = 1f;
        int tool;                 // 0 = Qo'l, 1 = Silliqlash
        bool dragging, dragValid;
        float similarity;
        float clayEmitAcc;
        Texture2D clayTex, glazeTex;
        int baseIdx, accentIdx = 1, patternIdx = 2;
        bool meshDirty;

        static readonly Color ClayWet = KulolUI.Hex("7E5038");
        static readonly Color ClayFired = KulolUI.Hex("C47548");

        static readonly string[] GlazeNames = { "Oq", "Lojuvard", "Firuza", "Terakota", "Yashil", "Sariq" };
        static readonly Color[] Glazes =
        {
            KulolUI.Hex("F3EEE3"), KulolUI.Hex("1F4E9E"), KulolUI.Hex("2BA39A"),
            KulolUI.Hex("B9582F"), KulolUI.Hex("4E7D3A"), KulolUI.Hex("E2A93B")
        };

        // ---------- Saqlash ----------
        int Coins { get => PlayerPrefs.GetInt("kulol_coins", 0); set => PlayerPrefs.SetInt("kulol_coins", value); }
        int Unlocked { get => PlayerPrefs.GetInt("kulol_unlocked", 0); set => PlayerPrefs.SetInt("kulol_unlocked", value); }
        int BestStars(int i) => PlayerPrefs.GetInt("kulol_best_" + i, 0);

        // ---------- UI ----------
        RectTransform safeRoot, menuPanel, hudPanel, toolsPanel, paintPanel, firePanel, resultPanel;
        Text levelText, targetText, simText, hintText, fireText, resultTitle, resultSim, resultCoins, menuInfo;
        readonly List<Text> coinTexts = new List<Text>();
        Image simFill, wetFill, fireFill;
        readonly Image[] toolRings = new Image[2];
        readonly Image[] resultStars = new Image[3];
        readonly List<Image> baseRings = new List<Image>(), accentRings = new List<Image>(), patternBtns = new List<Image>();
        readonly List<RectTransform> levelButtons = new List<RectTransform>();
        Button nextButton;
        Rect lastSafe;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        // =====================================================================
        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            EnsureMaterials();
            BuildWorld();
            BuildUI();
            sfx = gameObject.AddComponent<GameAudio>();
            EnterMenu();
        }

        void EnsureMaterials()
        {
            if (litTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                litTemplate = new Material(sh);
            }
            if (unlitTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                unlitTemplate = new Material(sh);
            }
        }

        Material Lit(Color c, float smooth = 0.2f, Texture tex = null, Vector2? tiling = null)
        {
            var m = new Material(litTemplate);
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
                if (tiling.HasValue) { m.SetTextureScale("_BaseMap", tiling.Value); m.mainTextureScale = tiling.Value; }
            }
            return m;
        }

        Material Unlit(Color c)
        {
            var m = new Material(unlitTemplate);
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        // =====================================================================
        //  DUNYO (xona, charx, yorug'lik)
        // =====================================================================
        void BuildWorld()
        {
            // Kamera
            cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            else if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = KulolUI.Hex("2A1A12");
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            camPosTarget = cam.transform.position = new Vector3(0, 2.35f, -4.7f);
            camLook = camLookTarget = new Vector3(0, 1.25f, 0);
            cam.transform.LookAt(camLook);

            // Eski sahnadagi yorug'liklarni o'chirib, o'zimiznikini qo'yamiz
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var l in root.GetComponentsInChildren<Light>()) l.gameObject.SetActive(false);

            var key = new GameObject("Quyosh nuri").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = KulolUI.Hex("FFE2B8");
            key.intensity = 1.25f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.75f;
            key.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            var fill = new GameObject("Yumshoq yorug'lik").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = KulolUI.Hex("9FC4FF");
            fill.intensity = 1.2f;
            fill.range = 8f;
            fill.transform.position = new Vector3(-2.5f, 2.8f, -2.5f);

            kilnLight = new GameObject("Xumdon olovi").AddComponent<Light>();
            kilnLight.type = LightType.Point;
            kilnLight.color = KulolUI.Hex("FF7A2A");
            kilnLight.intensity = 0f;
            kilnLight.range = 5f;
            kilnLight.transform.position = new Vector3(0.4f, 1.4f, -1.6f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = KulolUI.Hex("8C7A68");
            RenderSettings.ambientEquatorColor = KulolUI.Hex("5E4636");
            RenderSettings.ambientGroundColor = KulolUI.Hex("2E2019");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = KulolUI.Hex("2A1A12");
            RenderSettings.fogStartDistance = 11f;
            RenderSettings.fogEndDistance = 26f;

            var world = new GameObject("Ustaxona").transform;

            // Devor va pol
            var wallTex = PotTextures.Wall();
            Prim(PrimitiveType.Quad, "Devor", world, new Vector3(0, 3, 2.4f), Vector3.zero, new Vector3(14, 9, 1),
                Lit(Color.white, 0.05f, wallTex, new Vector2(3, 2)));
            var tile = PotTextures.Tile();
            Prim(PrimitiveType.Quad, "Koshin hoshiya", world, new Vector3(0, 0.55f, 2.38f), Vector3.zero, new Vector3(14, 0.7f, 1),
                Lit(Color.white, 0.55f, tile, new Vector2(20, 1)));
            Prim(PrimitiveType.Quad, "Koshin hoshiya 2", world, new Vector3(0, 4.15f, 2.38f), Vector3.zero, new Vector3(14, 0.35f, 1),
                Lit(Color.white, 0.55f, tile, new Vector2(40, 1)));
            var wood = PotTextures.Wood();
            Prim(PrimitiveType.Quad, "Pol", world, new Vector3(0, 0, 0), new Vector3(90, 0, 0), new Vector3(14, 10, 1),
                Lit(KulolUI.Hex("B08A66"), 0.15f, wood, new Vector2(4, 3)));

            // Ravoq (arka) — devordagi chuqur toq
            var arch = Prim(PrimitiveType.Cube, "Toqcha", world, new Vector3(0, 2.6f, 2.36f), Vector3.zero, new Vector3(2.0f, 3.2f, 0.02f),
                Lit(KulolUI.Hex("C9AE86"), 0.05f, wallTex, new Vector2(1, 1)));
            arch.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Javonlar va bezak sopollar
            var shelfMat = Lit(Color.white, 0.2f, wood, new Vector2(2, 0.3f));
            Prim(PrimitiveType.Cube, "Javon chap", world, new Vector3(-1.5f, 2.75f, 2.1f), Vector3.zero, new Vector3(1.0f, 0.07f, 0.55f), shelfMat);
            Prim(PrimitiveType.Cube, "Javon o'ng", world, new Vector3(1.5f, 2.2f, 2.1f), Vector3.zero, new Vector3(1.0f, 0.07f, 0.55f), shelfMat);
            DecorPot(world, 4, new Vector3(-1.72f, 2.785f, 2.1f), 0.26f, 1, 0, 2);
            DecorPot(world, 0, new Vector3(-1.25f, 2.785f, 2.1f), 0.3f, 2, 0, 4);
            DecorPot(world, 2, new Vector3(1.25f, 2.235f, 2.1f), 0.3f, 0, 1, 2);
            DecorPot(world, 3, new Vector3(1.72f, 2.235f, 2.1f), 0.24f, 3, 0, 3);
            DecorPot(world, 1, new Vector3(-1.65f, 0f, 1.2f), 0.45f, 1, 5, 1);
            DecorPot(world, 3, new Vector3(1.7f, 0f, 1.0f), 0.5f, 3, 1, 0);

            // Charx (kulolchilik g'ildiragi)
            var dark = Lit(KulolUI.Hex("4A2F20"), 0.25f, wood, new Vector2(2, 1));
            Prim(PrimitiveType.Cylinder, "Charx tanasi", world, new Vector3(0, 0.25f, 0), Vector3.zero, new Vector3(1.6f, 0.25f, 1.6f), dark);
            Prim(PrimitiveType.Cylinder, "Chayqatgich", world, new Vector3(0, 0.5f, 0), Vector3.zero, new Vector3(2.5f, 0.05f, 2.5f),
                Lit(KulolUI.Hex("6B4A36"), 0.35f));
            Prim(PrimitiveType.Cylinder, "Chayqatgich ichi", world, new Vector3(0, 0.505f, 0), Vector3.zero, new Vector3(2.3f, 0.05f, 2.3f),
                Lit(KulolUI.Hex("5A3B2A"), 0.6f));
            wheelHead = Prim(PrimitiveType.Cylinder, "Charx boshi", world, new Vector3(0, BaseY - 0.03f, 0), Vector3.zero,
                new Vector3(1.75f, 0.03f, 1.75f), Lit(KulolUI.Hex("9A9187"), 0.45f, wood, new Vector2(1, 1))).transform;

            // Loy
            var pot = new GameObject("Loy");
            potTr = pot.transform;
            potTr.position = new Vector3(0, BaseY, 0);
            potMesh = new Mesh { name = "LoyMesh" };
            potMesh.MarkDynamic();
            pot.AddComponent<MeshFilter>().sharedMesh = potMesh;
            var mr = pot.AddComponent<MeshRenderer>();
            clayTex = PotTextures.Clay(ClayWet);
            potMat = Lit(Color.white, 0.5f, clayTex);
            mr.sharedMaterial = potMat;
            mr.shadowCastingMode = ShadowCastingMode.On;

            // Maqsad siluet chizig'i
            var g = new GameObject("Maqsad chizig'i");
            ghost = g.AddComponent<LineRenderer>();
            ghost.useWorldSpace = true;
            ghost.widthMultiplier = 0.016f;
            ghost.numCapVertices = 4;
            ghost.numCornerVertices = 2;
            ghost.sharedMaterial = Unlit(KulolUI.Hex("FFE7A8"));
            ghost.shadowCastingMode = ShadowCastingMode.Off;
            ghost.receiveShadows = false;

            // Barmoq belgisi
            finger = Prim(PrimitiveType.Sphere, "Barmoq", null, Vector3.zero, Vector3.zero, Vector3.one * 0.06f,
                Unlit(new Color(1f, 1f, 1f))).transform;
            finger.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            finger.gameObject.SetActive(false);

            // Zarrachalar
            clayPS = MakePS("Loy sachrashi", Lit(KulolUI.Hex("8A5A3E"), 0.7f), 0.035f, 0.6f, 1.6f, 0.6f);
            waterPS = MakePS("Suv tomchilari", Lit(KulolUI.Hex("7FC4E8"), 0.95f), 0.03f, 0.3f, 1.2f, 1.2f);
            sparkPS = MakePS("Uchqunlar", Unlit(KulolUI.Hex("FFB347")), 0.025f, 1.2f, -0.25f, 1.4f);
        }

        GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        void DecorPot(Transform parent, int shapeIdx, Vector3 pos, float scale, int glaze, int accent, int pattern)
        {
            var s = PotShapes.All[shapeIdx];
            var r = PotShapes.Profile(s);
            var go = new GameObject("Bezak " + s.Name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * scale;
            go.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            var mesh = new Mesh();
            PotMesh.Build(mesh, r, s.Height);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            float avgR = 0; foreach (var x in r) avgR += x; avgR /= r.Length;
            var tex = PotTextures.Glaze(Glazes[glaze], Glazes[accent], pattern, 2f * Mathf.PI * avgR / s.Height);
            go.AddComponent<MeshRenderer>().sharedMaterial = Lit(Color.white, 0.8f, tex);
        }

        ParticleSystem MakePS(string name, Material m, float size, float speed, float gravity, float life)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes;
            col.SetPlane(0, wheelHead); col.dampen = 0.6f; col.bounce = 0.2f; col.lifetimeLoss = 0.3f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Mesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pr.mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            pr.sharedMaterial = m;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // =====================================================================
        //  UI
        // =====================================================================
        void BuildUI()
        {
            if (EventSystem.current == null && !HasEventSystem())
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var cgo = new GameObject("UI", typeof(RectTransform));
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();

            safeRoot = KulolUI.Node("SafeArea", cgo.transform).Stretch();
            ApplySafeArea();

            BuildMenu();
            BuildHud();
            BuildTools();
            BuildPaint();
            BuildFire();
            BuildResult();
        }

        static bool HasEventSystem()
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.GetComponentInChildren<EventSystem>(true) != null) return true;
            return false;
        }

        void ApplySafeArea()
        {
            var sa = Screen.safeArea;
            if (sa == lastSafe || Screen.width == 0) return;
            lastSafe = sa;
            safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        }

        Text CoinPill(Transform parent, Vector2 anchor, Vector2 pos)
        {
            var pill = KulolUI.Img("Tanga", parent, KulolUI.Rounded, new Color(0, 0, 0, 0.45f));
            pill.rectTransform.Place(anchor, pos, new Vector2(250, 84));
            var icon = KulolUI.Img("Belgi", pill.transform, KulolUI.Circle, KulolUI.Gold);
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(56, 56));
            var inner = KulolUI.Img("Ichi", icon.transform, KulolUI.Ring, KulolUI.Hex("B07A1E"));
            inner.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38, 38));
            var t = KulolUI.Label("Son", pill.transform, "0", 44, KulolUI.Cream, TextAnchor.MiddleLeft);
            t.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(88, 0), new Vector2(-10, 0));
            coinTexts.Add(t);
            return t;
        }

        void BuildMenu()
        {
            menuPanel = KulolUI.Node("Menyu", safeRoot).Stretch();

            var top = KulolUI.Img("Sarlavha foni", menuPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.82f));
            top.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -470), new Vector2(-40, -120));
            var tileStrip = KulolUI.Img("Naqsh", top.transform, TileSprite(), Color.white);
            tileStrip.type = Image.Type.Tiled;
            tileStrip.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(30, 24), new Vector2(-30, 74));
            var title = KulolUI.Label("Sarlavha", top.transform, "KULOL USTA", 118, KulolUI.Gold);
            title.rectTransform.Anchor(new Vector2(0, 0.45f), new Vector2(1, 1), Vector2.zero, new Vector2(0, -20));
            KulolUI.AddShadow(title, 7, 0.6f);
            var sub = KulolUI.Label("Izoh", top.transform, "Sopol yasash san'ati", 46, KulolUI.Cream, TextAnchor.MiddleCenter, FontStyle.Italic);
            sub.rectTransform.Anchor(new Vector2(0, 0.2f), new Vector2(1, 0.48f), Vector2.zero, Vector2.zero);

            CoinPill(menuPanel, new Vector2(1, 1), new Vector2(-170, -60));

            var bottom = KulolUI.Img("Pastki fon", menuPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.82f), true);
            bottom.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 40), new Vector2(-40, 640));

            menuInfo = KulolUI.Label("Info", bottom.transform, "", 40, KulolUI.Cream);
            menuInfo.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -90), new Vector2(0, -20));

            // Darajalar tanlovi
            var row = KulolUI.Node("Darajalar", bottom.transform);
            row.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -310), new Vector2(-30, -100));
            for (int i = 0; i < PotShapes.All.Length; i++)
            {
                int idx = i;
                var b = KulolUI.Btn("Daraja " + i, row, "", KulolUI.Cream, KulolUI.DarkBrown, 30, () => StartLevel(idx));
                var rt = (RectTransform)b.transform;
                float x = (i + 0.5f) / PotShapes.All.Length;
                rt.Place(new Vector2(x, 0.5f), Vector2.zero, new Vector2(176, 196));
                var num = KulolUI.Label("Raqam", rt, (i + 1).ToString(), 56, KulolUI.Terracotta);
                num.rectTransform.Anchor(new Vector2(0, 0.5f), new Vector2(1, 1), Vector2.zero, new Vector2(0, -6));
                var nm = KulolUI.Label("Nomi", rt, PotShapes.All[i].Name, 28, KulolUI.DarkBrown);
                nm.rectTransform.Anchor(new Vector2(0, 0.24f), new Vector2(1, 0.52f), Vector2.zero, Vector2.zero);
                for (int s = 0; s < 3; s++)
                {
                    var st = KulolUI.Img("Yulduz" + s, rt, KulolUI.Star, Color.white);
                    st.rectTransform.Place(new Vector2(0.5f, 0.13f), new Vector2((s - 1) * 42, 0), new Vector2(40, 40));
                }
                var lockImg = KulolUI.Img("Qulf", rt, KulolUI.Rounded, new Color(0.1f, 0.06f, 0.04f, 0.7f));
                lockImg.rectTransform.Stretch();
                levelButtons.Add(rt);
            }

            var play = KulolUI.Btn("O'ynash", bottom.transform, "O'YNASH", KulolUI.Terracotta, Color.white, 72,
                () => { sfx.Click(); StartLevel(Mathf.Min(Unlocked, PotShapes.All.Length - 1)); });
            ((RectTransform)play.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(620, 180));
        }

        Sprite _tileSprite;
        Sprite TileSprite()
        {
            if (_tileSprite == null)
            {
                var t = PotTextures.Tile();
                _tileSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect);
            }
            return _tileSprite;
        }

        void BuildHud()
        {
            hudPanel = KulolUI.Node("HUD", safeRoot).Stretch();

            var bar = KulolUI.Img("Yuqori panel", hudPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.86f), true);
            bar.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -224), new Vector2(-24, -24));
            levelText = KulolUI.Label("Daraja", bar.transform, "", 34, KulolUI.Gold, TextAnchor.UpperLeft);
            levelText.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(40, 0), new Vector2(-300, -28));
            targetText = KulolUI.Label("Maqsad", bar.transform, "", 58, KulolUI.Cream, TextAnchor.LowerLeft);
            targetText.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(40, 30), new Vector2(-300, 0));
            CoinPill(bar.transform, new Vector2(1, 0.5f), new Vector2(-160, 0));

            // O'xshashlik qatori
            var row = KulolUI.Node("Qator", hudPanel);
            row.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -360), new Vector2(-24, -244));
            var menuB = KulolUI.Btn("Menyu", row, "Menyu", KulolUI.DarkBrown, KulolUI.Cream, 34, () => { sfx.Click(); EnterMenu(); });
            ((RectTransform)menuB.transform).Anchor(new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(170, 0));
            var again = KulolUI.Btn("Qayta", row, "Qayta", KulolUI.DarkBrown, KulolUI.Cream, 34, () => { sfx.Click(); StartLevel(level); });
            ((RectTransform)again.transform).Anchor(new Vector2(1, 0), new Vector2(1, 1), new Vector2(-170, 0), Vector2.zero);

            var simBg = KulolUI.Img("O'xshashlik", row, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.86f), true);
            simBg.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(190, 0), new Vector2(-190, 0));
            var track = KulolUI.Img("Iz", simBg.transform, KulolUI.Rounded, new Color(1, 1, 1, 0.12f));
            track.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 18), new Vector2(-24, 46));
            simFill = KulolUI.Img("To'lish", track.transform, KulolUI.Rounded, KulolUI.Turquoise);
            simFill.rectTransform.Anchor(Vector2.zero, new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            simText = KulolUI.Label("Foiz", simBg.transform, "", 34, KulolUI.Cream);
            simText.rectTransform.Anchor(new Vector2(0, 0.42f), Vector2.one, Vector2.zero, Vector2.zero);

            // Namlik o'lchagichi (o'ng tomonda)
            var wetBg = KulolUI.Img("Namlik", hudPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.75f));
            wetBg.rectTransform.Place(new Vector2(1, 0.55f), new Vector2(-62, 0), new Vector2(70, 440));
            var wetTrack = KulolUI.Img("Iz", wetBg.transform, KulolUI.Rounded, new Color(1, 1, 1, 0.1f));
            wetTrack.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -14));
            wetFill = KulolUI.Img("Suv", wetTrack.transform, KulolUI.Rounded, KulolUI.Hex("5DB7E8"));
            wetFill.rectTransform.Anchor(Vector2.zero, new Vector2(1, 1), Vector2.zero, Vector2.zero);
            var wl = KulolUI.Label("Yozuv", wetBg.transform, "Namlik", 26, KulolUI.Cream);
            wl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 30), new Vector2(160, 40));
            KulolUI.AddShadow(wl, 3, 0.8f);

            hintText = KulolUI.Label("Maslahat", hudPanel, "", 36, KulolUI.Cream);
            hintText.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 390), new Vector2(-60, 500));
            KulolUI.AddShadow(hintText, 4, 0.9f);
        }

        void BuildTools()
        {
            toolsPanel = KulolUI.Node("Asboblar", safeRoot).Stretch();
            var bg = KulolUI.Img("Fon", toolsPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.9f), true);
            bg.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 24), new Vector2(-24, 364));

            string[] names = { "Qo'l", "Silliqlash", "Suv" };
            Color[] cols = { KulolUI.Terracotta, KulolUI.Hex("8C6A4F"), KulolUI.Hex("3C8DC4") };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = KulolUI.Btn(names[i], bg.transform, "", cols[i], Color.white, 30, () => OnTool(idx), KulolUI.Circle);
                var rt = (RectTransform)b.transform;
                rt.Place(new Vector2(0, 0.5f), new Vector2(130 + i * 215, 18), new Vector2(180, 180));
                DrawToolIcon(i, rt);
                var lbl = KulolUI.Label("Nomi", bg.transform, names[i], 30, KulolUI.Cream);
                lbl.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(130 + i * 215, -110), new Vector2(210, 44));
                if (i < 2)
                {
                    var ring = KulolUI.Img("Tanlov", rt, KulolUI.Ring, KulolUI.Gold);
                    ring.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(214, 214));
                    toolRings[i] = ring;
                }
            }

            var done = KulolUI.Btn("Tayyor", bg.transform, "TAYYOR", KulolUI.Turquoise, Color.white, 54, OnDoneShaping);
            ((RectTransform)done.transform).Place(new Vector2(1, 0.5f), new Vector2(-170, 0), new Vector2(280, 170));
        }

        void DrawToolIcon(int i, RectTransform parent)
        {
            if (i == 0)
            {
                // kaft: 4 barmoq + kaft
                var palm = KulolUI.Img("Kaft", parent, KulolUI.Rounded, KulolUI.Cream);
                palm.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(76, 62));
                for (int f = 0; f < 4; f++)
                {
                    var fi = KulolUI.Img("Barmoq", parent, KulolUI.Rounded, KulolUI.Cream);
                    fi.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-27 + f * 18, 26 + (f == 1 || f == 2 ? 6 : 0)), new Vector2(16, 52));
                }
            }
            else if (i == 1)
            {
                // gubka / silliq to'lqin
                var sp = KulolUI.Img("Gubka", parent, KulolUI.Rounded, KulolUI.Hex("F2D27A"));
                sp.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 64));
                for (int d = 0; d < 5; d++)
                {
                    var hole = KulolUI.Img("Teshik", sp.transform, KulolUI.Circle, KulolUI.Hex("C9A24C"));
                    hole.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-30 + d * 15, (d % 2 == 0) ? 10 : -10), new Vector2(12, 12));
                }
            }
            else
            {
                // tomchi
                var drop = KulolUI.Img("Tomchi", parent, KulolUI.Circle, Color.white);
                drop.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(70, 70));
                var tip = KulolUI.Img("Uchi", parent, KulolUI.Rounded, Color.white);
                tip.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(44, 44));
                tip.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            }
        }

        void BuildPaint()
        {
            paintPanel = KulolUI.Node("Bezash", safeRoot).Stretch();
            var bg = KulolUI.Img("Fon", paintPanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.92f), true);
            bg.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 24), new Vector2(-24, 860));

            var title = KulolUI.Label("Sarlavha", bg.transform, "Sir bilan bezang", 50, KulolUI.Gold);
            title.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -80), new Vector2(0, -16));

            SwatchRow(bg.transform, "Asosiy rang", -100, baseRings, i => { baseIdx = i; RefreshGlaze(); });
            SwatchRow(bg.transform, "Naqsh rangi", -275, accentRings, i => { accentIdx = i; RefreshGlaze(); });

            var pl = KulolUI.Label("Naqsh", bg.transform, "Naqsh", 32, KulolUI.Cream, TextAnchor.MiddleLeft);
            pl.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(50, -495), new Vector2(0, -455));
            for (int i = 0; i < PotTextures.PatternNames.Length; i++)
            {
                int idx = i;
                var b = KulolUI.Btn("Naqsh " + i, bg.transform, PotTextures.PatternNames[i], KulolUI.Cream, KulolUI.DarkBrown, 32,
                    () => { patternIdx = idx; RefreshGlaze(); });
                float x = (i + 0.5f) / PotTextures.PatternNames.Length;
                ((RectTransform)b.transform).Place(new Vector2(x, 1), new Vector2(0, -560), new Vector2(180, 88));
                patternBtns.Add((Image)b.targetGraphic);
            }

            var finish = KulolUI.Btn("Yakunlash", bg.transform, "YAKUNLASH", KulolUI.Turquoise, Color.white, 56, OnFinishPainting);
            ((RectTransform)finish.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(560, 140));
        }

        void SwatchRow(Transform parent, string label, float y, List<Image> rings, System.Action<int> onPick)
        {
            var l = KulolUI.Label(label, parent, label, 32, KulolUI.Cream, TextAnchor.MiddleLeft);
            l.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(50, y - 40), new Vector2(0, y));
            for (int i = 0; i < Glazes.Length; i++)
            {
                int idx = i;
                var b = KulolUI.Btn(GlazeNames[i], parent, "", Glazes[i], Color.white, 20, () => { sfx.Click(); onPick(idx); }, KulolUI.Circle);
                float x = (i + 0.5f) / Glazes.Length;
                ((RectTransform)b.transform).Place(new Vector2(x, 1), new Vector2(0, y - 100), new Vector2(104, 104));
                var ring = KulolUI.Img("Tanlov", b.transform, KulolUI.Ring, KulolUI.Gold);
                ring.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128, 128));
                rings.Add(ring);
            }
        }

        void BuildFire()
        {
            firePanel = KulolUI.Node("Pishirish", safeRoot).Stretch();
            var glow = KulolUI.Img("Olov", firePanel, null, new Color(1f, 0.42f, 0.08f, 0.18f), true);
            glow.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(-200, -200), new Vector2(200, 200));
            var card = KulolUI.Img("Karta", firePanel, KulolUI.Rounded, new Color(0.16f, 0.09f, 0.06f, 0.9f));
            card.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 260), new Vector2(860, 240));
            fireText = KulolUI.Label("Matn", card.transform, "Xumdonda pishirilmoqda...", 48, KulolUI.Gold);
            fireText.rectTransform.Anchor(new Vector2(0, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            var track = KulolUI.Img("Iz", card.transform, KulolUI.Rounded, new Color(1, 1, 1, 0.12f));
            track.rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(50, 50), new Vector2(-50, 90));
            fireFill = KulolUI.Img("To'lish", track.transform, KulolUI.Rounded, KulolUI.Hex("FF8A3A"));
            fireFill.rectTransform.Anchor(Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
        }

        void BuildResult()
        {
            resultPanel = KulolUI.Node("Natija", safeRoot).Stretch();
            var dim = KulolUI.Img("Qorong'i", resultPanel, null, new Color(0, 0, 0, 0.3f), true);
            dim.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(-200, -200), new Vector2(200, 200));

            var card = KulolUI.Img("Karta", resultPanel, KulolUI.Rounded, KulolUI.Cream, true);
            card.rectTransform.Place(new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(900, 860));
            KulolUI.AddShadow(card, 14, 0.4f);
            var band = KulolUI.Img("Naqsh", card.transform, TileSprite(), Color.white);
            band.type = Image.Type.Tiled;
            band.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -70), new Vector2(-40, -26));

            resultTitle = KulolUI.Label("Sarlavha", card.transform, "", 80, KulolUI.Terracotta);
            resultTitle.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -200), new Vector2(0, -80));

            for (int i = 0; i < 3; i++)
            {
                var back = KulolUI.Img("Yulduz foni", card.transform, KulolUI.Star, new Color(0, 0, 0, 0.12f));
                back.rectTransform.Place(new Vector2(0.5f, 1), new Vector2((i - 1) * 210, -310 - (i == 1 ? 20 : 0)), new Vector2(190, 190));
                resultStars[i] = KulolUI.Img("Yulduz", back.transform, KulolUI.Star, KulolUI.Gold);
                resultStars[i].rectTransform.Stretch();
                KulolUI.AddShadow(resultStars[i], 5, 0.25f);
            }

            resultSim = KulolUI.Label("O'xshashlik", card.transform, "", 46, KulolUI.DarkBrown);
            resultSim.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -510), new Vector2(0, -440));
            resultCoins = KulolUI.Label("Tangalar", card.transform, "", 44, KulolUI.Hex("B07A1E"));
            resultCoins.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -580), new Vector2(0, -515));

            var again = KulolUI.Btn("Qayta", card.transform, "Qayta", KulolUI.Terracotta, Color.white, 50, () => { sfx.Click(); StartLevel(level); });
            ((RectTransform)again.transform).Place(new Vector2(0.5f, 0), new Vector2(-200, 170), new Vector2(360, 140));
            nextButton = KulolUI.Btn("Keyingi", card.transform, "Keyingi", KulolUI.Turquoise, Color.white, 50,
                () => { sfx.Click(); StartLevel((level + 1) % PotShapes.All.Length); });
            ((RectTransform)nextButton.transform).Place(new Vector2(0.5f, 0), new Vector2(200, 170), new Vector2(360, 140));
            var menuB = KulolUI.Btn("Menyu", card.transform, "Menyu", KulolUI.DarkBrown, KulolUI.Cream, 38, () => { sfx.Click(); EnterMenu(); });
            ((RectTransform)menuB.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(260, 80));
        }

        // =====================================================================
        //  BOSQICHLAR
        // =====================================================================
        void ShowPanels()
        {
            menuPanel.gameObject.SetActive(phase == Phase.Menu);
            hudPanel.gameObject.SetActive(phase == Phase.Shaping);
            toolsPanel.gameObject.SetActive(phase == Phase.Shaping);
            paintPanel.gameObject.SetActive(phase == Phase.Painting);
            firePanel.gameObject.SetActive(phase == Phase.Firing);
            resultPanel.gameObject.SetActive(phase == Phase.Result);
            ghost.enabled = phase == Phase.Shaping;
            finger.gameObject.SetActive(false);
            RefreshCoins();
        }

        void RefreshCoins()
        {
            foreach (var t in coinTexts) t.text = Coins.ToString();
        }

        void EnterMenu()
        {
            phase = Phase.Menu;
            StopAllCoroutines();
            kilnLight.intensity = 0f;
            // Namoyish uchun bezatilgan ko'za
            var s = PotShapes.All[2];
            prof = PotShapes.Profile(s);
            H = s.Height;
            PotMesh.Build(potMesh, prof, H);
            baseIdx = 0; accentIdx = 1; patternIdx = 2;
            ApplyGlazeTexture();
            potMat.SetFloat("_Smoothness", 0.85f);
            wheelTarget = 0.35f;
            camPosTarget = new Vector3(0, 2.2f, -4.4f);
            camLookTarget = new Vector3(0, 1.15f, 0);
            camFovTarget = 50f;

            int unlocked = Unlocked;
            menuInfo.text = "Daraja tanlang  ·  ochilgan: " + (Mathf.Min(unlocked, PotShapes.All.Length - 1) + 1) + "/" + PotShapes.All.Length;
            for (int i = 0; i < levelButtons.Count; i++)
            {
                var rt = levelButtons[i];
                bool open = i <= unlocked;
                rt.GetComponent<Button>().interactable = open;
                rt.Find("Qulf").gameObject.SetActive(!open);
                int best = BestStars(i);
                for (int st = 0; st < 3; st++)
                    rt.Find("Yulduz" + st).GetComponent<Image>().color = st < best ? KulolUI.Gold : new Color(0, 0, 0, 0.18f);
            }
            ShowPanels();
        }

        void StartLevel(int idx)
        {
            if (idx > Unlocked) return;
            StopAllCoroutines();
            level = idx;
            var s = PotShapes.All[level];
            phase = Phase.Shaping;
            prof = PotShapes.StartProfile();
            H = PotShapes.StartHeight;
            V0 = PotMesh.Volume(prof, H);
            target = PotShapes.Profile(s);
            targetH = s.Height;
            wet = 1f;
            tool = 0;
            kilnLight.intensity = 0f;
            PotTextures.Clay(ClayWet, clayTex);
            potMat.SetTexture("_BaseMap", clayTex);
            potMat.mainTexture = clayTex;
            potMat.SetColor("_BaseColor", Color.white);
            PotMesh.Build(potMesh, prof, H);
            wheelTarget = 1f;
            // yon tomondan, uzoqdan: siluet maqsad chizig'iga aniq mos keladi
            camPosTarget = new Vector3(0, 1.75f, -7.6f);
            camLookTarget = new Vector3(0, 1.32f, 0);
            camFovTarget = 31f;

            levelText.text = (level + 1) + "-DARAJA";
            targetText.text = s.Name + " yasang";
            hintText.text = s.Hint;
            UpdateToolRings();
            ShowPanels();
            sfx.Click();
        }

        void OnTool(int i)
        {
            sfx.Click();
            if (i == 2)
            {
                wet = 1f;
                sfx.Water();
                for (int k = 0; k < 40; k++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = new Vector3(Random.Range(-0.25f, 0.25f), BaseY + H + 0.6f + Random.Range(0f, 0.3f), Random.Range(-0.4f, 0f)),
                        velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-1.5f, -0.5f), Random.Range(-0.2f, 0.2f))
                    };
                    waterPS.Emit(ep, 1);
                }
                return;
            }
            tool = i;
            UpdateToolRings();
        }

        void UpdateToolRings()
        {
            for (int i = 0; i < toolRings.Length; i++) toolRings[i].enabled = (i == tool);
        }

        void OnDoneShaping()
        {
            if (phase != Phase.Shaping) return;
            sfx.Click();
            similarity = PotMesh.Similarity(prof, H, target, targetH);
            StartCoroutine(FireRoutine());
        }

        IEnumerator FireRoutine()
        {
            phase = Phase.Firing;
            ShowPanels();
            sfx.Fire();
            wheelTarget = 0.25f;
            camFovTarget = 50f;
            camPosTarget = new Vector3(0, BaseY + H * 0.5f + 1.3f, -3.6f);
            camLookTarget = new Vector3(0, BaseY + H * 0.45f, 0);
            const float dur = 3f;
            float t = 0;
            bool fired = false;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = t / dur;
                float heat = Mathf.Sin(k * Mathf.PI);
                kilnLight.intensity = heat * (5f + Mathf.PerlinNoise(Time.time * 8f, 0) * 3f);
                fireFill.rectTransform.anchorMax = new Vector2(k, 1);
                Color tint = Color.Lerp(Color.white, KulolUI.Hex("FFB07A"), heat);
                potMat.SetColor("_BaseColor", tint);
                potMat.SetFloat("_Smoothness", Mathf.Lerp(0.5f, 0.1f, k));
                if (k > 0.5f && !fired)
                {
                    fired = true;
                    PotTextures.Clay(ClayFired, clayTex);
                }
                if (Random.value < 0.5f)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = new Vector3(Random.Range(-0.8f, 0.8f), BaseY + Random.Range(0f, H), -0.9f),
                        velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.4f, 1.2f), 0)
                    };
                    sparkPS.Emit(ep, 1);
                }
                fireText.text = k < 0.5f ? "Xumdonda pishirilmoqda..." : "Sopol qotmoqda...";
                yield return null;
            }
            kilnLight.intensity = 0f;
            potMat.SetColor("_BaseColor", Color.white);
            // bezash bosqichi
            phase = Phase.Painting;
            float dist = 3.0f + H;
            float cy = BaseY + H * 0.5f;
            camPosTarget = new Vector3(0, cy + 0.6f, -dist);
            camLookTarget = new Vector3(0, cy - 0.2f * dist, 0);
            wheelTarget = 0.45f;
            RefreshGlaze();
            ShowPanels();
        }

        void ApplyGlazeTexture()
        {
            float avgR = 0;
            foreach (var r in prof) avgR += r;
            avgR /= prof.Length;
            float aspect = 2f * Mathf.PI * avgR / Mathf.Max(H, 0.1f);
            glazeTex = PotTextures.Glaze(Glazes[baseIdx], Glazes[accentIdx], patternIdx, aspect, glazeTex);
            potMat.SetTexture("_BaseMap", glazeTex);
            potMat.mainTexture = glazeTex;
            potMat.SetColor("_BaseColor", Color.white);
        }

        void RefreshGlaze()
        {
            ApplyGlazeTexture();
            potMat.SetFloat("_Smoothness", 0.85f);
            for (int i = 0; i < baseRings.Count; i++) baseRings[i].enabled = i == baseIdx;
            for (int i = 0; i < accentRings.Count; i++) accentRings[i].enabled = i == accentIdx;
            for (int i = 0; i < patternBtns.Count; i++)
                patternBtns[i].color = i == patternIdx ? KulolUI.Gold : KulolUI.Cream;
        }

        void OnFinishPainting()
        {
            if (phase != Phase.Painting) return;
            sfx.Click();
            int pct = Mathf.RoundToInt(similarity * 100f);
            int stars = pct >= 88 ? 3 : pct >= 75 ? 2 : pct >= 60 ? 1 : 0;
            int earned = stars == 0 ? 5 : 10 + stars * 15 + (patternIdx > 0 ? 5 : 0);
            Coins += earned;
            if (stars > BestStars(level)) PlayerPrefs.SetInt("kulol_best_" + level, stars);
            if (stars > 0 && level + 1 > Unlocked) Unlocked = Mathf.Min(level + 1, PotShapes.All.Length - 1);
            PlayerPrefs.Save();

            phase = Phase.Result;
            ShowPanels();
            resultTitle.text = stars == 3 ? "Ajoyib, usta!" : stars == 2 ? "Juda yaxshi!" : stars == 1 ? "Yaxshi!" : "Yana urinib ko'ring";
            resultSim.text = PotShapes.All[level].Name + " bilan o'xshashlik: " + pct + "%";
            resultCoins.text = "+" + earned + " tanga";
            nextButton.interactable = stars > 0 || level < Unlocked;
            float dist = 3.2f + H;
            float cy = BaseY + H * 0.5f;
            camPosTarget = new Vector3(0, cy + 0.5f, -dist);
            camLookTarget = new Vector3(0, cy - 0.3f * dist, 0);
            StartCoroutine(StarsRoutine(stars));
        }

        IEnumerator StarsRoutine(int stars)
        {
            for (int i = 0; i < 3; i++) resultStars[i].rectTransform.localScale = Vector3.zero;
            yield return new WaitForSeconds(0.35f);
            if (stars > 0) sfx.Success(); else sfx.Fail();
            for (int i = 0; i < stars; i++)
            {
                float t = 0;
                var rt = resultStars[i].rectTransform;
                while (t < 1f)
                {
                    t += Time.deltaTime * 3.2f;
                    float s = 1f + Mathf.Sin(Mathf.Min(t, 1f) * Mathf.PI) * 0.35f;
                    rt.localScale = Vector3.one * Mathf.Min(t, 1f) * s;
                    yield return null;
                }
                rt.localScale = Vector3.one;
                sfx.Coin();
            }
        }

        // =====================================================================
        //  YANGILASH
        // =====================================================================
        void Update()
        {
            float dt = Time.deltaTime;
            ApplySafeArea();

            // charx aylanishi
            wheelSpeed = Mathf.MoveTowards(wheelSpeed, wheelTarget, dt * 0.8f);
            wheelAngle -= wheelSpeed * 540f * dt;
            potTr.localRotation = Quaternion.Euler(0, wheelAngle, 0);
            wheelHead.localRotation = Quaternion.Euler(0, wheelAngle, 0);
            sfx.WheelSpeed01 = wheelSpeed;

            // kamera
            float ck = 1f - Mathf.Exp(-dt * 3f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, camPosTarget, ck);
            camLook = Vector3.Lerp(camLook, camLookTarget, ck);
            cam.transform.LookAt(camLook);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, camFovTarget, ck);

            float squish = 0f;
            if (phase == Phase.Shaping) squish = Shaping(dt);
            else { dragging = false; finger.gameObject.SetActive(false); }
            sfx.Squish01 = squish;

            if (meshDirty)
            {
                PotMesh.Build(potMesh, prof, H);
                meshDirty = false;
            }

            if (phase == Phase.Shaping)
            {
                UpdateGhost();
                similarity = PotMesh.Similarity(prof, H, target, targetH);
                int pct = Mathf.RoundToInt(similarity * 100f);
                simText.text = "O'xshashlik: " + pct + "%";
                float shown = Mathf.Lerp(simFill.rectTransform.anchorMax.x, similarity, 1f - Mathf.Exp(-dt * 8f));
                simFill.rectTransform.anchorMax = new Vector2(shown, 1f);
                simFill.color = pct >= 88 ? KulolUI.Gold : pct >= 75 ? KulolUI.Turquoise : pct >= 60 ? KulolUI.Hex("8FBF4A") : KulolUI.Terracotta;

                wet = Mathf.Max(0f, wet - dt * 0.006f);
                wetFill.rectTransform.anchorMax = new Vector2(1f, Mathf.Max(0.04f, wet));
                wetFill.color = wet < 0.25f ? Color.Lerp(KulolUI.Terracotta, Color.white, Mathf.PingPong(Time.time * 2f, 1f)) : KulolUI.Hex("5DB7E8");
                potMat.SetFloat("_Smoothness", Mathf.Lerp(0.12f, 0.62f, wet));
                float darken = Mathf.Lerp(1.08f, 0.9f, wet);
                potMat.SetColor("_BaseColor", new Color(darken, darken, darken, 1f));
                if (wet < 0.25f) hintText.text = "Loy quriyapti! \"Suv\" tugmasini bosing";
                else if (hintText.text.StartsWith("Loy quriyapti")) hintText.text = PotShapes.All[level].Hint;
            }
        }

        bool OverUI(Vector2 p)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var ped = new PointerEventData(es) { position = p };
            uiHits.Clear();
            es.RaycastAll(ped, uiHits);
            return uiHits.Count > 0;
        }

        static bool ReadPointer(out Vector2 pos, out bool pressed)
        {
            pos = default; pressed = false;
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed)
            {
                pos = ts.primaryTouch.position.ReadValue();
                pressed = true;
                return true;
            }
            var m = Mouse.current;
            if (m != null)
            {
                pos = m.position.ReadValue();
                pressed = m.leftButton.isPressed;
                return true;
            }
            return false;
#else
            if (Input.touchCount > 0) { pos = Input.GetTouch(0).position; pressed = true; return true; }
            pos = Input.mousePosition; pressed = Input.GetMouseButton(0); return true;
#endif
        }

        Vector3 ProjectFront(Vector3 p)
        {
            Vector3 c = cam.transform.position;
            const float zf = -1.2f;
            float s = (zf - c.z) / (p.z - c.z);
            return c + (p - c) * s;
        }

        float Shaping(float dt)
        {
            bool has = ReadPointer(out var pos, out var pressed);
            if (pressed && !dragging) { dragging = true; dragValid = has && !OverUI(pos); }
            if (!pressed) dragging = false;
            if (!(dragging && dragValid && has)) { finger.gameObject.SetActive(false); return 0f; }

            Ray ray = cam.ScreenPointToRay(pos);
            var plane = new Plane(Vector3.back, Vector3.zero);
            if (!plane.Raycast(ray, out float d)) return 0f;
            Vector3 hp = ray.GetPoint(d);
            finger.gameObject.SetActive(true);
            finger.position = ProjectFront(hp);

            float ly = hp.y - BaseY;
            float x = Mathf.Abs(hp.x);
            if (ly < -0.08f || ly > H + 0.2f) return 0f;

            int n = prof.Length;
            float sigma = 0.15f;
            float wetMul = Mathf.Lerp(0.25f, 1.3f, wet);
            float spin = Mathf.Clamp01(wheelSpeed);
            float rAtFinger = PotMesh.Sample(prof, H, Mathf.Clamp(ly, 0, H));
            float gap = Mathf.Abs(x - rAtFinger);
            float contact = Mathf.Clamp01(1f - (gap - 0.22f) / 0.25f);
            float changed = 0f;

            if (tool == 0)
            {
                float desired = Mathf.Clamp(x, PotShapes.MinR, PotShapes.MaxR);
                for (int i = 0; i < n; i++)
                {
                    float yi = i * H / (n - 1);
                    float dd = (yi - ly) / sigma;
                    float w = Mathf.Exp(-dd * dd) * contact;
                    if (w < 0.01f) continue;
                    float speed = desired < prof[i] ? 5.5f : 3.5f;
                    float before = prof[i];
                    prof[i] = Mathf.Lerp(prof[i], desired, Mathf.Clamp01(speed * w * wetMul * spin * dt));
                    changed += Mathf.Abs(prof[i] - before);
                }
            }
            else
            {
                var tmp = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float a = prof[Mathf.Max(i - 1, 0)], b = prof[Mathf.Min(i + 1, n - 1)];
                    tmp[i] = (a + 2f * prof[i] + b) * 0.25f;
                }
                for (int i = 0; i < n; i++)
                {
                    float yi = i * H / (n - 1);
                    float dd = (yi - ly) / (sigma * 1.6f);
                    float w = Mathf.Exp(-dd * dd);
                    float before = prof[i];
                    prof[i] = Mathf.Lerp(prof[i], tmp[i], Mathf.Clamp01(10f * w * wetMul * spin * dt));
                    changed += Mathf.Abs(prof[i] - before) * 3f;
                }
            }

            // Hajm saqlanishi: loy toraysa — balandga o'sadi, kengaysa — pasayadi
            float mean = 0f;
            for (int i = 0; i < n; i++) mean += prof[i] * prof[i];
            mean /= n;
            H = Mathf.Clamp(V0 / (Mathf.PI * Mathf.Max(mean, 1e-4f)), PotShapes.MinH, PotShapes.MaxH);
            meshDirty = true;

            wet = Mathf.Max(0f, wet - dt * 0.018f * contact);

            // loy zarrachalari
            clayEmitAcc += changed * 400f * dt + (contact > 0.5f ? dt * 6f : 0f);
            while (clayEmitAcc > 1f)
            {
                clayEmitAcc -= 1f;
                float r = PotMesh.Sample(prof, H, Mathf.Clamp(ly, 0, H));
                float side = Mathf.Sign(hp.x == 0 ? 1f : hp.x);
                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(side * r, BaseY + Mathf.Clamp(ly, 0, H), -0.02f),
                    // charx soat strelkasiga qarshi aylanadi: tangens yo'nalish
                    velocity = new Vector3(side * Random.Range(0.1f, 0.5f), Random.Range(0.2f, 0.9f), side * Random.Range(0.6f, 1.4f))
                };
                clayPS.Emit(ep, 1);
            }

            return Mathf.Clamp01(changed * 25f + contact * 0.25f);
        }

        void UpdateGhost()
        {
            int n = target.Length;
            ghost.positionCount = n * 2;
            for (int i = 0; i < n; i++)
            {
                float y = BaseY + i * targetH / (n - 1);
                // chap tomon: yuqoridan pastga, keyin o'ng tomon: pastdan yuqoriga
                ghost.SetPosition(i, ProjectFront(new Vector3(-target[n - 1 - i], BaseY + (n - 1 - i) * targetH / (n - 1), 0)));
                ghost.SetPosition(n + i, ProjectFront(new Vector3(target[i], y, 0)));
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
        }
    }
}
