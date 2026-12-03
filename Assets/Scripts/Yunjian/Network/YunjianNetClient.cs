using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Yunjian.Platform;

namespace Yunjian.Network
{
    /// <summary>
    /// Cross-platform HTTP + WebSocket client connecting to yunjian-server (go/city_node V2).
    /// Uses UnityWebRequest + WebSocketTransport so PC, Android, iOS, WebGL, and WeChat MiniGame
    /// share the exact same client code without raw TCP sockets.
    /// </summary>
    public class YunjianNetClient : MonoBehaviour
    {
        [Header("Server Endpoint")]
        public string serverBaseUrl = "http://127.0.0.1:18080";
        public string defenseBaseUrl = "http://127.0.0.1:18081";

        public string AuthToken { get; private set; }
        public string PlayerId { get; private set; }
        public string PlayerNickname { get; private set; }
        public string PlayerAvatarId { get; private set; } = "avatar_01";
        public string CurrentCityId { get; private set; }
        public bool IsOnline => _transport != null && _transport.IsConnected;

        public event Action<CitySnapshotDto> OnCitySnapshot;
        public event Action<BuildingInstanceDto> OnBuildingPlaced;
        public event Action<BuildingsUpdatedPayload> OnBuildingsUpdated;
        public event Action<BuildingRemovedPayload> OnBuildingRemoved;
        public event Action<ZoneUpdatedPayload> OnZoneUpdated;
        public event Action<UndergroundUpdatedPayload> OnUndergroundUpdated;
        public event Action<TerrainUpdatedPayload> OnTerrainUpdated;
        public event Action<DisastersUpdatedPayload> OnDisastersUpdated;
        public event Action<NewsEventDto> OnNewsEvent;
        public event Action<CityStatsDto> OnCityTick;
        public event Action<PresencePayload> OnPresenceChanged;
        public event Action<RosterUpdatedPayload> OnRosterUpdated;
        public event Action<CursorMovePayload> OnCursorMoved;
        public event Action<ChatPayload> OnChatReceived;
        public event Action<QuickEmotePayload> OnEmoteReceived;
        public event Action<string> OnStatusChanged;
        public event Action<string> OnServerError;

        private WebSocketTransport _transport;
        private string _wsEndpoint;
        private long _seq;

        private void Awake()
        {
            _transport = new WebSocketTransport();
            _transport.OnOpen += HandleWsOpen;
            _transport.OnMessage += HandleWsMessage;
            _transport.OnError += HandleWsError;
            _transport.OnClose += HandleWsClose;
        }

        private void Update()
        {
            _transport?.Pump();
        }

        private void OnDestroy()
        {
            _transport?.Dispose();
        }

        public static string DetectPlatformTag()
        {
            return PlatformServiceLocator.Current.PlatformTag;
        }

        public void Login(string baseUrl, string account, string nickname, Action<LoginResponse> callback, string avatarId = "")
        {
            if (!string.IsNullOrWhiteSpace(baseUrl))
                serverBaseUrl = baseUrl.TrimEnd('/');

            var req = new LoginRequest
            {
                account = string.IsNullOrWhiteSpace(account) ? "mayor_" + UnityEngine.Random.Range(1000, 9999) : account.Trim(),
                nickname = string.IsNullOrWhiteSpace(nickname) ? "云间城主" : nickname.Trim(),
                platform = DetectPlatformTag(),
                avatarId = string.IsNullOrEmpty(avatarId) ? PlayerAvatarId : avatarId
            };
            StartCoroutine(PostJson<LoginRequest, LoginResponse>("/api/v1/auth/login", req, resp =>
            {
                if (resp != null && resp.ok)
                {
                    AuthToken = resp.token;
                    PlayerId = resp.playerId;
                    PlayerNickname = resp.nickname;
                    if (!string.IsNullOrEmpty(resp.avatarId)) PlayerAvatarId = resp.avatarId;
                    if (!string.IsNullOrEmpty(resp.defenseUrl)) defenseBaseUrl = resp.defenseUrl.TrimEnd('/');
                    _wsEndpoint = !string.IsNullOrEmpty(resp.wsUrl) ? resp.wsUrl : BuildDefaultWsUrl(serverBaseUrl);
                    OnStatusChanged?.Invoke($"已登录：{PlayerNickname} ({resp.serverVersion})");
                }
                else
                {
                    OnStatusChanged?.Invoke("登录失败：" + (resp?.error ?? "无法连接服务器"));
                }
                callback?.Invoke(resp);
            }));
        }

        public void FetchRegionWorld(Action<RegionWorldResponse> callback)
        {
            StartCoroutine(GetJson<RegionWorldResponse>("/api/v1/world/region", callback));
        }

