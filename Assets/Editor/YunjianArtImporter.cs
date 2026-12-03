using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Yunjian.Bootstrap;
using Yunjian.Core;

namespace Yunjian.EditorTools
{
    /// <summary>
    /// Applies exact Sprite PPU, Pivot, 9-slice borders, and cross-platform compression settings
    /// (PC / Android / iOS / WebGL / WeChat MiniGame) based on Resources/Yunjian/art-catalog.json,
    /// and builds Assets/Scenes/Main.unity automatically.
    /// </summary>
    public static class YunjianArtImporter
    {
        private const string CatalogAssetPath = "Assets/Resources/Yunjian/art-catalog.json";
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("云间城记/1. Apply Imported Art Settings (Sprites & 9-Slice)")]
        public static void ApplyArtImportSettings()
        {
            if (!File.Exists(CatalogAssetPath))
            {
                Debug.LogError($"[YunjianArtImporter] Catalog not found at {CatalogAssetPath}. Run scripts/sync_art_to_client.py first.");
                return;
            }

            string json = File.ReadAllText(CatalogAssetPath);
            var catalog = JsonUtility.FromJson<ArtCatalogData>(json);
            if (catalog == null)
            {
                Debug.LogError("[YunjianArtImporter] Failed to parse art-catalog.json.");
                return;
            }

            int updated = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var w in catalog.worldAssets)
                {
                    string assetPath = "Assets/Resources/" + w.resourcePath + ".png";
                    if (ConfigureSprite(assetPath, w.pixelsPerUnit > 0 ? w.pixelsPerUnit : 128f,
                        new Vector2(w.pivotX, w.pivotY), Vector4.zero, 1024))
                    {
                        updated++;
                    }
                }

                foreach (var u in catalog.uiAssets)
                {
                    string assetPath = "Assets/Resources/" + u.resourcePath + ".png";
                    int maxSize = Mathf.Max(u.width, u.height) > 1024 ? 2048 : 1024;
                    var border = new Vector4(u.borderL, u.borderB, u.borderR, u.borderT);
                    if (ConfigureSprite(assetPath, 100f, new Vector2(u.pivotX, u.pivotY), border, maxSize))
                    {
                        updated++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[YunjianArtImporter] Configured {updated} sprites with exact pivots, PPU, 9-slice borders & cross-platform compression.");
        }

        [MenuItem("云间城记/2. Build Main Scene & Cross-Platform Player Settings")]
        public static void BuildMainSceneAndSettings()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9.5f;
            cam.backgroundColor = new Color(0.79f, 0.87f, 0.85f, 1f);
            camGo.transform.position = new Vector3(0f, -10f, -10f);

            var bootGo = new GameObject("GameBootstrap");
            bootGo.AddComponent<GameBootstrap>();

            // 确保主场景完整预挂 UGUI EventSystem 与输入模块（兼容键鼠/触控/主机手柄导航）
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            esGo.GetComponent<EventSystem>().sendNavigationEvents = true;

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };

            PlayerSettings.companyName = "YunjianStudio";
            PlayerSettings.productName = "云间城记";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.runInBackground = true;

            // WebGL / WeChat MiniGame friendly defaults
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;

            AssetDatabase.SaveAssets();
            Debug.Log($"[YunjianArtImporter] Saved {MainScenePath} and configured PC/Android/iOS/WebGL player settings.");
        }

        /// <summary>
        /// Batchmode entry point invoked from CLI:
        ///   Unity.exe -batchmode -quit -nographics -projectPath ... -executeMethod Yunjian.EditorTools.YunjianArtImporter.RunFullSetupBatchMode
        /// </summary>
        public static void RunFullSetupBatchMode()
        {
            ApplyArtImportSettings();
            BuildMainSceneAndSettings();
            Debug.Log("[YunjianArtImporter] Batchmode full setup completed cleanly.");
        }

        private static bool ConfigureSprite(string assetPath, float ppu, Vector2 pivot, Vector4 border, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = maxSize;
            importer.sRGBTexture = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteBorder = border;
            importer.SetTextureSettings(settings);

            // Cross-platform texture compression settings (Mobile & WebGL memory friendly)
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = Mathf.Min(maxSize, 1024),
                format = TextureImporterFormat.ASTC_6x6
            });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = Mathf.Min(maxSize, 1024),
                format = TextureImporterFormat.ASTC_6x6
            });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL",
                overridden = true,
                maxTextureSize = Mathf.Min(maxSize, 1024),
                format = TextureImporterFormat.ASTC_6x6
            });

            importer.SaveAndReimport();
            return true;
        }
    }
}
