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
    }

    [Serializable]
    public class LoginResponse
    {
        public bool ok;
        public string error;
        public string token;
        public string playerId;
        public string nickname;
        public string wsUrl;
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
        public string text;
        public long sentAtUnix;
    }

    [Serializable]
    public class PresencePayload
    {
        public int onlinePlayers;
        public string playerName;
        public string action;
    }

    [Serializable]
    public class ErrorPayload
    {
        public string code;
        public string message;
    }
}