        public void CreateTradeOrder(string sellerCityId, string resourceType, int amount, long priceSilver, Action<TradeOrderResponse> callback)
        {
            StartCoroutine(PostJson<CreateTradeOrderRequest, TradeOrderResponse>("/api/v1/world/orders",
                new CreateTradeOrderRequest { sellerCityId = sellerCityId, resourceType = resourceType, amount = amount, priceSilver = priceSilver }, callback));
        }

        public void AcceptTradeOrder(string orderId, string buyerCityId, Action<TradeOrderResponse> callback)
        {
            StartCoroutine(PostJson<AcceptTradeOrderRequest, TradeOrderResponse>("/api/v1/world/orders/accept",
                new AcceptTradeOrderRequest { orderId = orderId, buyerCityId = buyerCityId }, callback));
        }

        public void CancelTradeOrder(string orderId, Action<TradeOrderResponse> callback)
        {
            StartCoroutine(PostJson<CancelTradeOrderRequest, TradeOrderResponse>("/api/v1/world/orders/cancel",
                new CancelTradeOrderRequest { orderId = orderId }, callback));
        }

        public void SendNeighborAid(string fromCityId, string targetCityId, long silverGift, Action<NeighborAidResponse> callback)
        {
            StartCoroutine(PostJson<NeighborAidRequest, NeighborAidResponse>("/api/v1/world/aid",
                new NeighborAidRequest { fromCityId = fromCityId, targetCityId = targetCityId, silverGift = silverGift }, callback));
        }

        public void SendNeighborCharm(string fromCityId, string targetCityId, string greeting, Action<NeighborCharmResponse> callback)
        {
            StartCoroutine(PostJson<NeighborCharmRequest, NeighborCharmResponse>("/api/v1/world/charm",
                new NeighborCharmRequest { fromCityId = fromCityId, targetCityId = targetCityId, greeting = greeting }, callback));
        }

        public void FetchProfileCommerce(Action<ProfileCommerceResponse> callback)
        {
            StartCoroutine(GetJson<ProfileCommerceResponse>("/api/v1/profile/commerce", callback));
        }

        public void EquipCosmetic(string category, string itemId, bool shareThemeInRoom, Action<ProfileCommerceResponse> callback)
        {
            StartCoroutine(PostJson<EquipCosmeticRequest, ProfileCommerceResponse>("/api/v1/profile/equip",
                new EquipCosmeticRequest { category = category, itemId = itemId, shareThemeInRoom = shareThemeInRoom }, callback));
        }

        public void UnlockCommerceItem(string itemId, string source, Action<ProfileCommerceResponse> callback)
        {
            StartCoroutine(PostJson<UnlockCommerceItemRequest, ProfileCommerceResponse>("/api/v1/profile/unlock",
                new UnlockCommerceItemRequest { itemId = itemId, source = source }, callback));
        }

        public void ClaimJourneyTier(int tier, string track, Action<ProfileCommerceResponse> callback)
        {
            StartCoroutine(PostJson<ClaimJourneyTierRequest, ProfileCommerceResponse>("/api/v1/profile/journey/claim",
                new ClaimJourneyTierRequest { tier = tier, track = track }, callback));
        }

        public void ClaimVoluntaryRewardedAd(string placement, string targetItemId, Action<VoluntaryRewardedAdResponse> callback)
        {
            StartCoroutine(PostJson<VoluntaryRewardedAdRequest, VoluntaryRewardedAdResponse>("/api/v1/profile/rewarded-ad",
                new VoluntaryRewardedAdRequest { placement = placement, targetItemId = targetItemId }, callback));
        }

        public void GiftCosmetic(string targetPlayerId, string targetNickname, string itemId, string message, Action<GiftCosmeticResponse> callback)
        {
            StartCoroutine(PostJson<GiftCosmeticRequest, GiftCosmeticResponse>("/api/v1/profile/gift",
                new GiftCosmeticRequest { targetPlayerId = targetPlayerId, targetNickname = targetNickname, itemId = itemId, message = message }, callback));
        }

        public void ListCities(Action<ListCitiesResponse> callback)
        {
            StartCoroutine(GetJson<ListCitiesResponse>("/api/v1/cities", callback));
        }

        public void CreateCity(string cityName, int width, int height, Action<CreateCityResponse> callback)
        {
            var req = new CreateCityRequest
            {
                name = string.IsNullOrWhiteSpace(cityName) ? "云岫仙城" : cityName.Trim(),
                width = width,
                height = height
            };
            StartCoroutine(PostJson<CreateCityRequest, CreateCityResponse>("/api/v1/cities", req, callback));
        }

