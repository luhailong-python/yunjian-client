using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Yunjian.Network
{
    /// <summary>
    /// 独立实时多人守城/演武战服客户端（直连 go/defense_node，兼容 PC/Android/iOS/WebGL/微信小游戏）。
    /// 同步内置离线演练模式，未启战服时也可完整体验协同守城与城主攻防演武全部 UI 与动画。
    /// </summary>
    public class DefenseNetClient : MonoBehaviour
    {
        public string defenseBaseUrl = "http://127.0.0.1:18081";

        public string CurrentRoomId { get; private set; }
        public string LocalPlayerId { get; private set; } = "local";
        public string LocalPlayerName { get; private set; } = "本地城主";
        public string LocalAvatarId { get; private set; } = "avatar_01";
        public string LocalTeam { get; private set; } = "defender";
        public bool IsOnline => _transport != null && _transport.IsConnected;
        public bool IsOfflineSim { get; private set; }
        public bool IsInBattle => IsOnline || IsOfflineSim;
        public BattleStateSnapshotDto LastState { get; private set; }

        public event Action<BattleStateSnapshotDto> OnBattleState;
        public event Action<MatchResultEventDto> OnMatchResult;
        public event Action<QuickEmotePayload> OnEmoteReceived;
        public event Action<string> OnBattleError;
        public event Action<string> OnStatusChanged;

        private WebSocketTransport _transport;
        private string _authToken;
        private long _seq;

        // 离线单机演示战局状态（无需启服也能立即试玩协同守城与 PvP 演武）
        private float _offlineAcc;
        private float _offlineSpawnAcc;
        private int _offlineSeq = 1;
        private readonly Queue<string> _offlineSpawns = new Queue<string>();
        private readonly Dictionary<string, float> _offlineTowerCd = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _offlineSlow = new Dictionary<string, float>();

        private void Awake()
        {
            _transport = new WebSocketTransport();
            _transport.OnOpen += () => OnStatusChanged?.Invoke($"已连接独立战服房间 {CurrentRoomId}");
            _transport.OnMessage += HandleWsMessage;
            _transport.OnError += err => { OnStatusChanged?.Invoke("战服连接异常：" + err); OnBattleError?.Invoke(err); };
            _transport.OnClose += reason => OnStatusChanged?.Invoke("已退出战局：" + reason);
        }

        private void Update()
        {
            _transport?.Pump();
            if (IsOfflineSim && LastState != null && LastState.status == "running")
            {
                StepOfflineBattle(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            _transport?.Dispose();
        }

        public void ConfigureIdentity(string baseUrl, string token, string playerId, string nickname, string avatarId)
        {
            if (!string.IsNullOrWhiteSpace(baseUrl)) defenseBaseUrl = baseUrl.TrimEnd('/');
            _authToken = token;
            if (!string.IsNullOrEmpty(playerId)) LocalPlayerId = playerId;
            if (!string.IsNullOrEmpty(nickname)) LocalPlayerName = nickname;
            if (!string.IsNullOrEmpty(avatarId)) LocalAvatarId = avatarId;
        }

        public void ListRooms(Action<ListDefenseRoomsResponse> cb)
        {
            StartCoroutine(GetJson<ListDefenseRoomsResponse>("/api/v1/defense/rooms", cb));
        }

        public void LookupRoomByCode(string inviteCode, Action<ListDefenseRoomsResponse> cb)
        {
            string code = string.IsNullOrWhiteSpace(inviteCode) ? "" : inviteCode.Trim().ToUpperInvariant();
            StartCoroutine(GetJson<ListDefenseRoomsResponse>("/api/v1/defense/rooms?code=" + UnityWebRequest.EscapeURL(code), cb));
        }

        public void CreateRoom(CreateDefenseRoomRequest req, Action<CreateDefenseRoomResponse> cb)
        {
            StartCoroutine(PostJson<CreateDefenseRoomRequest, CreateDefenseRoomResponse>("/api/v1/defense/rooms", req, cb));
        }

        public void ConnectRoom(string roomId, string wsUrl, string team = "defender", string sharedThemeId = "")
        {
            IsOfflineSim = false;
            CurrentRoomId = roomId;
            LocalTeam = string.IsNullOrEmpty(team) ? "defender" : team;
            string url = string.IsNullOrEmpty(wsUrl) ? BuildDefaultWsUrl(defenseBaseUrl) : wsUrl;
            string sep = url.Contains("?") ? "&" : "?";
            url = $"{url}{sep}token={UnityWebRequest.EscapeURL(_authToken ?? "")}&roomId={UnityWebRequest.EscapeURL(roomId)}&team={UnityWebRequest.EscapeURL(LocalTeam)}";
            if (!string.IsNullOrEmpty(sharedThemeId))
                url += $"&sharedTheme={UnityWebRequest.EscapeURL(sharedThemeId)}";
            OnStatusChanged?.Invoke($"正在接入独立战服房间 {roomId}...");
            _transport.Connect(url);
        }

        public void LeaveBattle()
        {
            IsOfflineSim = false;
            _transport?.Close();
            CurrentRoomId = null;
            LastState = null;
            _offlineSpawns.Clear();
            _offlineTowerCd.Clear();
            _offlineSlow.Clear();
        }

        public void SendPlaceTower(string kind, int x, int y)
        {
            if (IsOnline)
            {
                SendEnvelope("place_tower", new PlaceTowerPayload { kind = kind, x = x, y = y });
                return;
            }
            if (IsOfflineSim && LastState != null)
            {
                OfflinePlaceTower(kind, x, y);
            }
        }

        public void SendCastSkill(string skill, int x = 0, int y = 0)
        {
            if (IsOnline)
            {
                SendEnvelope("cast_skill", new CastSkillPayload { skill = skill, x = x, y = y });
                return;
            }
            if (IsOfflineSim && LastState != null)
            {
                OfflineCastSkill(skill);
            }
        }

        public void SendDispatchAssault(string kind, int count = 1)
        {
            if (IsOnline)
            {
                SendEnvelope("dispatch_assault", new DispatchAssaultPayload { kind = kind, count = count });
                return;
            }
            if (IsOfflineSim && LastState != null)
            {
                OfflineDispatchAssault(kind, count);
            }
        }

        public void SendSwitchTeam(string team)
        {
            LocalTeam = team;
            if (IsOnline)
            {
                SendEnvelope("switch_team", new SwitchTeamPayload { team = team });
                return;
            }
            if (IsOfflineSim && LastState != null && LastState.players.Count > 0)
            {
                LastState.players[0].team = team;
                OnBattleState?.Invoke(LastState);
            }
        }

        public void SendChooseBlessing(string blessingId)
        {
            if (IsOnline)
            {
                SendEnvelope("choose_blessing", new ChooseBlessingPayload { blessingId = blessingId });
                return;
            }
            if (IsOfflineSim && LastState != null && LastState.pendingBlessings != null && LastState.pendingBlessings.Count > 0)
            {
                if (!LastState.activeBlessings.Contains(blessingId)) LastState.activeBlessings.Add(blessingId);
                if (blessingId == "spirit_spring" && LastState.players.Count > 0)
                    LastState.players[0].spirit = Mathf.Min(400, LastState.players[0].spirit + 45);
                else if (blessingId == "jade_bastion")
                    LastState.cityHp = Mathf.Min(LastState.maxCityHp, LastState.cityHp + 55);
                LastState.pendingBlessings.Clear();
                LastState.currentWave++;
                EnqueueOfflineWave(LastState.currentWave);
                OnBattleState?.Invoke(LastState);
            }
        }

        public void SendRerollBlessing(bool usedAdFreeCard = false)
        {
            if (IsOnline)
            {
                SendEnvelope("reroll_blessing", new RerollBlessingPayload { usedAdFreeCard = usedAdFreeCard });
                return;
            }
            if (IsOfflineSim && LastState != null && LastState.blessingRerollsLeft > 0 && LastState.pendingBlessings.Count > 0)
            {
                LastState.blessingRerollsLeft--;
                OfferOfflineBlessings(true);
                OnBattleState?.Invoke(LastState);
            }
        }

        public void SendSkipBlessing()
        {
            if (IsOnline)
            {
                SendEnvelope("skip_blessing", new ChooseBlessingPayload { blessingId = "" });
                return;
            }
            if (IsOfflineSim && LastState != null && LastState.pendingBlessings.Count > 0)
            {
                LastState.pendingBlessings.Clear();
                if (LastState.players.Count > 0)
                    LastState.players[0].spirit = Mathf.Min(400, LastState.players[0].spirit + 35);
                LastState.currentWave++;
                EnqueueOfflineWave(LastState.currentWave);
                OnBattleState?.Invoke(LastState);
            }
        }

        public void SendQuickEmote(string emoteId)
        {
            if (IsOnline)
            {
                SendEnvelope("send_emote", new QuickEmotePayload { emoteId = emoteId });
                return;
            }
            OnEmoteReceived?.Invoke(new QuickEmotePayload
            {
                senderId = LocalPlayerId,
                senderName = LocalPlayerName,
                avatarId = LocalAvatarId,
                emoteId = emoteId,
                label = emoteId == "thunder_water" ? "水雷联动，天劫退散！" : (emoteId == "cheer" ? "稳住阵脚，齐心守城！" : "招财进宝，岁岁长安！")
            });
        }

        public void SendWithdrawEndless()
        {
            if (IsOnline)
            {
                SendEnvelope("withdraw_endless", new ChooseBlessingPayload { blessingId = "" });
                return;
            }
            if (IsOfflineSim && LastState != null && LastState.mode == "endless_wave")
                FinishOfflineMatch(true);
        }

        // =================== 本地离线演示模式（未启动 defense_node 时也可完整演练） ===================

        public void StartOfflineDemoBattle(string mode, string cityId, string cityName, List<FloatCoordDto> roadPath, string team = "defender", string roomAffix = "normal")
        {
            _transport?.Close();
            IsOfflineSim = true;
            CurrentRoomId = "offline-battle";
            LocalTeam = mode == "pvp_duel" ? team : "defender";
            _offlineAcc = 0f;
            _offlineSpawnAcc = 0f;
            _offlineSpawns.Clear();
            _offlineTowerCd.Clear();
            _offlineSlow.Clear();

            LastState = new BattleStateSnapshotDto
            {
                roomId = CurrentRoomId,
                inviteCode = "YJDEMO",
                mode = mode,
                roomAffix = roomAffix,
                roomAffixLabel = roomAffix == "wealth_rain" ? "招财天降" : (roomAffix == "thunder_storm" ? "天雷劫域" : "风调雨顺"),
                cityId = cityId,
                cityName = cityName,
                sharedThemeId = "theme_spring_festival",
                sharedThemeBy = LocalPlayerName,
                status = "running",
                currentWave = 1,
                maxWaves = mode == "pvp_duel" ? 1 : (mode == "endless_wave" ? 99 : 3),
                remainingSeconds = mode == "pvp_duel" ? 60 : (mode == "endless_wave" ? 600 : 120),
                cityHp = 260,
                maxCityHp = 260,
                blessingRerollsLeft = mode == "pvp_duel" ? 0 : (mode == "endless_wave" ? 2 : 1),
                synergySummary = mode == "pvp_duel"
                    ? new List<string> { "演武公平归一化：攻防数值完全平衡" }
                    : new List<string> { "城池电厂：雷塔攻速+14%", "城池水脉：寒水减速+14%", "市政地标：开局灵力+24" },
                roadPath = roadPath ?? new List<FloatCoordDto>
                {
                    new FloatCoordDto { x = 4, y = 10 },
                    new FloatCoordDto { x = 10, y = 10 },
                    new FloatCoordDto { x = 14, y = 10 },
                    new FloatCoordDto { x = 10, y = 7 }
                },
                players = new List<DefensePlayerDto>
                {
                    new DefensePlayerDto { playerId = LocalPlayerId, nickname = LocalPlayerName, avatarId = LocalAvatarId, team = LocalTeam, spirit = 180, isCommander = true },
                    new DefensePlayerDto { playerId = "ai_partner", nickname = mode == "pvp_duel" ? "演武对手·张角" : "联防队友·赵云", avatarId = mode == "pvp_duel" ? "avatar_08" : "avatar_07", team = mode == "pvp_duel" ? (LocalTeam == "defender" ? "attacker" : "defender") : "defender", spirit = 150, isCommander = false }
                }
            };
            if (mode == "coop_wave" || mode == "endless_wave")
            {
                EnqueueOfflineWave(1);
            }
            else if (LocalTeam == "attacker")
            {
                // 玩家扮演攻城方时，守方自动预置 2 座演武防塔增加博弈感
                LastState.towers.Add(new DefenseTowerDto { towerId = "ai_tw1", kind = "thunder", x = 8, y = 9, level = 1, ownerId = "ai_partner", ownerName = "守城方" });
                LastState.towers.Add(new DefenseTowerDto { towerId = "ai_tw2", kind = "water", x = 11, y = 11, level = 1, ownerId = "ai_partner", ownerName = "守城方" });
            }
            else
            {
                _offlineSpawns.Enqueue("imp");
                _offlineSpawns.Enqueue("imp");
                _offlineSpawns.Enqueue("golem");
            }
            OnStatusChanged?.Invoke(mode == "pvp_duel" ? "离线演武实战进行中" : "离线天劫妖潮联防进行中");
            OnBattleState?.Invoke(LastState);
        }

        private void EnqueueOfflineWave(int wave)
        {
            for (int i = 0; i < 4 + wave; i++) _offlineSpawns.Enqueue("imp");
            if (wave >= 2) { _offlineSpawns.Enqueue("golem"); _offlineSpawns.Enqueue("golem"); }
            if (wave >= 3) _offlineSpawns.Enqueue("boss");
        }

        private void OfflinePlaceTower(string kind, int x, int y)
        {
            var pl = LastState.players[0];
            if (pl.team != "defender") { OnBattleError?.Invoke("当前为攻城方，请使用底部派兵按钮进攻！"); return; }
            int cost = kind == "water" ? 35 : (kind == "fire" ? 45 : 40);
            if (pl.spirit < cost) { OnBattleError?.Invoke($"灵力不足（需要 {cost}）"); return; }
            foreach (var t in LastState.towers)
            {
                if (t.x == x && t.y == y)
                {
                    if (t.level < 3) { pl.spirit -= cost; t.level++; OnBattleState?.Invoke(LastState); }
                    return;
                }
            }
            pl.spirit -= cost;
            LastState.towers.Add(new DefenseTowerDto { towerId = "off_tw_" + (_offlineSeq++), kind = kind, x = x, y = y, level = 1, ownerId = pl.playerId, ownerName = pl.nickname });
            OnBattleState?.Invoke(LastState);
        }

        private void OfflineCastSkill(string skill)
        {
            var pl = LastState.players[0];
            if (pl.team != "defender") { OnBattleError?.Invoke("仅守城阵营可施放护城阵法"); return; }
            if (skill == "shield" && pl.spirit >= 35) { pl.spirit -= 35; LastState.shieldSeconds = 6; }
            else if (skill == "repair" && pl.spirit >= 40) { pl.spirit -= 40; LastState.cityHp = Mathf.Min(LastState.maxCityHp, LastState.cityHp + 60); }
            else if (skill == "reinforce" && pl.spirit >= 30) { pl.spirit -= 30; LastState.reinforceSeconds = 6; pl.spirit += 25; }
            else { OnBattleError?.Invoke("灵力不足"); return; }
            OnBattleState?.Invoke(LastState);
        }

        private void OfflineDispatchAssault(string kind, int count)
        {
            var pl = LastState.players[0];
            if (pl.team != "attacker") { OnBattleError?.Invoke("仅攻城阵营可调遣妖军"); return; }
            int cost = kind == "boss" ? 85 : (kind == "golem" ? 42 : 22 * Mathf.Max(1, count));
            if (pl.spirit < cost) { OnBattleError?.Invoke($"妖力不足（需要 {cost}）"); return; }
            pl.spirit -= cost;
            for (int i = 0; i < (kind == "imp" ? Mathf.Clamp(count, 1, 3) : 1); i++) _offlineSpawns.Enqueue(kind);
            OnBattleState?.Invoke(LastState);
        }

        private void StepOfflineBattle(float dt)
        {
            _offlineAcc += dt;
            _offlineSpawnAcc += dt;
            if (_offlineSpawnAcc >= 0.7f && _offlineSpawns.Count > 0)
            {
                _offlineSpawnAcc = 0f;
                string kind = _offlineSpawns.Dequeue();
                int hp = kind == "boss" ? 560 : (kind == "golem" ? 210 : 75);
                var start = LastState.roadPath[0];
                LastState.enemies.Add(new DefenseEnemyDto { enemyId = "oe_" + (_offlineSeq++), kind = kind, x = start.x, y = start.y, hp = hp, maxHp = hp, pathIndex = 0 });
            }

            // 防塔攻击
            LastState.effects.Clear();
            float speedMult = LastState.reinforceSeconds > 0 ? 1.4f : 1f;
            foreach (var tw in LastState.towers)
            {
                _offlineTowerCd.TryGetValue(tw.towerId, out float cd);
                cd -= dt * speedMult;
                if (cd <= 0f)
                {
                    DefenseEnemyDto tgt = null;
                    float range = tw.kind == "thunder" ? 4.6f : 3.9f;
                    foreach (var en in LastState.enemies)
                    {
                        if (en.hp <= 0) continue;
                        if (Vector2.Distance(new Vector2(tw.x, tw.y), new Vector2(en.x, en.y)) <= range) { tgt = en; break; }
                    }
                    if (tgt != null)
                    {
                        int dmg = Mathf.RoundToInt((tw.kind == "thunder" ? 45 : (tw.kind == "fire" ? 28 : 18)) * (1f + 0.35f * (tw.level - 1)));
                        cd = tw.kind == "thunder" ? 0.68f : 1.0f;
                        string fxKind = tw.kind;
                        if (tw.kind == "thunder" && tgt.slowed)
                        {
                            dmg = Mathf.RoundToInt(dmg * (LastState.activeBlessings.Contains("thunder_chain") ? 1.6f : 1.35f));
                            fxKind = "combo_shock";
                            LastState.comboCount++;
                        }
                        if (tw.kind == "fire" || tw.kind == "water")
                        {
                            bool scorch = false;
                            foreach (var en in LastState.enemies)
                            {
                                if (en.hp > 0 && Vector2.Distance(new Vector2(en.x, en.y), new Vector2(tgt.x, tgt.y)) <= 1.9f)
                                {
                                    int hit = dmg;
                                    if (tw.kind == "fire" && en.slowed) { hit = Mathf.RoundToInt(hit * 1.25f); scorch = true; }
                                    en.hp -= hit;
                                    if (tw.kind == "water") { en.slowed = true; _offlineSlow[en.enemyId] = 2.6f; }
                                }
                            }
                            if (scorch) { fxKind = "combo_scorch"; LastState.comboCount++; }
                        }
                        else tgt.hp -= dmg;
                        LastState.effects.Add(new AttackEffectDto { kind = fxKind, fromX = tw.x, fromY = tw.y, toX = tgt.x, toY = tgt.y, damage = dmg });
                    }
                }
                _offlineTowerCd[tw.towerId] = cd;
            }

            // 推进敌军与清理阵亡
            for (int i = LastState.enemies.Count - 1; i >= 0; i--)
            {
                var e = LastState.enemies[i];
                if (e.hp <= 0)
                {
                    LastState.totalKills++;
                    if (LastState.players[0].team == "defender") LastState.players[0].spirit = Mathf.Min(400, LastState.players[0].spirit + 16);
                    LastState.enemies.RemoveAt(i);
                    continue;
                }
                if (_offlineSlow.TryGetValue(e.enemyId, out float sl) && sl > 0f) { sl -= dt; _offlineSlow[e.enemyId] = sl; e.slowed = sl > 0f; }
                float spd = (e.kind == "imp" ? 2.1f : (e.kind == "golem" ? 1.1f : 0.85f)) * (e.slowed ? 0.55f : 1f);
                if (e.pathIndex < LastState.roadPath.Count - 1)
                {
                    var next = LastState.roadPath[e.pathIndex + 1];
                    Vector2 cur = new Vector2(e.x, e.y);
                    Vector2 dst = new Vector2(next.x, next.y);
                    Vector2 moved = Vector2.MoveTowards(cur, dst, spd * dt);
                    e.x = moved.x; e.y = moved.y;
                    if (Vector2.Distance(moved, dst) < 0.08f) e.pathIndex++;
                }
                if (e.pathIndex >= LastState.roadPath.Count - 1)
                {
                    int coreDmg = e.kind == "boss" ? 35 : (e.kind == "golem" ? 16 : 6);
                    if (LastState.shieldSeconds > 0) coreDmg = Mathf.Max(1, coreDmg / 2);
                    LastState.cityHp = Mathf.Max(0, LastState.cityHp - coreDmg);
                    LastState.enemies.RemoveAt(i);
                    if (LastState.cityHp <= 0) { FinishOfflineMatch(false); return; }
                }
            }

            if (_offlineAcc >= 1f)
            {
                _offlineAcc -= 1f;
                LastState.remainingSeconds = Mathf.Max(0, LastState.remainingSeconds - 1);
                if (LastState.shieldSeconds > 0) LastState.shieldSeconds--;
                if (LastState.reinforceSeconds > 0) LastState.reinforceSeconds--;
                LastState.players[0].spirit = Mathf.Min(400, LastState.players[0].spirit + (LocalTeam == "attacker" ? 12 : 8));

                if (LastState.mode == "pvp_duel" && LocalTeam == "defender" && LastState.remainingSeconds % 8 == 0)
                {
                    _offlineSpawns.Enqueue("imp");
                    _offlineSpawns.Enqueue("golem");
                }
                if ((LastState.mode == "coop_wave" || LastState.mode == "endless_wave") && _offlineSpawns.Count == 0 && LastState.enemies.Count == 0)
                {
                    if (LastState.currentWave >= LastState.maxWaves) { FinishOfflineMatch(true); return; }
                    if (LastState.pendingBlessings.Count == 0)
                    {
                        OfferOfflineBlessings(false);
                    }
                }
                if (LastState.mode == "pvp_duel" && LastState.remainingSeconds <= 0) { FinishOfflineMatch(true); return; }
            }
            OnBattleState?.Invoke(LastState);
        }

        private void OfferOfflineBlessings(bool alt)
        {
            LastState.pendingBlessings.Clear();
            if (!alt)
            {
                LastState.pendingBlessings.Add(new BlessingOptionDto { blessingId = "thunder_chain", title = "五雷引电", description = "雷霆阵塔命中寒水减速目标时，感电爆伤提升至 +60%" });
                LastState.pendingBlessings.Add(new BlessingOptionDto { blessingId = "spirit_spring", title = "灵泉涌动", description = "立即回复 45 灵力，畅快连造高阶阵塔" });
            }
            else
            {
                LastState.pendingBlessings.Add(new BlessingOptionDto { blessingId = "jade_bastion", title = "玄玉护城", description = "立即修复城防 55 耐久并强化护城结界" });
                LastState.pendingBlessings.Add(new BlessingOptionDto { blessingId = "fortune_gold", title = "招财纳吉", description = "本局战后国库赏银与荣誉额外 +20%" });
            }
        }

        private void FinishOfflineMatch(bool defenderWin)
        {
            LastState.status = "finished";
            OnBattleState?.Invoke(LastState);
            OnMatchResult?.Invoke(new MatchResultEventDto
            {
                matchId = "offline_match",
                roomId = CurrentRoomId,
                mode = LastState.mode,
                cityId = LastState.cityId,
                defenderVictory = defenderWin,
                winnerTeam = defenderWin ? "defender" : "attacker",
                wavesCleared = LastState.currentWave,
                totalKills = LastState.totalKills,
                rewardSilver = defenderWin ? 3600 : 1200,
                rewardHonor = defenderWin ? 120 : 40,
                summaryText = defenderWin
                    ? $"【{LastState.cityName}】护城大阵大捷！击退 {LastState.totalKills} 名妖魔，国库获赏 3,600 两！"
                    : $"【{LastState.cityName}】防线暂破，攻方获胜！已发放修缮补给 1,200 两。"
            });
        }

        private void SendEnvelope<T>(string type, T payload)
        {
            if (!IsOnline) return;
            var env = new DefenseWsEnvelope
            {
                type = type,
                seq = ++_seq,
                roomId = CurrentRoomId,
                payloadJson = JsonUtility.ToJson(payload)
            };
            _transport.SendText(JsonUtility.ToJson(env));
        }

        private void HandleWsMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            var env = JsonUtility.FromJson<DefenseWsEnvelope>(raw);
            if (env == null || string.IsNullOrEmpty(env.type)) return;
            switch (env.type)
            {
                case "battle_state":
                    var st = JsonUtility.FromJson<BattleStateSnapshotDto>(env.payloadJson);
                    if (st != null)
                    {
                        LastState = st;
                        if (st.players != null)
                        {
                            foreach (var p in st.players)
                                if (p.playerId == LocalPlayerId) LocalTeam = p.team;
                        }
                        OnBattleState?.Invoke(st);
                    }
                    break;
                case "match_result":
                    var res = JsonUtility.FromJson<MatchResultEventDto>(env.payloadJson);
                    if (res != null) OnMatchResult?.Invoke(res);
                    break;
                case "emote_broadcast":
                    var em = JsonUtility.FromJson<QuickEmotePayload>(env.payloadJson);
                    if (em != null) OnEmoteReceived?.Invoke(em);
                    break;
                case "error":
                    var err = JsonUtility.FromJson<ErrorPayload>(env.payloadJson);
                    if (err != null) OnBattleError?.Invoke($"{err.code}: {err.message}");
                    break;
            }
        }

        private static string BuildDefaultWsUrl(string httpUrl)
        {
            if (httpUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return "wss://" + httpUrl.Substring(8).TrimEnd('/') + "/ws/defense";
            if (httpUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "ws://" + httpUrl.Substring(7).TrimEnd('/') + "/ws/defense";
            return "ws://" + httpUrl.TrimEnd('/') + "/ws/defense";
        }

        private IEnumerator GetJson<TResp>(string path, Action<TResp> callback)
        {
            using (var req = UnityWebRequest.Get(defenseBaseUrl + path))
            {
                if (!string.IsNullOrEmpty(_authToken)) req.SetRequestHeader("Authorization", "Bearer " + _authToken);
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    callback?.Invoke(JsonUtility.FromJson<TResp>(req.downloadHandler.text));
                else
                    callback?.Invoke(default);
            }
        }

        private IEnumerator PostJson<TReq, TResp>(string path, TReq body, Action<TResp> callback)
        {
            byte[] raw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            using (var req = new UnityWebRequest(defenseBaseUrl + path, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(_authToken)) req.SetRequestHeader("Authorization", "Bearer " + _authToken);
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    callback?.Invoke(JsonUtility.FromJson<TResp>(req.downloadHandler.text));
                else
                    callback?.Invoke(default);
            }
        }
    }
}
