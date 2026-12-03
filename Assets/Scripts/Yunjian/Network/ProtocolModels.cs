using System;
using System.Collections.Generic;

namespace Yunjian.Network
{
    [Serializable]
    public class LoginRequest
    {
        public string account;
        public string nickname;
        public string platform;
        public string avatarId;
    }

    [Serializable]
    public class LoginResponse
    {
        public bool ok;
        public string error;
        public string token;
        public string playerId;
        public string nickname;
        public string avatarId;
        public string wsUrl;
        public string defenseUrl;
        public string serverVersion;
    }

    [Serializable]
    public class CitySummary
    {
        public string cityId;
        public string name;
        public string ownerId;
        public string ownerName;
        public int width;
        public int height;
        public int population;
        public long treasury;
        public int onlinePlayers;
        public int buildingCount;
        public float mapX;
        public float mapY;
        public int prosperityTier;
        public int honor;
        public bool hasDisaster;
        public bool openBuild;
        public int charmCount;
        public string sharedThemeId;
    }

    [Serializable]
    public class ListCitiesResponse
    {
        public bool ok;
        public string error;
        public List<CitySummary> cities = new List<CitySummary>();
    }

    [Serializable]
    public class CreateCityRequest
    {
        public string name;
        public int width = 24;
        public int height = 24;
    }

    [Serializable]
    public class CreateCityResponse
    {
        public bool ok;
        public string error;
        public CitySummary city;
    }

    [Serializable]
    public class CoordDto
    {
        public int x;
        public int y;
    }

    [Serializable]
    public class TileCellDto
    {
        public int x;
        public int y;
        public string terrainId;
        public int elevation;
    }

    [Serializable]
    public class ZoneCellDto
    {
        public int x;
        public int y;
        public string zoneId;
    }

    [Serializable]
    public class UndergroundCellDto
    {
        public int x;
        public int y;
        public string assetId;
        public bool watered;
    }

    [Serializable]
    public class BuildingInstanceDto
    {
        public string instanceId;
        public string assetId;
        public int x;
        public int y;
        public int w;
        public int h;
        public string ownerId;
        public string ownerName;
        public long builtAtUnix;
        public bool powered;
        public bool watered;
    }

    [Serializable]
    public class BudgetPolicyDto
    {
        public int taxResidential = 7;
        public int taxCommercial = 7;
        public int taxIndustrial = 7;
        public int fundingServices = 100;
        public int fundingTransport = 100;
        public long bondDebt;
    }

    [Serializable]
    public class DisasterInstanceDto
    {
        public string disasterId;
        public string kind; // fire | tornado
        public int x;
        public int y;
        public int ttlTicks;
    }

    [Serializable]
    public class NewsEventDto
    {
        public string newsId;
        public string headline;
        public string body;
        public string illustrationId;
        public long createdAtUnix;
    }

    [Serializable]
    public class CityStatsDto
    {
        public long treasury;
        public int population;
        public int powerProduced;
        public int powerDemand;
        public int waterProduced;
        public int waterDemand;
        public int gameYear;
        public int gameMonth;
        public int onlinePlayers;
        public long serverTick;
        public int rciR;
        public int rciC;
        public int rciI;
        public long lastTaxIncome;
        public long lastUpkeepExpense;
        public int unpoweredCount;
        public int wateredTileCount;
        public BudgetPolicyDto budget = new BudgetPolicyDto();
        public List<CoordDto> unpoweredCoords = new List<CoordDto>();
        public List<CoordDto> wateredCoords = new List<CoordDto>();
    }

    [Serializable]
    public class CityMemberDto
    {
        public string playerId;
        public string nickname;
        public string role; // owner | builder | visitor
        public string avatarId;
    }

    [Serializable]
    public class OnlinePlayerDto
    {
        public string playerId;
        public string nickname;
        public string role;
        public string avatarId;
        public int cursorX;
        public int cursorY;
    }

