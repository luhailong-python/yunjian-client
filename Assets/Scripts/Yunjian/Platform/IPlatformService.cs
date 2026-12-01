using System;
using UnityEngine;

namespace Yunjian.Platform
{
    public enum PlatformFamily
    {
        Desktop,
        NativeMobile,
        WebMiniGame,
        Console
    }

    public enum PlatformChannel
    {
        // PC / 桌面端底座
        StandalonePC,
        Steam,
        SteamDeck,
        WeGame,
        EpicGames,
        TapTapPC,
        ItchIo,

        // 原生移动端底座（Android / iOS / HarmonyOS NEXT）
        AndroidGeneric,
        TapTapMobile,
        HaoyouKuaibao,
        BilibiliMobile,
        Channel4399,
        AppStore,
        GooglePlay,
        HuaweiAppGallery,
        XiaomiStore,
        OppoStore,
        VivoStore,
        Yingyongbao,
        HarmonyOSNext,

        // WebGL / WASM 小游戏与海外网页底座
        WebBrowser,
        WeChatMiniGame,
        DouyinMiniGame,
        KuaishouMiniGame,
        QQMiniGame,
        BiliMiniGame,
        AlipayMiniGame,
        VendorQuickGame,
        DiscordActivity,
        YouTubePlayables,
        Poki,
        CrazyGames,
        TelegramMiniApp,

        // 主机预留（后期移植）
        NintendoSwitch,
        PlayStation5,
        XboxSeries
    }

    [Serializable]
    public class PlatformAuthTicket
    {
        public string channelTag;
        public string accountHint;
        public string nicknameHint;
        public string externalTicket;
        public bool supportsFriendInvite;
        public bool supportsCloudSave;
    }

    [Serializable]
    public class PlatformAssetDeliveryConfig
    {
        public string bundleMode;          // local_resources | remote_cdn_subpackage
        public string preferredArtTier;    // large | medium | small
        public int maxInitialPackageMb;
        public string remoteCdnBaseUrl;
    }

    public enum MonetizationModel
    {
        BuyToPlayPlusDlc,
        FreeWithVoluntaryAdAndCosmetics,
        FreeWithCosmeticsAndAdFree
    }

    [Serializable]
    public class PlatformMonetizationPolicy
    {
        public MonetizationModel model;
        public bool allowsVoluntaryRewardedAd;
        public bool allowsForcedInterstitialAd; // 全平台永久为 false，严禁强制插屏/误触广告
        public bool supportsAdFreeForeverCard;
        public bool supportsDlcExpansion;
        public bool supportsCosmeticDirectPurchase = true;
        public bool zeroPayToWin = true;
        public string summaryZh;
    }

    /// <summary>
    /// 全主流平台统一适配层接口（3 大运行时底座 + 主机预留）。
    /// 核心城建玩法、联机协议与守城战局全部面向本接口编程，实现零平台耦合。
    /// </summary>
    public interface IPlatformService
    {
        PlatformFamily Family { get; }
        PlatformChannel Channel { get; }
        string PlatformTag { get; }
        string DisplayNameZh { get; }
        bool SupportsTouch { get; }
        bool SupportsGamepad { get; }
        PlatformAssetDeliveryConfig AssetConfig { get; }
        PlatformMonetizationPolicy Monetization { get; }

        void Initialize();
        void RequestAuthTicket(Action<PlatformAuthTicket> callback);
        bool InviteFriendToCity(string cityId, string cityName);
        bool ShareBattleInviteCode(string inviteCode, string cityName, string modeZh);
        void ShowVoluntaryRewardedAd(string placement, bool hasAdFreeCard, Action<bool, string> callback);
        void RequestStorePurchase(string skuId, Action<bool, string> callback);
        void UnlockAchievement(string achievementId);
        void SavePreference(string key, string value);
        string LoadPreference(string key, string defaultValue = "");
        Rect GetSafeAreaNormalized();
        void TriggerLightHaptic();
    }
}
