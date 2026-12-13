#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Kulolchilik;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kulolchilik.EditorTools
{
    /// <summary>
    /// Loyiha ochilganda "Kulolchilik" sahnasini avtomatik yaratadi (bir marta).
    /// Qo'lda: menyu Kulolchilik > Sahnani yaratish.
    /// </summary>
    [InitializeOnLoad]
    public static class KulolchilikSetup
    {
        const string ScenePath = "Assets/Scenes/Kulolchilik.unity";
        const string MatDir = "Assets/Kulolchilik/Materials";
        const string AutoKey = "Kulolchilik_AutoSetupDone";

        static KulolchilikSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(ScenePath) || EditorPrefs.GetBool(AutoKey + Application.dataPath, false)) return;
                EditorPrefs.SetBool(AutoKey + Application.dataPath, true);
                Setup();
            };
        }

        [MenuItem("Kulolchilik/Sahnani yaratish (qayta)", priority = 1)]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();

            var lit = MakeMat(MatDir + "/Kulol_Lit.mat", "Universal Render Pipeline/Lit");
            var unlit = MakeMat(MatDir + "/Kulol_Unlit.mat", "Universal Render Pipeline/Unlit");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.165f, 0.1f, 0.07f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0, 2.35f, -4.7f);
            camGo.transform.LookAt(new Vector3(0, 1.25f, 0));

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var vgo = new GameObject("Global Volume");
                var vol = vgo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            var game = new GameObject("KulolUsta");
            var pg = game.AddComponent<PotteryGame>();
            pg.litTemplate = lit;
            pg.unlitTemplate = unlit;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Build sozlamalari: bizning sahna birinchi
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) { s.enabled = false; list.Add(s); }
            EditorBuildSettings.scenes = list.ToArray();

            // Mobil sozlamalar
            PlayerSettings.productName = "Kulol Usta";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = game;
            Debug.Log("<b>Kulolchilik:</b> sahna tayyor → " + ScenePath +
                      ". Game oynasida 1080x1920 (portret) tanlang va Play bosing.");
        }

        static Material MakeMat(string path, string shaderName)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogWarning("Kulolchilik: shader topilmadi: " + shaderName);
                sh = Shader.Find("Standard");
            }
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        [MenuItem("Kulolchilik/Progressni tozalash", priority = 20)]
        public static void ResetProgress()
        {
            PlayerPrefs.DeleteKey("kulol_coins");
            PlayerPrefs.DeleteKey("kulol_unlocked");
            for (int i = 0; i < 10; i++) PlayerPrefs.DeleteKey("kulol_best_" + i);
            PlayerPrefs.Save();
            Debug.Log("Kulolchilik: progress tozalandi.");
        }

        [MenuItem("Kulolchilik/Hamma darajalarni ochish", priority = 21)]
        public static void UnlockAll()
        {
            PlayerPrefs.SetInt("kulol_unlocked", 4);
            PlayerPrefs.Save();
        }
    }
}
#endif
