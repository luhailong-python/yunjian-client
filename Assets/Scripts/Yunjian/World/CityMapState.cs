using System;
using System.Collections.Generic;
using Yunjian.Network;

namespace Yunjian.World
{
    /// <summary>
    /// Client-side state model for a multiplayer city map.
    /// Synchronized from server CitySnapshotDto and incremental WebSocket broadcasts.
    /// </summary>
    public class CityMapState
    {
        public string CityId { get; private set; } = "local-demo";
        public string CityName { get; private set; } = "云岫仙城";
        public int Width { get; private set; } = 24;
        public int Height { get; private set; } = 24;
        public CityStatsDto Stats { get; private set; } = new CityStatsDto
        {
            treasury = 20000,
            population = 0,
            powerProduced = 0,
            powerDemand = 0,
            waterProduced = 0,
            waterDemand = 0,
            gameYear = 1950,
            gameMonth = 1,
            onlinePlayers = 1,
            serverTick = 0
        };

        private string[,] _terrain;
        private int[,] _elevation;
        private string[,] _occupancy; // cell -> BuildingInstanceDto.instanceId
        private readonly Dictionary<string, BuildingInstanceDto> _buildings = new Dictionary<string, BuildingInstanceDto>();

        public IReadOnlyCollection<BuildingInstanceDto> Buildings => _buildings.Values;

        public event Action OnMapRebuilt;
        public event Action<BuildingInstanceDto> OnBuildingAdded;
        public event Action<string> OnBuildingDeleted;
        public event Action<CityStatsDto> OnStatsUpdated;

        public CityMapState()
        {
            InitEmptyGrid(24, 24);
        }

        private void InitEmptyGrid(int w, int h)
        {
            Width = Math.Max(8, Math.Min(128, w));
            Height = Math.Max(8, Math.Min(128, h));
            _terrain = new string[Width, Height];
            _elevation = new int[Width, Height];
            _occupancy = new string[Width, Height];
            _buildings.Clear();

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    _terrain[x, y] = "xter-00";
                    _elevation[x, y] = 0;
                }
            }
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public string GetTerrain(int x, int y) => InBounds(x, y) ? _terrain[x, y] : "xter-00";

        public int GetElevation(int x, int y) => InBounds(x, y) ? _elevation[x, y] : 0;

        public bool IsWater(int x, int y)
        {
            string t = GetTerrain(x, y);
            return !string.IsNullOrEmpty(t) && (t == "xter-10" || t.StartsWith("xter-3"));
        }

        public string GetOccupantId(int x, int y) => InBounds(x, y) ? _occupancy[x, y] : null;

        public bool CanPlace(int gx, int gy, int w, int h)
        {
            if (w <= 0 || h <= 0) return false;
            for (int dx = 0; dx < w; dx++)
            {
                for (int dy = 0; dy < h; dy++)
                {
                    int x = gx + dx;
                    int y = gy + dy;
                    if (!InBounds(x, y)) return false;
                    if (IsWater(x, y)) return false;
                    if (!string.IsNullOrEmpty(_occupancy[x, y])) return false;
                }
            }
            return true;
        }

        public void ApplySnapshot(CitySnapshotDto snap)
        {
            if (snap == null) return;
            CityId = snap.cityId;
            CityName = string.IsNullOrEmpty(snap.name) ? "云岫仙城" : snap.name;
            InitEmptyGrid(snap.width > 0 ? snap.width : 24, snap.height > 0 ? snap.height : 24);

            if (snap.terrainOverrides != null)
            {
                foreach (var cell in snap.terrainOverrides)
                {
                    if (InBounds(cell.x, cell.y))
                    {
                        _terrain[cell.x, cell.y] = string.IsNullOrEmpty(cell.terrainId) ? "xter-00" : cell.terrainId;
                        _elevation[cell.x, cell.y] = cell.elevation;
                    }
                }
            }

            if (snap.buildings != null)
            {
                foreach (var b in snap.buildings)
                {
                    RegisterBuildingInternal(b);
                }
            }

            if (snap.stats != null)
                Stats = snap.stats;

            OnMapRebuilt?.Invoke();
            OnStatsUpdated?.Invoke(Stats);
        }

