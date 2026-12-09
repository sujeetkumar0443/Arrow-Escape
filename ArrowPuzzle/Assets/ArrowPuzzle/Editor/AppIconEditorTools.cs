using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace ArrowPuzzle
{
    /// <summary>
    /// The "Set app icon" menu item: assigns the new icon files (icon_1024, icon_bg, icon_fg; PlayStore/icon_512.png is the store copy)
    /// to every icon slot and the Android identity. Safe to re-run after the icon changes.
    /// </summary>
    public static class AppIconEditorTools
    {
        const string IconPath = "Assets/ArrowPuzzle/Icon/icon_1024.png";   // main icon (user_icon_1024.png)
        const string BgPath = "Assets/ArrowPuzzle/Icon/icon_bg.png";       // adaptive background 432 (user_adaptive_background_432.png)
        const string FgPath = "Assets/ArrowPuzzle/Icon/icon_fg.png";       // adaptive foreground 432 (user_adaptive_foreground_432.png)
        const string StorePath = "PlayStore/icon_512.png";                 // Play Store icon (user_icon_512.png), next to Assets: not shipped
        const int MaxSize = 1024;

        const string ProductName = "Arrow Escape: Tap Out";
        const string PackageName = "tapaway.arrowout.puzzlegame.arrowescape";
        const string Version = "1.0";
        const int VersionCode = 1;

        [MenuItem("ArrowPuzzle/Set app icon")]
        static void SetAppIcon()
        {
            foreach (var path in new[] { IconPath, BgPath, FgPath })
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                {
                    Debug.LogError("Set app icon: " + path + " not found.");
                    return;
                }
                ConfigureImport(path);
            }

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            var bgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BgPath);
            var fgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FgPath);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            // layer 0 background, layer 1 foreground. Round and Legacy are obsolete in Unity 6.6 (min SDK 26): adaptive only
            SetAndroidIcons(AndroidPlatformIconKind.Adaptive, bgTex, fgTex);

            SetIdentity();
            AssetDatabase.SaveAssets();
            Report();
        }

        // ------------------------------------------------------------------ icons

        static void ConfigureImport(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Default;
            imp.maxTextureSize = MaxSize;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.isReadable = false;
            imp.SaveAndReimport();
        }

        static void SetAndroidIcons(PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons) icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        // ------------------------------------------------------------------ identity

        static void SetIdentity()
        {
            // "Override Default Package Name" has no public setter: set it on the PlayerSettings asset
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var overrideId = so.FindProperty("overrideDefaultApplicationIdentifier");
                if (overrideId != null)
                {
                    overrideId.boolValue = true;
                    so.ApplyModifiedProperties();
                }
            }

            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
        }

        static bool OverrideOn()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length == 0) return false;
            var p = new SerializedObject(settings[0]).FindProperty("overrideDefaultApplicationIdentifier");
            return p != null && p.boolValue;
        }

        static void Report()
        {
            var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            var defaults = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            string company = PlayerSettings.companyName;

            Debug.Log("Set app icon: done"
                      + "\n  Default Icon: " + (defaults.Length > 0 && defaults[0] != null ? defaults[0].name : "none")
                      + "\n  Android Adaptive: " + Slots(adaptive) + " (background icon_bg, foreground icon_fg)"
                      + "\n  Company Name: " + company + (company == "DefaultCompany" ? "  (still the Unity default: set it by hand)" : "")
                      + "\n  Product Name: " + PlayerSettings.productName
                      + "\n  Package Name: " + PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) + ", override " + (OverrideOn() ? "ON" : "OFF")
                      + "\n  Version: " + PlayerSettings.bundleVersion + ", Bundle Version Code " + PlayerSettings.Android.bundleVersionCode
                      + "\n  Play Store icon (not used by the build, upload by hand): " + StorePath);
        }

        /// <summary>"n of n slots set".</summary>
        static string Slots(PlatformIcon[] icons)
        {
            int set = 0;
            foreach (var icon in icons)
            {
                var t = icon.GetTextures();
                bool full = t.Length > 0;
                for (int i = 0; i < Mathf.Min(t.Length, icon.minLayerCount > 0 ? icon.minLayerCount : t.Length); i++) full &= t[i] != null;
                if (full) set++;
            }
            return set + " of " + icons.Length + " slots set";
        }
    }
}
