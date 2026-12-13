#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kulolchilik.EditorTools
{
    /// <summary>
    /// Bitta tugma bilan Android APK yig'ish: Kulolchilik > Android APK yig'ish.
    /// Natija: loyiha papkasidagi Builds/KulolUsta.apk
    /// </summary>
    public static class KulolchilikBuild
    {
        const string IconPath = "Assets/Kulolchilik/Icon/KulolUsta_icon.png";
        const string OutDir = "Builds";
        const string ApkName = "KulolUsta.apk";

        [MenuItem("Kulolchilik/Android APK yig'ish", priority = 40)]
        public static void BuildApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    EditorUtility.DisplayDialog("Kulol Usta",
                        "Android platformasiga o'tib bo'lmadi. Unity Hub > Installs > 6000.6.6f1 > Add modules orqali " +
                        "\"Android Build Support\" (OpenJDK va Android SDK & NDK bilan) o'rnating.", "OK");
                    return;
                }
            }

            ApplySettings();

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/Kulolchilik.unity" };

            Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, ApkName);

            // Avval IL2CPP + ARM64 (zamonaviy telefonlar), bo'lmasa Mono + ARMv7
            var report = Build(scenes, path, ScriptingImplementation.IL2CPP,
                AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogWarning("Kulolchilik: IL2CPP build o'xshamadi (NDK yo'q bo'lishi mumkin). Mono bilan qayta urinilmoqda...");
                report = Build(scenes, path, ScriptingImplementation.Mono2x, AndroidArchitecture.ARMv7);
            }

            if (report.summary.result == BuildResult.Succeeded)
            {
                float mb = report.summary.totalSize / (1024f * 1024f);
                Debug.Log($"<b>Kulolchilik:</b> APK tayyor → {Path.GetFullPath(path)} ({mb:0.0} MB)");
                EditorUtility.RevealInFinder(path);
            }
            else
            {
                EditorUtility.DisplayDialog("Kulol Usta",
                    "APK yig'ilmadi. Console oynasidagi qizil xatolarni ko'ring.", "OK");
            }
        }

        static BuildReport Build(string[] scenes, string path, ScriptingImplementation backend, AndroidArchitecture arch)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, backend);
            PlayerSettings.Android.targetArchitectures = arch;
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            return BuildPipeline.BuildPlayer(opts);
        }

        static void ApplySettings()
        {
            PlayerSettings.companyName = "KulolUsta";
            PlayerSettings.productName = "Kulol Usta";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.kulolusta.game");
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false; // .aab emas, .apk

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null)
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }
    }
}
#endif