    [Serializable]
    public class CitySnapshotDto
    {
        public string cityId;
        public string name;
        public string ownerId;
        public string ownerName;
        public int width;
        public int height;
        public CityStatsDto stats;
        public List<TileCellDto> terrainOverrides = new List<TileCellDto>();
        public List<ZoneCellDto> zones = new List<ZoneCellDto>();
        public List<UndergroundCellDto> underground = new List<UndergroundCellDto>();
        public List<BuildingInstanceDto> buildings = new List<BuildingInstanceDto>();
        public List<DisasterInstanceDto> disasters = new List<DisasterInstanceDto>();
        public List<NewsEventDto> recentNews = new List<NewsEventDto>();
        public bool openBuild;
        public List<CityMemberDto> members = new List<CityMemberDto>();
        public List<OnlinePlayerDto> onlineRoster = new List<OnlinePlayerDto>();
        public int honor;
        public float mapX;
        public float mapY;
        public int charmCount;
        public string sharedThemeId;
        public List<string> unlockedLandmarks = new List<string>();
        public CityDefenseSynergyDto defenseSynergy = new CityDefenseSynergyDto();
        public List<CityMilestoneDto> milestones = new List<CityMilestoneDto>();
    }

    [Serializable]
    public class CityDefenseSynergyDto
    {
        public int powerCoveragePct;
        public int waterCoveragePct;
        public int thunderHastePct;
        public int waterSlowPct;
        public int repairBoostPct;
        public int startSpiritBonus;
        public int maxHpBonus;
        public List<string> summaryTags = new List<string>();
    }

    [Serializable]
    public class CityMilestoneDto
    {
        public string milestoneId;
        public string title;
        public string description;
        public bool completed;
        public long rewardSilver;
        public int rewardHonor;
    }

    [Serializable]
    public class NeighborCharmRequest
    {
        public string fromCityId;
        public string targetCityId;
        public string greeting;
    }

    [Serializable]
    public class NeighborCharmResponse
    {
        public bool ok;
        public string error;
        public int honorGranted;
        public long silverBonus;
        public int journeyXpGranted;
        public string message;
    }

    [Serializable]
    public class CosmeticCatalogItemDto
    {
        public string itemId;
        public string category;
        public string name;
        public string description;
        public int priceCny;
        public int originalPriceCny;
        public int bundleDiscountPct;
        public List<string> bundleItemIds = new List<string>();
        public int cosmeticCoinsCost;
        public int combatBonus; // 硬红线约束恒为 0
        public bool zeroPayToWin;
        public string applicablePlatforms;
        public bool shareableInRoom;
        public string previewAssetId;
    }

    [Serializable]
    public class CosmeticGiftRecordDto
    {
        public string fromPlayerId;
        public string fromNickname;
        public string itemId;
        public string itemName;
        public string message;
        public long sentAtUnix;
    }

    [Serializable]
    public class JourneyTierDto
    {
        public int tier;
        public int requiredXp;
        public string freeRewardId;
        public string freeRewardLabel;
        public int freeCosmeticCoins;
        public string passRewardId;
        public string passRewardLabel;
        public int passCosmeticCoins;
    }

    [Serializable]
    public class PlayerCommerceProfileDto
    {
        public string playerId;
        public string nickname;
        public int cosmeticCoins;
        public int totalCombatBonus; // 硬约束恒为 0
        public List<string> ownedItems = new List<string>();
        public string equippedTheme;
        public string equippedTowerSkin;
        public string equippedFrame;
        public string equippedTitle;
        public string equippedBanner;
        public string equippedMvpAction;
        public string equippedChatBubble;
        public string equippedEmotePack;
        public bool shareThemeInRoom;
        public bool adFreeForever;
        public bool journeyPassOwned;
        public int journeyXp;
        public int journeyLevel;
        public List<int> claimedFreeTiers = new List<int>();
        public List<int> claimedPassTiers = new List<int>();
        public List<CosmeticGiftRecordDto> giftsReceived = new List<CosmeticGiftRecordDto>();
        public string themeTrialItemId;
        public long themeTrialUntilUnix;
    }