        public void ApplyBuildingPlaced(BuildingInstanceDto b)
        {
            if (b == null || string.IsNullOrEmpty(b.instanceId)) return;
            if (_buildings.ContainsKey(b.instanceId)) return;
            RegisterBuildingInternal(b);
            OnBuildingAdded?.Invoke(b);
        }

        public void ApplyBuildingRemoved(string instanceId, int x, int y)
        {
            string targetId = instanceId;
            if (string.IsNullOrEmpty(targetId) && InBounds(x, y))
                targetId = _occupancy[x, y];
            if (string.IsNullOrEmpty(targetId)) return;

            if (_buildings.TryGetValue(targetId, out var b))
            {
                for (int dx = 0; dx < Math.Max(1, b.w); dx++)
                {
                    for (int dy = 0; dy < Math.Max(1, b.h); dy++)
                    {
                        if (InBounds(b.x + dx, b.y + dy) && _occupancy[b.x + dx, b.y + dy] == targetId)
                            _occupancy[b.x + dx, b.y + dy] = null;
                    }
                }
                _buildings.Remove(targetId);
                OnBuildingDeleted?.Invoke(targetId);
            }
        }

        public void ApplyStats(CityStatsDto stats)
        {
            if (stats == null) return;
            Stats = stats;
            OnStatsUpdated?.Invoke(Stats);
        }

        public void LoadOfflineDemoCity()
        {
            var demo = new CitySnapshotDto
            {
                cityId = "offline-preview",
                name = "云岫仙城（本地预览）",
                ownerId = "local",
                ownerName = "本地城主",
                width = 20,
                height = 20,
                stats = new CityStatsDto
                {
                    treasury = 50000,
                    population = 1280,
                    powerProduced = 120,
                    powerDemand = 45,
                    waterProduced = 100,
                    waterDemand = 38,
                    gameYear = 1950,
                    gameMonth = 3,
                    onlinePlayers = 1,
                    serverTick = 1
                }
            };

            // Scenic river along y = 16..18
            for (int x = 0; x < 20; x++)
            {
                demo.terrainOverrides.Add(new TileCellDto { x = x, y = 17, terrainId = "xter-10", elevation = 0 });
                demo.terrainOverrides.Add(new TileCellDto { x = x, y = 18, terrainId = "xter-10", elevation = 0 });
            }

            // Starter Taoist town layout using real art pack asset IDs
            int seq = 1;
            void Add(string assetId, int x, int y, int w = 1, int h = 1)
            {
                demo.buildings.Add(new BuildingInstanceDto
                {
                    instanceId = "demo-" + (seq++),
                    assetId = assetId,
                    x = x,
                    y = y,
                    w = w,
                    h = h,
                    ownerId = "local",
                    ownerName = "本地城主"
                });
            }

            // Main road avenue
            for (int x = 4; x <= 14; x++) Add("xbld-1d", x, 9);
            // City hall (3x3), Mayor house (2x2), Wind power, Water pump, Homes, Shops, Park & Trees
            Add("xbld-d0", 8, 5, 3, 3);
            Add("xbld-f3", 5, 6, 2, 2);
            Add("xbld-70", 5, 10);
            Add("xbld-71", 6, 10);
            Add("xbld-72", 7, 10);
            Add("xbld-7c", 9, 10);
            Add("xbld-7d", 10, 10);
            Add("xbld-84", 12, 10);
            Add("xbld-c8", 13, 6);
            Add("xbld-dc", 12, 15);
            Add("xbld-0d", 8, 10);
            Add("xbld-06", 3, 5);
            Add("xbld-07", 3, 6);
            Add("xbld-08", 4, 5);

            ApplySnapshot(demo);
        }

        private void RegisterBuildingInternal(BuildingInstanceDto b)
        {
            int w = Math.Max(1, b.w);
            int h = Math.Max(1, b.h);
            _buildings[b.instanceId] = b;
            for (int dx = 0; dx < w; dx++)
            {
                for (int dy = 0; dy < h; dy++)
                {
                    if (InBounds(b.x + dx, b.y + dy))
                        _occupancy[b.x + dx, b.y + dy] = b.instanceId;
                }
            }
        }
    }
}
