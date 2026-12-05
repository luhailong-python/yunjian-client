using System.Collections.Generic;
using UnityEngine;
using Yunjian.Core;
using Yunjian.Network;

namespace Yunjian.World
{
    /// <summary>
    /// 实时多人守城/演武战局 2.5D 等距渲染器（对象池零 GC 友好，适配 WebGL / 微信小游戏）。
    /// 直接将 Codex 交付的 3 类阵塔图标与 3 类双帧行进妖魔（小妖/石傀/妖将）叠加在真实城池等距网格上。
    /// </summary>
    public class DefenseBattleRenderer : MonoBehaviour
    {
        private CityMapState _mapState;
        private Transform _towersRoot;
        private Transform _enemiesRoot;
        private Transform _fxRoot;

        private readonly List<SpriteRenderer> _towerPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _enemyPool = new List<SpriteRenderer>();
        private readonly List<LineRenderer> _beamPool = new List<LineRenderer>();
        private readonly List<float> _beamTimers = new List<float>();

        private BattleStateSnapshotDto _lastState;
        private Sprite _twThunder, _twWater, _twFire;
        private Sprite _imp0, _imp1, _golem0, _golem1, _boss0, _boss1;
        private Material _beamMat;
        private float _frameTimer;
        private int _walkFrame;

        public void Initialize(CityMapState mapState)
        {
            _mapState = mapState;
            _towersRoot = CreateLayer("DefenseTowersLayer");
            _enemiesRoot = CreateLayer("DefenseEnemiesLayer");
            _fxRoot = CreateLayer("DefenseEffectsLayer");

            _twThunder = ArtCatalog.Instance.LoadUiSprite("def_tower_thunder");
            _twWater = ArtCatalog.Instance.LoadUiSprite("def_tower_water");
            _twFire = ArtCatalog.Instance.LoadUiSprite("def_tower_fire");
            _imp0 = ArtCatalog.Instance.LoadWorldSprite("enemy_imp_01");
            _imp1 = ArtCatalog.Instance.LoadWorldSprite("enemy_imp_02");
            _golem0 = ArtCatalog.Instance.LoadWorldSprite("enemy_golem_01");
            _golem1 = ArtCatalog.Instance.LoadWorldSprite("enemy_golem_02");
            _boss0 = ArtCatalog.Instance.LoadWorldSprite("enemy_boss_01");
            _boss1 = ArtCatalog.Instance.LoadWorldSprite("enemy_boss_02");

            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            if (shader != null) _beamMat = new Material(shader);
        }

        private Transform CreateLayer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        public void ClearBattleVisuals()
        {
            _lastState = null;
            foreach (var sr in _towerPool) if (sr != null) sr.enabled = false;
            foreach (var sr in _enemyPool) if (sr != null) sr.enabled = false;
            for (int i = 0; i < _beamPool.Count; i++)
            {
                if (_beamPool[i] != null) _beamPool[i].enabled = false;
                _beamTimers[i] = 0f;
            }
        }

        public void ApplyBattleState(BattleStateSnapshotDto state)
        {
            _lastState = state;
            if (state == null)
            {
                ClearBattleVisuals();
                return;
            }
            RenderTowers(state.towers);
            RenderEnemies(state.enemies);
            SpawnEffects(state.effects);
        }

        private void Update()
        {
            // 敌军 2 帧行进动画切换
            _frameTimer += Time.deltaTime;
            if (_frameTimer >= 0.24f)
            {
                _frameTimer = 0f;
                _walkFrame = 1 - _walkFrame;
                if (_lastState != null) RenderEnemies(_lastState.enemies);
            }

            // 衰减并隐藏攻击光束
            for (int i = 0; i < _beamTimers.Count; i++)
            {
                if (_beamTimers[i] > 0f)
                {
                    _beamTimers[i] -= Time.deltaTime;
                    if (_beamTimers[i] <= 0f && _beamPool[i] != null)
                        _beamPool[i].enabled = false;
                }
            }
        }

        private void RenderTowers(List<DefenseTowerDto> towers)
        {
            int count = towers != null ? towers.Count : 0;
            while (_towerPool.Count < count)
            {
                var go = new GameObject("DefTower_" + _towerPool.Count);
                go.transform.SetParent(_towersRoot, false);
                _towerPool.Add(go.AddComponent<SpriteRenderer>());
            }
            for (int i = 0; i < _towerPool.Count; i++)
            {
                var sr = _towerPool[i];
                if (sr == null) continue;
                bool active = i < count;
                sr.enabled = active;
                if (!active) continue;

                var tw = towers[i];
                sr.sprite = tw.kind == "water" ? _twWater : (tw.kind == "fire" ? _twFire : _twThunder);
                int elev = _mapState != null ? _mapState.GetElevation(tw.x, tw.y) : 0;
                sr.transform.position = IsometricGrid.GridToWorld(tw.x, tw.y, elev) + new Vector3(0f, 0.35f, 0f);
                float sc = 0.34f + 0.05f * Mathf.Clamp(tw.level - 1, 0, 2);
                sr.transform.localScale = new Vector3(sc, sc, 1f);
                sr.sortingOrder = IsometricGrid.ComputeSortingOrder(tw.x, tw.y, 1, 1, 14);
                sr.color = tw.level >= 3 ? new Color(1f, 0.96f, 0.72f, 1f) : Color.white;
            }
        }