    [Serializable]
    public class GiftCosmeticRequest
    {
        public string targetPlayerId;
        public string targetNickname;
        public string itemId;
        public string message;
    }

    [Serializable]
    public class GiftCosmeticResponse
    {
        public bool ok;
        public string error;
        public string itemId;
        public string targetPlayerId;
        public int combatBonus;
        public string message;
    }

    [Serializable]
    public class QuickEmotePayload
    {
        public string senderId;
        public string senderName;
        public string avatarId;
        public string emoteId;
        public string label;
        public long sentAtUnix;
    }

    [Serializable]
    public class ProfileCommerceResponse
    {
        public bool ok;
        public string error;
        public bool zeroPayToWinGuaranteed;
        public bool neverExpiresPass;
        public bool noForcedInterstitialAds;
        public PlayerCommerceProfileDto profile;
        public List<CosmeticCatalogItemDto> catalog = new List<CosmeticCatalogItemDto>();
        public List<JourneyTierDto> journeyTiers = new List<JourneyTierDto>();
    }

    [Serializable]
    public class EquipCosmeticRequest
    {
        public string category;
        public string itemId;
        public bool shareThemeInRoom;
    }

    [Serializable]
    public class UnlockCommerceItemRequest
    {
        public string itemId;
        public string source;
    }

    [Serializable]
    public class ClaimJourneyTierRequest
    {
        public int tier;
        public string track;
    }

    [Serializable]
    public class VoluntaryRewardedAdRequest
    {
        public string placement;
        public string targetItemId;
    }

    [Serializable]
    public class VoluntaryRewardedAdResponse
    {
        public bool ok;
        public string error;
        public bool skippedByAdFreeCard;
        public int grantedCosmeticCoins;
        public string trialItemId;
        public long trialUntilUnix;
        public string message;
    }

    [Serializable]
    public class WsEnvelope
    {
        public string type;
        public long seq;
        public string cityId;
        public string payloadJson;
    }

    [Serializable]
    public class JoinCityPayload
    {
        public string token;
        public string cityId;
    }

    [Serializable]
    public class PlaceBuildingPayload
    {
        public string assetId;
        public int x;
        public int y;
        public int w;
        public int h;
    }

    [Serializable]
    public class PlaceZonePayload
    {
        public string zoneId;
        public int x;
        public int y;
    }

    [Serializable]
    public class PlaceUndergroundPayload
    {
        public string kind; // pipe | subway
        public int x;
        public int y;
    }

    [Serializable]
    public class EditTerrainPayload
    {
        public string action; // raise | lower | water | land
        public int x;
        public int y;
    }

    [Serializable]
    public class BulldozePayload
    {
        public int x;
        public int y;
        public bool underground;
    }

    [Serializable]
    public class SetBudgetPayload
    {
        public int taxResidential;
        public int taxCommercial;
        public int taxIndustrial;
        public int fundingServices;
        public int fundingTransport;
        public string bondAction;
    }

    [Serializable]
    public class TriggerDisasterPayload
    {
        public string kind; // fire | tornado
        public int x;
        public int y;
    }

    [Serializable]
    public class DispatchEmergencyPayload
    {
        public int x;
        public int y;
    }

    [Serializable]
    public class BuildingRemovedPayload
    {
        public string instanceId;
        public int x;
        public int y;
        public string operatorName;
    }

    [Serializable]
    public class BuildingsUpdatedPayload
    {
        public List<BuildingInstanceDto> updated = new List<BuildingInstanceDto>();
    }

    [Serializable]
    public class UndergroundUpdatedPayload
    {
        public List<UndergroundCellDto> updated = new List<UndergroundCellDto>();
        public List<CoordDto> removed = new List<CoordDto>();
    }

    [Serializable]
    public class DisastersUpdatedPayload
    {
        public List<DisasterInstanceDto> disasters = new List<DisasterInstanceDto>();
    }

