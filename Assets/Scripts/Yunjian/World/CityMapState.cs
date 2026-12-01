using System;
using System.Collections.Generic;
using UnityEngine;
using Yunjian.Network;

namespace Yunjian.World
{
    /// <summary>
    /// Client-side state model for multiplayer city simulation V2:
    /// terrain, zones, underground pipes, buildings, disasters, utilities coverage, and budget stats.
    /// </summary>
    public class CityMapState
    {
        public string CityId { get; private set; } = "local-demo";
        public string CityName { get; private set; } = "云岫仙城";
        public string OwnerId { get; private set; } = "local";
        public string OwnerName { get; private set; } = "本地城主";
        public bool OpenBuild { get; private set; } = true;
        public int Honor { get; private set; }
        public int CharmCount { get; private set; }
        public string SharedThemeId { get; private set; } = "theme_spring_festival";
        public CityDefenseSynergyDto DefenseSynergy { get; private set; } = new CityDefenseSynergyDto();
        private readonly List<CityMilestoneDto> _milestones = new List<CityMilestoneDto>();
        private readonly List<string> _unlockedLandmarks = new List<string>();
        public IReadOnlyList<CityMilestoneDto> Milestones => _milestones;
        public IReadOnlyList<string> UnlockedLandmarks => _unlockedLandmarks;
        public int Width { get; private set; } = 24;
        public int Height { get; private set; } = 24;
        public CityStatsDto Stats { get; private set; } = new CityStatsDto
        {
            treasury = 50000,
            population = 0,
            gameYear = 1950,
            gameMonth = 1,
            onlinePlayers = 1,
            budget = new BudgetPolicyDto()
        };

        private string[,] _terrain;
        private int[,] _elevation;
        private string[,] _occupancy;
        private readonly Dictionary<Vector2Int, ZoneCellDto> _zones = new Dictionary<Vector2Int, ZoneCellDto>();
        private readonly Dictionary<Vector2Int, UndergroundCellDto> _underground = new Dictionary<Vector2Int, UndergroundCellDto>();
        private readonly Dictionary<string, BuildingInstanceDto> _buildings = new Dictionary<string, BuildingInstanceDto>();
        private readonly List<DisasterInstanceDto> _disasters = new List<DisasterInstanceDto>();
        private readonly List<NewsEventDto> _newsArchive = new List<NewsEventDto>();
        private readonly List<CityMemberDto> _members = new List<CityMemberDto>();
        private readonly List<OnlinePlayerDto> _onlineRoster = new List<OnlinePlayerDto>();
        private readonly HashSet<Vector2Int> _unpoweredSet = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _wateredSet = new HashSet<Vector2Int>();

        public IReadOnlyCollection<BuildingInstanceDto> Buildings => _buildings.Values;
        public IReadOnlyDictionary<Vector2Int, ZoneCellDto> Zones => _zones;
        public IReadOnlyDictionary<Vector2Int, UndergroundCellDto> Underground => _underground;
        public IReadOnlyList<DisasterInstanceDto> Disasters => _disasters;
        public IReadOnlyList<NewsEventDto> NewsArchive => _newsArchive;
        public IReadOnlyList<CityMemberDto> Members => _members;
        public IReadOnlyList<OnlinePlayerDto> OnlineRoster => _onlineRoster;
        public IReadOnlyCollection<Vector2Int> UnpoweredCoords => _unpoweredSet;
        public IReadOnlyCollection<Vector2Int> WateredCoords => _wateredSet;

        public event Action OnMapRebuilt;
        public event Action<BuildingInstanceDto> OnBuildingAdded;
        public event Action<BuildingInstanceDto> OnBuildingUpdated;
        public event Action<string> OnBuildingDeleted;
        public event Action<ZoneCellDto, bool> OnZoneChanged;
        public event Action OnUndergroundChanged;
        public event Action<TileCellDto> OnTerrainChanged;
        public event Action OnDisastersChanged;
        public event Action<CityStatsDto> OnStatsUpdated;
        public event Action OnRosterChanged;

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
            _zones.Clear();
            _underground.Clear();
            _buildings.Clear();
            _disasters.Clear();
            _unpoweredSet.Clear();
            _wateredSet.Clear();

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
        public bool IsWatered(int x, int y) => _wateredSet.Contains(new Vector2Int(x, y));
        public bool IsUnpowered(int x, int y) => _unpoweredSet.Contains(new Vector2Int(x, y));

        public bool IsWater(int x, int y)
        {
            string t = GetTerrain(x, y);
            return !string.IsNullOrEmpty(t) && (t == "xter-10" || t.StartsWith("xter-3"));
        }