        private void RenderEnemies(List<DefenseEnemyDto> enemies)
        {
            int count = enemies != null ? enemies.Count : 0;
            while (_enemyPool.Count < count)
            {
                var go = new GameObject("DefEnemy_" + _enemyPool.Count);
                go.transform.SetParent(_enemiesRoot, false);
                _enemyPool.Add(go.AddComponent<SpriteRenderer>());
            }
            for (int i = 0; i < _enemyPool.Count; i++)
            {
                var sr = _enemyPool[i];
                if (sr == null) continue;
                bool active = i < count;
                sr.enabled = active;
                if (!active) continue;

                var en = enemies[i];
                bool odd = ((_walkFrame + i) & 1) == 1;
                if (en.kind == "boss") sr.sprite = odd && _boss1 != null ? _boss1 : _boss0;
                else if (en.kind == "golem") sr.sprite = odd && _golem1 != null ? _golem1 : _golem0;
                else sr.sprite = odd && _imp1 != null ? _imp1 : _imp0;

                int gx = Mathf.RoundToInt(en.x);
                int gy = Mathf.RoundToInt(en.y);
                int elev = _mapState != null && _mapState.InBounds(gx, gy) ? _mapState.GetElevation(gx, gy) : 0;
                Vector3 wp = GridFloatToWorld(en.x, en.y, elev);
                sr.transform.position = wp;
                float sc = en.kind == "boss" ? 0.95f : (en.kind == "golem" ? 0.78f : 0.64f);
                sr.transform.localScale = new Vector3(sc, sc, 1f);
                sr.sortingOrder = IsometricGrid.ComputeSortingOrder(gx, gy, 1, 1, 18);
                sr.color = en.slowed ? new Color(0.62f, 0.90f, 1f, 1f) : Color.white;
            }
        }

        private void SpawnEffects(List<AttackEffectDto> effects)
        {
            if (effects == null || effects.Count == 0) return;
            for (int i = 0; i < effects.Count && i < 12; i++)
            {
                var fx = effects[i];
                var lr = AcquireBeam();
                if (lr == null) continue;
                Vector3 p0 = GridFloatToWorld(fx.fromX, fx.fromY, 0) + new Vector3(0f, 0.45f, 0f);
                Vector3 p1 = GridFloatToWorld(fx.toX, fx.toY, 0) + new Vector3(0f, 0.35f, 0f);
                if (fx.kind == "shield" || fx.kind == "repair" || fx.kind == "reinforce")
                {
                    p0 += new Vector3(-0.7f, 0.4f, 0f);
                    p1 += new Vector3(0.7f, 0.4f, 0f);
                }
                lr.positionCount = 2;
                lr.SetPosition(0, p0);
                lr.SetPosition(1, p1);
                Color col = fx.kind == "water" ? new Color(0.32f, 0.85f, 1f, 0.92f)
                    : (fx.kind == "fire" ? new Color(1f, 0.42f, 0.14f, 0.95f)
                    : (fx.kind == "combo_shock" ? new Color(0.45f, 0.98f, 1f, 1f)
                    : (fx.kind == "combo_scorch" ? new Color(1f, 0.62f, 0.12f, 1f)
                    : (fx.kind == "repair" || fx.kind == "shield" ? new Color(0.35f, 0.96f, 0.62f, 0.95f)
                    : new Color(1f, 0.92f, 0.32f, 0.95f)))));
                lr.startWidth = (fx.kind == "combo_shock" || fx.kind == "combo_scorch") ? 0.18f : 0.11f;
                lr.endWidth = (fx.kind == "combo_shock" || fx.kind == "combo_scorch") ? 0.09f : 0.05f;
                lr.startColor = col;
                lr.endColor = col;
                lr.enabled = true;

                // 实机打击音效与世界飘字（水雷感电/水火灼烧/抢修回血）
                if (YunjianAudioAndFeedback.Instance != null)
                {
                    YunjianAudioAndFeedback.Instance.PlayBattleEffectSfx(fx.kind);
                    if (fx.kind == "combo_shock")
                        YunjianAudioAndFeedback.Instance.SpawnWorldFloatText(p1, $"感电 -{fx.damage}", new Color(0.55f, 1f, 1f, 1f), 0.95f, 0.13f);
                    else if (fx.kind == "combo_scorch")
                        YunjianAudioAndFeedback.Instance.SpawnWorldFloatText(p1, $"灼烧 -{fx.damage}", new Color(1f, 0.65f, 0.18f, 1f), 0.95f, 0.13f);
                    else if (fx.kind == "repair" && fx.damage > 0)
                        YunjianAudioAndFeedback.Instance.SpawnWorldFloatText(p1, $"+{fx.damage} 城防", new Color(0.35f, 1f, 0.65f, 1f), 1.0f, 0.12f);
                    else if (fx.damage >= 45 && i < 3)
                        YunjianAudioAndFeedback.Instance.SpawnWorldFloatText(p1, $"-{fx.damage}", new Color(1f, 0.94f, 0.55f, 0.95f), 0.65f, 0.10f);
                }
            }
        }

        private LineRenderer AcquireBeam()
        {
            for (int i = 0; i < _beamTimers.Count; i++)
            {
                if (_beamTimers[i] <= 0f)
                {
                    _beamTimers[i] = 0.22f;
                    return _beamPool[i];
                }
            }
            var go = new GameObject("DefBeam_" + _beamPool.Count);
            go.transform.SetParent(_fxRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.startWidth = 0.11f;
            lr.endWidth = 0.05f;
            lr.sortingOrder = 22000;
            if (_beamMat != null) lr.material = _beamMat;
            _beamPool.Add(lr);
            _beamTimers.Add(0.22f);
            return lr;
        }

        private static Vector3 GridFloatToWorld(float gx, float gy, int elevation)
        {
            float wx = (gx - gy) * 1.0f;
            float wy = -(gx + gy) * 0.5f + elevation * 0.75f;
            return new Vector3(wx, wy, 0f);
        }
    }
}