    [Serializable]
    public class TerrainUpdatedPayload
    {
        public TileCellDto tile;
    }

    [Serializable]
    public class ZoneUpdatedPayload
    {
        public ZoneCellDto zone;
        public bool removed;
    }

    [Serializable]
    public class ChatPayload
    {
        public string senderId;
        public string senderName;
        public string avatarId;
        public string text;
        public long sentAtUnix;
    }

    [Serializable]
    public class PresencePayload
    {
        public int onlinePlayers;
        public string playerName;
        public string avatarId;
        public string action;
    }

    [Serializable]
    public class SetMemberRolePayload
    {
        public string targetPlayerId;
        public string role;
    }

    [Serializable]
    public class SetOpenBuildPayload
    {
        public bool openBuild;
    }

    [Serializable]
    public class UpdateAvatarPayload
    {
        public string avatarId;
    }

    [Serializable]
    public class CursorMovePayload
    {
        public string playerId;
        public string nickname;
        public string avatarId;
        public int x;
        public int y;
    }

    [Serializable]
    public class RosterUpdatedPayload
    {
        public bool openBuild;
        public List<CityMemberDto> members = new List<CityMemberDto>();
        public List<OnlinePlayerDto> onlineRoster = new List<OnlinePlayerDto>();
    }

    [Serializable]
    public class TradeOrderDto
    {
        public string orderId;
        public string sellerCityId;
        public string sellerCityName;
        public string sellerPlayerId;
        public string sellerName;
        public string resourceType;
        public int amount;
        public long priceSilver;
        public string status;
        public long createdAtUnix;
    }

    [Serializable]
    public class CreateTradeOrderRequest
    {
        public string sellerCityId;
        public string resourceType;
        public int amount;
        public long priceSilver;
    }

    [Serializable]
    public class AcceptTradeOrderRequest
    {
        public string orderId;
        public string buyerCityId;
    }

    [Serializable]
    public class CancelTradeOrderRequest
    {
        public string orderId;
    }

    [Serializable]
    public class TradeOrderResponse
    {
        public bool ok;
        public string error;
        public TradeOrderDto order;
    }

    [Serializable]
    public class RegionWorldResponse
    {
        public bool ok;
        public string error;
        public List<CitySummary> cities = new List<CitySummary>();
        public List<CitySummary> rankings = new List<CitySummary>();
        public List<TradeOrderDto> orders = new List<TradeOrderDto>();
    }

    [Serializable]
    public class NeighborAidRequest
    {
        public string fromCityId;
        public string targetCityId;
        public long silverGift;
    }

    [Serializable]
    public class NeighborAidResponse
    {
        public bool ok;
        public string error;
        public int extinguishedCount;
        public int honorGranted;
        public string message;
    }

    // ============ 独立实时多人守城/演武战服 (go/defense_node) 协议模型 ============

    [Serializable]
    public class FloatCoordDto
    {
        public float x;
        public float y;
    }

    [Serializable]
    public class CitySynergyRequestDto
    {
        public int thunderHastePct;
        public int waterSlowPct;
        public int repairBoostPct;
        public int startSpiritBonus;
        public int maxHpBonus;
    }

    [Serializable]
    public class BlessingOptionDto
    {
        public string blessingId;
        public string title;
        public string description;
    }

    [Serializable]
    public class CreateDefenseRoomRequest
    {
        public string mode; // coop_wave | endless_wave | pvp_duel
        public string roomAffix; // normal | wealth_rain | thunder_storm
        public string cityId;
        public string cityName;
        public int gridWidth;
        public int gridHeight;
        public int powerBonus;
        public int waterBonus;
        public CitySynergyRequestDto synergy = new CitySynergyRequestDto();
        public string sharedThemeId;
        public List<FloatCoordDto> roadPath = new List<FloatCoordDto>();
    }