        public string GetOccupantId(int x, int y) => InBounds(x, y) ? _occupancy[x, y] : null;
        public bool TryGetBuilding(string id, out BuildingInstanceDto b) => _buildings.TryGetValue(id, out b);
        public bool HasUnderground(int x, int y) => _underground.ContainsKey(new Vector2Int(x, y));

        public bool CanPlace(int gx, int gy, int w, int h)
        {
            if (w <= 0 || h <= 0) return false;
            for (int dx = 0; dx < w; dx++)
            {
                for (int dy = 0; dy < h; dy++)
                {
                    int x = gx + dx;
                    int y = gy + dy;
                    if (!InBounds(x, y) || IsWater(x, y) || !string.IsNullOrEmpty(_occupancy[x, y]))
                        return false;
                }
            }
            return true;
        }

        public void ApplySnapshot(CitySnapshotDto snap)
        {
            if (snap == null) return;
            CityId = snap.cityId;
            CityName = string.IsNullOrEmpty(snap.name) ? "云岫仙城" : snap.name;
            OwnerId = string.IsNullOrEmpty(snap.ownerId) ? "system" : snap.ownerId;
            OwnerName = string.IsNullOrEmpty(snap.ownerName) ? "云间仙府" : snap.ownerName;
            OpenBuild = snap.openBuild;
            Honor = snap.honor;
            CharmCount = snap.charmCount;
            SharedThemeId = string.IsNullOrEmpty(snap.sharedThemeId) ? "theme_spring_festival" : snap.sharedThemeId;
            DefenseSynergy = snap.defenseSynergy ?? new CityDefenseSynergyDto();
            _milestones.Clear();
            if (snap.milestones != null) _milestones.AddRange(snap.milestones);
            _unlockedLandmarks.Clear();
            if (snap.unlockedLandmarks != null) _unlockedLandmarks.AddRange(snap.unlockedLandmarks);
            InitEmptyGrid(snap.width > 0 ? snap.width : 24, snap.height > 0 ? snap.height : 24);
            _newsArchive.Clear();
            if (snap.recentNews != null) _newsArchive.AddRange(snap.recentNews);
            _members.Clear();
            if (snap.members != null) _members.AddRange(snap.members);
            _onlineRoster.Clear();
            if (snap.onlineRoster != null) _onlineRoster.AddRange(snap.onlineRoster);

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

            if (snap.zones != null)
            {
                foreach (var z in snap.zones)
                {
                    if (InBounds(z.x, z.y))
                        _zones[new Vector2Int(z.x, z.y)] = z;
                }
            }

            if (snap.underground != null)
            {
                foreach (var u in snap.underground)
                {
                    if (InBounds(u.x, u.y))
                        _underground[new Vector2Int(u.x, u.y)] = u;
                }
            }

            if (snap.buildings != null)
            {
                foreach (var b in snap.buildings)
                    RegisterBuildingInternal(b);
            }

            if (snap.disasters != null)
                _disasters.AddRange(snap.disasters);

            if (snap.stats != null)
                ApplyStatsInternal(snap.stats);

            OnMapRebuilt?.Invoke();
            OnStatsUpdated?.Invoke(Stats);
            OnDisastersChanged?.Invoke();
            OnRosterChanged?.Invoke();
        }

        public void ApplyRosterUpdated(RosterUpdatedPayload payload)
        {
            if (payload == null) return;
            OpenBuild = payload.openBuild;
            _members.Clear();
            if (payload.members != null) _members.AddRange(payload.members);
            _onlineRoster.Clear();
            if (payload.onlineRoster != null) _onlineRoster.AddRange(payload.onlineRoster);
            OnRosterChanged?.Invoke();
        }

        public void RecordNews(NewsEventDto ev)
        {
            if (ev == null) return;
            _newsArchive.Add(ev);
            while (_newsArchive.Count > 20) _newsArchive.RemoveAt(0);
        }

