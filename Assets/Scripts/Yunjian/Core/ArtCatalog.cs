using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yunjian.Core
{
    [Serializable]
    public class WorldAssetEntry
    {
        public string assetId;
        public string sourceName;
        public string displayNameZh;
        public string family;
        public string category; // standing, infrastructure, bridges
        public int footprintW = 1;
        public int footprintH = 1;
        public int buildCost = 100;
        public float pivotX = 0.5f;
        public float pivotY = 0.25f;
        public float pixelsPerUnit = 128f;
        public string resourcePath; // path under Resources/ without extension
        public string sourceFile;
    }

    [Serializable]
    public class UiAssetEntry
    {
        public string id;
        public string category; // common, icon, icon-reused, overlay, background, branding
        public int width;
        public int height;
        public int borderL;
        public int borderB;
        public int borderR;
        public int borderT;
        public float pivotX = 0.5f;
        public float pivotY = 0.5f;
        public string resourcePath;
        public string sourceFile;
    }

    [Serializable]
    public class ArtCatalogData
    {
        public string gameName = "云间城记";
        public string tier = "medium";
        public string generatedAtUtc;
        public List<WorldAssetEntry> worldAssets = new List<WorldAssetEntry>();
        public List<UiAssetEntry> uiAssets = new List<UiAssetEntry>();
    }

    public class ArtCatalog
    {
        public const string CatalogResourcePath = "Yunjian/art-catalog";

        private static ArtCatalog _instance;
        public static ArtCatalog Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ArtCatalog();
                    _instance.Load();
                }
                return _instance;
            }
        }

        public ArtCatalogData Data { get; private set; }
        public bool IsLoaded => Data != null && (Data.worldAssets.Count > 0 || Data.uiAssets.Count > 0);

        private readonly Dictionary<string, WorldAssetEntry> _worldById = new Dictionary<string, WorldAssetEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, UiAssetEntry> _uiById = new Dictionary<string, UiAssetEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private Font _primaryFont;

        public void Load()
        {
            _worldById.Clear();
            _uiById.Clear();
            _spriteCache.Clear();

            TextAsset ta = Resources.Load<TextAsset>(CatalogResourcePath);
            if (ta != null && !string.IsNullOrEmpty(ta.text))
            {
                Data = JsonUtility.FromJson<ArtCatalogData>(ta.text);
            }
            if (Data == null)
            {
                Data = new ArtCatalogData();
                Debug.LogWarning("[ArtCatalog] Resources/Yunjian/art-catalog.json not found. Run '云间城记 -> 1. Sync & Import Art Pack' first.");
                return;
            }

            foreach (var w in Data.worldAssets)
            {
                if (!string.IsNullOrEmpty(w.assetId) && !_worldById.ContainsKey(w.assetId))
                    _worldById[w.assetId] = w;
            }
            foreach (var u in Data.uiAssets)
            {
                if (!string.IsNullOrEmpty(u.id) && !_uiById.ContainsKey(u.id))
                    _uiById[u.id] = u;
            }

            Debug.Log($"[ArtCatalog] Loaded {Data.worldAssets.Count} world assets & {Data.uiAssets.Count} UI assets (tier={Data.tier}).");
        }

        public WorldAssetEntry GetWorldEntry(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return null;
            _worldById.TryGetValue(assetId, out var entry);
            return entry;
        }

        public UiAssetEntry GetUiEntry(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _uiById.TryGetValue(id, out var entry);
            return entry;
        }

        public Sprite LoadWorldSprite(string assetId)
        {
            var entry = GetWorldEntry(assetId);
            if (entry == null || string.IsNullOrEmpty(entry.resourcePath)) return null;
            return LoadSpriteCached(entry.resourcePath);
        }

        public Sprite LoadUiSprite(string id)
        {
            var entry = GetUiEntry(id);
            if (entry == null || string.IsNullOrEmpty(entry.resourcePath)) return null;
            return LoadSpriteCached(entry.resourcePath);
        }

        public Font LoadPrimaryFont()
        {
            if (_primaryFont != null) return _primaryFont;
            _primaryFont = Resources.Load<Font>("YunjianArt/fonts/NotoSansSC-VF");
            if (_primaryFont == null)
                _primaryFont = Resources.Load<Font>("YunjianArt/fonts/NotoSerifSC-VF");
            if (_primaryFont == null)
                _primaryFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _primaryFont;
        }

        private Sprite LoadSpriteCached(string resourcePath)
        {
            if (_spriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                // Fallback if texture was imported as Default instead of Sprite
                Texture2D tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            if (sp != null)
                _spriteCache[resourcePath] = sp;
            return sp;
        }
    }
}