        public void ConnectToCity(string cityId)
        {
            CurrentCityId = cityId;
            string url = string.IsNullOrEmpty(_wsEndpoint) ? BuildDefaultWsUrl(serverBaseUrl) : _wsEndpoint;
            if (!url.Contains("token=") && !string.IsNullOrEmpty(AuthToken))
            {
                string sep = url.Contains("?") ? "&" : "?";
                url = $"{url}{sep}token={UnityWebRequest.EscapeURL(AuthToken)}&cityId={UnityWebRequest.EscapeURL(cityId)}";
            }
            OnStatusChanged?.Invoke($"正在连接联机城池 {cityId}...");
            _transport.Connect(url);
        }

        public void Disconnect()
        {
            _transport?.Close();
            OnStatusChanged?.Invoke("已断开联机");
        }

        public bool SendPlaceBuilding(string assetId, int x, int y, int w, int h) =>
            SendEnvelope("place_building", new PlaceBuildingPayload { assetId = assetId, x = x, y = y, w = w, h = h });

        public bool SendPlaceZone(string zoneId, int x, int y) =>
            SendEnvelope("place_zone", new PlaceZonePayload { zoneId = zoneId, x = x, y = y });

        public bool SendPlaceUnderground(string kind, int x, int y) =>
            SendEnvelope("place_underground", new PlaceUndergroundPayload { kind = kind, x = x, y = y });

        public bool SendEditTerrain(string action, int x, int y) =>
            SendEnvelope("edit_terrain", new EditTerrainPayload { action = action, x = x, y = y });

        public bool SendBulldoze(int x, int y, bool underground = false) =>
            SendEnvelope("bulldoze", new BulldozePayload { x = x, y = y, underground = underground });

        public bool SendSetBudget(int taxR, int taxC, int taxI, int fundSvc, int fundTrn, string bondAction = "") =>
            SendEnvelope("set_budget", new SetBudgetPayload
            {
                taxResidential = taxR,
                taxCommercial = taxC,
                taxIndustrial = taxI,
                fundingServices = fundSvc,
                fundingTransport = fundTrn,
                bondAction = bondAction
            });

        public bool SendTriggerDisaster(string kind, int x, int y) =>
            SendEnvelope("trigger_disaster", new TriggerDisasterPayload { kind = kind, x = x, y = y });

        public bool SendDispatchEmergency(int x, int y) =>
            SendEnvelope("dispatch_emergency", new DispatchEmergencyPayload { x = x, y = y });

        public bool SendChat(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return SendEnvelope("chat_send", new ChatPayload { text = text.Trim() });
        }

        public bool SendQuickEmote(string emoteId) =>
            SendEnvelope("send_emote", new QuickEmotePayload { emoteId = emoteId });

        public bool SendSetMemberRole(string targetPlayerId, string role) =>
            SendEnvelope("set_member_role", new SetMemberRolePayload { targetPlayerId = targetPlayerId, role = role });

        public bool SendSetOpenBuild(bool openBuild) =>
            SendEnvelope("set_open_build", new SetOpenBuildPayload { openBuild = openBuild });

        public bool SendUpdateAvatar(string avatarId)
        {
            PlayerAvatarId = avatarId;
            return SendEnvelope("update_avatar", new UpdateAvatarPayload { avatarId = avatarId });
        }

        public bool SendCursorMove(int x, int y) =>
            SendEnvelope("cursor_move", new CursorMovePayload { x = x, y = y });

        private bool SendEnvelope<T>(string type, T payload)
        {
            if (!IsOnline) return false;
            var env = new WsEnvelope
            {
                type = type,
                seq = ++_seq,
                cityId = CurrentCityId,
                payloadJson = JsonUtility.ToJson(payload)
            };
            return _transport.SendText(JsonUtility.ToJson(env));
        }

        private void HandleWsOpen()
        {
            OnStatusChanged?.Invoke($"联机已建立（城池 {CurrentCityId}）");
            SendEnvelope("join_city", new JoinCityPayload { token = AuthToken, cityId = CurrentCityId });
        }

        private void HandleWsError(string err)
        {
            OnStatusChanged?.Invoke("联机异常：" + err);
            OnServerError?.Invoke(err);
        }

        private void HandleWsClose(string reason)
        {
            OnStatusChanged?.Invoke("联机断开：" + reason);
        }

        private void HandleWsMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            WsEnvelope env;
            try
            {
                env = JsonUtility.FromJson<WsEnvelope>(raw);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[YunjianNetClient] Bad WS frame: {ex.Message}");
                return;
            }
            if (env == null || string.IsNullOrEmpty(env.type)) return;