        /// <summary>
        /// 从当前城池真实道路网提取可供守城战服使用的攻防行进路线，使建城布局直接作用于战局。
        /// </summary>
        public List<FloatCoordDto> BuildDefenseRoadPath()
        {
            var roads = new List<Vector2Int>();
            foreach (var b in _buildings.Values)
            {
                if (!string.IsNullOrEmpty(b.assetId) &&
                    (b.assetId.StartsWith("xbld-1d") || b.assetId.StartsWith("xbld-1e") || b.assetId.StartsWith("xbld-1f") ||
                     b.assetId.StartsWith("xbld-2")))
                {
                    roads.Add(new Vector2Int(b.x, b.y));
                }
            }
            if (roads.Count >= 4)
            {
                roads.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                var path = new List<FloatCoordDto>();
                int step = Mathf.Max(1, roads.Count / 5);
                for (int i = 0; i < roads.Count; i += step)
                    path.Add(new FloatCoordDto { x = roads[i].x, y = roads[i].y });
                var last = roads[roads.Count - 1];
                if (path[path.Count - 1].x != last.x || path[path.Count - 1].y != last.y)
                    path.Add(new FloatCoordDto { x = last.x, y = last.y });
                return path;
            }
            return new List<FloatCoordDto>
            {
                new FloatCoordDto { x = 2, y = 10 },
                new FloatCoordDto { x = 6, y = 10 },
                new FloatCoordDto { x = 10, y = 10 },
                new FloatCoordDto { x = 14, y = 10 },
                new FloatCoordDto { x = 10, y = 7 }
            };
        }

        public void ApplyBuildingPlaced(BuildingInstanceDto b)
        {
            if (b == null || string.IsNullOrEmpty(b.instanceId)) return;
            if (_buildings.ContainsKey(b.instanceId))
            {
                _buildings[b.instanceId] = b;
                OnBuildingUpdated?.Invoke(b);
                return;
            }
            RegisterBuildingInternal(b);
            OnBuildingAdded?.Invoke(b);
        }

