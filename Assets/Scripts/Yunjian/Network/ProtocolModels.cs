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
    public class TileCellDto
    {
        public int x;
        public int y;
        public string terrainId; // e.g. "xter-00" (flat grass), "xter-10" (water)
        public int elevation;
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
        public List<BuildingInstanceDto> buildings = new List<BuildingInstanceDto>();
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
    public class BulldozePayload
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
        public string action; // joined / left
    }

    [Serializable]
    public class ErrorPayload
    {
        public string code;
        public string message;
    }
}