            switch (env.type)
            {
                case "city_snapshot":
                    var snap = JsonUtility.FromJson<CitySnapshotDto>(env.payloadJson);
                    if (snap != null) OnCitySnapshot?.Invoke(snap);
                    break;
                case "building_placed":
                    var b = JsonUtility.FromJson<BuildingInstanceDto>(env.payloadJson);
                    if (b != null) OnBuildingPlaced?.Invoke(b);
                    break;
                case "buildings_updated":
                    var bu = JsonUtility.FromJson<BuildingsUpdatedPayload>(env.payloadJson);
                    if (bu != null) OnBuildingsUpdated?.Invoke(bu);
                    break;
                case "building_removed":
                    var rem = JsonUtility.FromJson<BuildingRemovedPayload>(env.payloadJson);
                    if (rem != null) OnBuildingRemoved?.Invoke(rem);
                    break;
                case "zone_updated":
                    var zu = JsonUtility.FromJson<ZoneUpdatedPayload>(env.payloadJson);
                    if (zu != null) OnZoneUpdated?.Invoke(zu);
                    break;
                case "underground_updated":
                    var uu = JsonUtility.FromJson<UndergroundUpdatedPayload>(env.payloadJson);
                    if (uu != null) OnUndergroundUpdated?.Invoke(uu);
                    break;
                case "terrain_updated":
                    var tu = JsonUtility.FromJson<TerrainUpdatedPayload>(env.payloadJson);
                    if (tu != null) OnTerrainUpdated?.Invoke(tu);
                    break;
                case "disasters_updated":
                    var du = JsonUtility.FromJson<DisastersUpdatedPayload>(env.payloadJson);
                    if (du != null) OnDisastersUpdated?.Invoke(du);
                    break;
                case "news_event":
                    var ne = JsonUtility.FromJson<NewsEventDto>(env.payloadJson);
                    if (ne != null) OnNewsEvent?.Invoke(ne);
                    break;
                case "city_tick":
                    var st = JsonUtility.FromJson<CityStatsDto>(env.payloadJson);
                    if (st != null) OnCityTick?.Invoke(st);
                    break;
                case "player_presence":
                    var p = JsonUtility.FromJson<PresencePayload>(env.payloadJson);
                    if (p != null) OnPresenceChanged?.Invoke(p);
                    break;
                case "roster_updated":
                    var ros = JsonUtility.FromJson<RosterUpdatedPayload>(env.payloadJson);
                    if (ros != null) OnRosterUpdated?.Invoke(ros);
                    break;
                case "cursor_moved":
                    var cur = JsonUtility.FromJson<CursorMovePayload>(env.payloadJson);
                    if (cur != null) OnCursorMoved?.Invoke(cur);
                    break;
                case "chat_broadcast":
                    var c = JsonUtility.FromJson<ChatPayload>(env.payloadJson);
                    if (c != null) OnChatReceived?.Invoke(c);
                    break;
                case "emote_broadcast":
                    var em = JsonUtility.FromJson<QuickEmotePayload>(env.payloadJson);
                    if (em != null) OnEmoteReceived?.Invoke(em);
                    break;
                case "error":
                    var err = JsonUtility.FromJson<ErrorPayload>(env.payloadJson);
                    if (err != null) OnServerError?.Invoke($"{err.code}: {err.message}");
                    break;
            }
        }

        private static string BuildDefaultWsUrl(string httpUrl)
        {
            if (httpUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return "wss://" + httpUrl.Substring(8).TrimEnd('/') + "/ws/city";
            if (httpUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "ws://" + httpUrl.Substring(7).TrimEnd('/') + "/ws/city";
            return "ws://" + httpUrl.TrimEnd('/') + "/ws/city";
        }

        private IEnumerator GetJson<TResp>(string path, Action<TResp> callback) where TResp : new()
        {
            using (var req = UnityWebRequest.Get(serverBaseUrl + path))
            {
                if (!string.IsNullOrEmpty(AuthToken))
                    req.SetRequestHeader("Authorization", "Bearer " + AuthToken);
                req.timeout = 10;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    TResp parsed = JsonUtility.FromJson<TResp>(req.downloadHandler.text);
                    callback?.Invoke(parsed);
                }
                else
                {
                    Debug.LogWarning($"[YunjianNetClient] GET {path} failed: {req.error}");
                    callback?.Invoke(default);
                }
            }
        }

        private IEnumerator PostJson<TReq, TResp>(string path, TReq body, Action<TResp> callback)
        {
            string json = JsonUtility.ToJson(body);
            byte[] raw = Encoding.UTF8.GetBytes(json);
            using (var req = new UnityWebRequest(serverBaseUrl + path, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(AuthToken))
                    req.SetRequestHeader("Authorization", "Bearer " + AuthToken);
                req.timeout = 10;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    TResp parsed = JsonUtility.FromJson<TResp>(req.downloadHandler.text);
                    callback?.Invoke(parsed);
                }
                else
                {
                    Debug.LogWarning($"[YunjianNetClient] POST {path} failed: {req.error} ({req.downloadHandler?.text})");
                    callback?.Invoke(default);
                }
            }
        }
    }
}