        public void ApplyBuildingsUpdated(BuildingsUpdatedPayload payload)
        {
            if (payload == null || payload.updated == null) return;
            foreach (var b in payload.updated)
            {
                if (b == null || string.IsNullOrEmpty(b.instanceId)) continue;
                _buildings[b.instanceId] = b;
                OnBuildingUpdated?.Invoke(b);
            }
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

        public void ApplyZoneUpdated(ZoneUpdatedPayload payload)
        {
            if (payload == null || payload.zone == null) return;
            var key = new Vector2Int(payload.zone.x, payload.zone.y);
            if (payload.removed)
                _zones.Remove(key);
            else if (InBounds(key.x, key.y))
                _zones[key] = payload.zone;
            OnZoneChanged?.Invoke(payload.zone, payload.removed);
        }

        public void ApplyUndergroundUpdated(UndergroundUpdatedPayload payload)
        {
            if (payload == null) return;
            if (payload.removed != null)
            {
                foreach (var c in payload.removed)
                    _underground.Remove(new Vector2Int(c.x, c.y));
            }
            if (payload.updated != null)
            {
                foreach (var u in payload.updated)
                {
                    if (InBounds(u.x, u.y))
                        _underground[new Vector2Int(u.x, u.y)] = u;
                }
            }
            OnUndergroundChanged?.Invoke();
        }

        public void ApplyTerrainUpdated(TerrainUpdatedPayload payload)
        {
            if (payload == null || payload.tile == null) return;
            var t = payload.tile;
            if (!InBounds(t.x, t.y)) return;
            _terrain[t.x, t.y] = string.IsNullOrEmpty(t.terrainId) ? "xter-00" : t.terrainId;
            _elevation[t.x, t.y] = t.elevation;
            OnTerrainChanged?.Invoke(t);
        }

        public void ApplyDisastersUpdated(DisastersUpdatedPayload payload)
        {
            _disasters.Clear();
            if (payload != null && payload.disasters != null)
                _disasters.AddRange(payload.disasters);
            OnDisastersChanged?.Invoke();
        }

        public void ApplyStats(CityStatsDto stats)
        {
            if (stats == null) return;
            ApplyStatsInternal(stats);
            OnStatsUpdated?.Invoke(Stats);
        }

        private void ApplyStatsInternal(CityStatsDto stats)
        {
            Stats = stats;
            if (Stats.budget == null) Stats.budget = new BudgetPolicyDto();
            _unpoweredSet.Clear();
            if (stats.unpoweredCoords != null)
            {
                foreach (var c in stats.unpoweredCoords)
                    _unpoweredSet.Add(new Vector2Int(c.x, c.y));
            }
            _wateredSet.Clear();
            if (stats.wateredCoords != null)
            {
                foreach (var c in stats.wateredCoords)
                    _wateredSet.Add(new Vector2Int(c.x, c.y));
            }
        }

        public void LoadOfflineDemoCity()
        {
            var demo = new CitySnapshotDto
            {
                cityId = "offline-preview",
                name = "云岫仙城（本地预览）",
                ownerId = "local",
                ownerName = "本地城主",
                width = 24,
                height = 24,
                charmCount = 3,
                sharedThemeId = "theme_spring_festival",
                defenseSynergy = new CityDefenseSynergyDto
                {
                    powerCoveragePct = 100,
                    waterCoveragePct = 100,
                    thunderHastePct = 18,
                    waterSlowPct = 18,
                    repairBoostPct = 15,
                    startSpiritBonus = 24,
                    maxHpBonus = 90,
                    summaryTags = new List<string> { "灵电充沛：雷塔攻速+18%", "水脉通达：寒水缓速+18%", "地标聚灵：开局灵力+24" }
                },
                milestones = new List<CityMilestoneDto>
                {
                    new CityMilestoneDto { milestoneId = "ms_power_water", title = "初通水电", description = "城池同时具备供电产出与地下供水覆盖（一次性目标，无每日任务）", completed = true, rewardSilver = 800, rewardHonor = 20 },
                    new CityMilestoneDto { milestoneId = "ms_pop_150", title = "百户云集", description = "城池人口达到 150 人", completed = true, rewardSilver = 1200, rewardHonor = 30 },
                    new CityMilestoneDto { milestoneId = "ms_landmark", title = "立城公署", description = "城内建成府衙、城主府或奇观地标", completed = true, rewardSilver = 1000, rewardHonor = 25 },
                    new CityMilestoneDto { milestoneId = "ms_trade_or_aid", title = "四海睦邻", description = "完成任意一次跨城商贸、邻城驰援或串门贴招财符", completed = false, rewardSilver = 1500, rewardHonor = 40 },
                    new CityMilestoneDto { milestoneId = "ms_first_defense", title = "护城初捷", description = "参与一次协同守城或攻防演武并取胜", completed = false, rewardSilver = 2000, rewardHonor = 60 },
                    new CityMilestoneDto { milestoneId = "ms_prosperity_3", title = "三阶仙城", description = "城池繁荣度晋升至 Lv.3 以上", completed = false, rewardSilver = 2500, rewardHonor = 80 },
                },
                stats = new CityStatsDto
                {
                    treasury = 50000,
                    population = 560,
                    powerProduced = 60,
                    powerDemand = 34,
                    waterProduced = 60,
                    waterDemand = 24,
                    gameYear = 1950,
                    gameMonth = 3,
                    onlinePlayers = 1,
                    rciR = 65,
                    rciC = 48,
                    rciI = 52,
                    budget = new BudgetPolicyDto { taxResidential = 7, taxCommercial = 7, taxIndustrial = 7, fundingServices = 100, fundingTransport = 100 }
                }
            };

            for (int x = 0; x < 24; x++)
            {
                demo.terrainOverrides.Add(new TileCellDto { x = x, y = 20, terrainId = "xter-10", elevation = 0 });
                demo.terrainOverrides.Add(new TileCellDto { x = x, y = 21, terrainId = "xter-10", elevation = 0 });
            }
            demo.zones.Add(new ZoneCellDto { x = 8, y = 11, zoneId = "zone-residential-light" });
            demo.zones.Add(new ZoneCellDto { x = 12, y = 11, zoneId = "zone-commercial-light" });
            demo.zones.Add(new ZoneCellDto { x = 13, y = 11, zoneId = "zone-industrial-light" });

            for (int y = 9; y <= 19; y++)
                demo.underground.Add(new UndergroundCellDto { x = 14, y = y, assetId = "xund-11", watered = true });
            for (int x = 7; x <= 14; x++)
                demo.underground.Add(new UndergroundCellDto { x = x, y = 9, assetId = x == 14 ? "xund-17" : "xund-10", watered = true });

            for (int x = 6; x <= 15; x++)
                for (int y = 8; y <= 11; y++)
                    demo.stats.wateredCoords.Add(new CoordDto { x = x, y = y });
            demo.stats.wateredTileCount = demo.stats.wateredCoords.Count;
            demo.stats.unpoweredCoords.Add(new CoordDto { x = 6, y = 11 });
            demo.stats.unpoweredCount = 1;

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
                    ownerName = "本地城主",
                    powered = !(x == 6 && y == 11),
                    watered = true
                });
            }

            for (int x = 5; x <= 16; x++) Add(x == 10 ? "xbld-2b" : "xbld-1d", x, 10);
            for (int y = 9; y <= 13; y++) if (y != 10) Add("xbld-1e", 10, y);
            Add("xbld-d0", 9, 6, 3, 3);
            Add("xbld-f3", 6, 7, 2, 2);
            Add("xbld-c8", 14, 7);
            Add("xbld-0e", 13, 7);
            Add("xbld-0e", 12, 7);
            Add("xbld-0e", 8, 7);
            Add("xbld-70", 6, 11);
            Add("xbld-71", 7, 11);
            Add("xbld-7c", 11, 11);
            Add("xbld-dc", 14, 19);
            Add("xbld-0d", 9, 11);
            Add("xbld-06", 4, 6);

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