    [Serializable]
    public class DefenseRoomSummaryDto
    {
        public string roomId;
        public string inviteCode;
        public string mode;
        public string roomAffix;
        public string cityId;
        public string cityName;
        public string hostPlayerId;
        public string hostName;
        public string sharedThemeId;
        public string sharedThemeBy;
        public string status;
        public int currentWave;
        public int maxWaves;
        public int cityHp;
        public int maxCityHp;
        public int defenderCount;
        public int attackerCount;
    }

    [Serializable]
    public class CreateDefenseRoomResponse
    {
        public bool ok;
        public string error;
        public DefenseRoomSummaryDto room;
        public string wsUrl;
    }

    [Serializable]
    public class ListDefenseRoomsResponse
    {
        public bool ok;
        public string error;
        public List<DefenseRoomSummaryDto> rooms = new List<DefenseRoomSummaryDto>();
    }

    [Serializable]
    public class DefensePlayerDto
    {
        public string playerId;
        public string nickname;
        public string avatarId;
        public string team; // defender | attacker
        public int spirit;
        public int score;
        public bool isCommander;
    }

    [Serializable]
    public class DefenseTowerDto
    {
        public string towerId;
        public string kind; // thunder | water | fire
        public int x;
        public int y;
        public int level;
        public string ownerId;
        public string ownerName;
    }

    [Serializable]
    public class DefenseEnemyDto
    {
        public string enemyId;
        public string kind; // imp | golem | boss
        public float x;
        public float y;
        public int hp;
        public int maxHp;
        public bool slowed;
        public int pathIndex;
    }

    [Serializable]
    public class AttackEffectDto
    {
        public string kind;
        public float fromX;
        public float fromY;
        public float toX;
        public float toY;
        public int damage;
    }

    [Serializable]
    public class BattleStateSnapshotDto
    {
        public string roomId;
        public string inviteCode;
        public string mode;
        public string roomAffix;
        public string roomAffixLabel;
        public string cityId;
        public string cityName;
        public string sharedThemeId;
        public string sharedThemeBy;
        public string status;
        public int currentWave;
        public int maxWaves;
        public int remainingSeconds;
        public int cityHp;
        public int maxCityHp;
        public int shieldSeconds;
        public int reinforceSeconds;
        public int totalKills;
        public int comboCount;
        public int blessingRerollsLeft;
        public List<BlessingOptionDto> pendingBlessings = new List<BlessingOptionDto>();
        public List<string> activeBlessings = new List<string>();
        public List<string> synergySummary = new List<string>();
        public List<FloatCoordDto> roadPath = new List<FloatCoordDto>();
        public List<DefensePlayerDto> players = new List<DefensePlayerDto>();
        public List<DefenseTowerDto> towers = new List<DefenseTowerDto>();
        public List<DefenseEnemyDto> enemies = new List<DefenseEnemyDto>();
        public List<AttackEffectDto> effects = new List<AttackEffectDto>();
    }

    [Serializable]
    public class DefenseWsEnvelope
    {
        public string type;
        public long seq;
        public string roomId;
        public string payloadJson;
    }

    [Serializable]
    public class PlaceTowerPayload
    {
        public string kind;
        public int x;
        public int y;
    }

    [Serializable]
    public class CastSkillPayload
    {
        public string skill;
        public int x;
        public int y;
    }

    [Serializable]
    public class DispatchAssaultPayload
    {
        public string kind;
        public int count;
    }

    [Serializable]
    public class SwitchTeamPayload
    {
        public string team;
    }

    [Serializable]
    public class ChooseBlessingPayload
    {
        public string blessingId;
    }

    [Serializable]
    public class RerollBlessingPayload
    {
        public bool usedAdFreeCard;
    }

    [Serializable]
    public class MatchResultEventDto
    {
        public string matchId;
        public string roomId;
        public string mode;
        public string cityId;
        public bool defenderVictory;
        public string winnerTeam;
        public int wavesCleared;
        public int totalKills;
        public long rewardSilver;
        public int rewardHonor;
        public string summaryText;
    }

    [Serializable]
    public class ErrorPayload
    {
        public string code;
        public string message;
    }
}
