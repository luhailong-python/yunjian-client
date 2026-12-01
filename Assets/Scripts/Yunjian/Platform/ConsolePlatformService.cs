using System;
using UnityEngine;

namespace Yunjian.Platform
{
    /// <summary>
    /// 主机平台预留底座（Nintendo Switch / Switch 2、PlayStation 5、Xbox Series X|S）：
    /// 统一预留 TV Overscan 3% 安全区、纯手柄焦点导航与主机存档/好友接缝。
    /// </summary>
    public sealed class ConsolePlatformService : IPlatformService
    {
        public PlatformFamily Family => PlatformFamily.Console;
        public PlatformChannel Channel { get; private set; } = PlatformChannel.NintendoSwitch;
        public string PlatformTag { get; private set; } = "console";
        public string DisplayNameZh { get; private set; } = "主机端";
        public bool SupportsTouch => false;
        public bool SupportsGamepad => true;
        public PlatformAssetDeliveryConfig AssetConfig { get; private set; }
        public PlatformMonetizationPolicy Monetization { get; private set; }

        public void Initialize()
        {
#if UNITY_SWITCH
            Channel = PlatformChannel.NintendoSwitch;
            PlatformTag = "nintendo_switch";
            DisplayNameZh = "Nintendo Switch";
#elif UNITY_PS5
            Channel = PlatformChannel.PlayStation5;
            PlatformTag = "ps5";
            DisplayNameZh = "PlayStation 5";
#elif UNITY_GAMECORE
            Channel = PlatformChannel.XboxSeries;
            PlatformTag = "xbox_series";
            DisplayNameZh = "Xbox Series X|S";
#else
            Channel = PlatformChannel.NintendoSwitch;
            PlatformTag = "console_reserved";
            DisplayNameZh = "主机预留底座";
#endif
            AssetConfig = new PlatformAssetDeliveryConfig
            {
                bundleMode = "local_resources",
                preferredArtTier = "large",
                maxInitialPackageMb = 1024,
                remoteCdnBaseUrl = ""
            };
            Monetization = new PlatformMonetizationPolicy
            {
                model = MonetizationModel.BuyToPlayPlusDlc,
                allowsVoluntaryRewardedAd = false,
                allowsForcedInterstitialAd = false,
                supportsAdFreeForeverCard = false,
                supportsDlcExpansion = true,
                supportsCosmeticDirectPurchase = true,
                zeroPayToWin = true,
                summaryZh = "主机端良心策略：买断制本体 + 内容/节气扩展包 DLC（0 广告、0 数值内购）"
            };
        }

        public void RequestAuthTicket(Action<PlatformAuthTicket> callback)
        {
            callback?.Invoke(new PlatformAuthTicket
            {
                channelTag = PlatformTag,
                accountHint = LoadPreference("last_account", "mayor_console"),
                nicknameHint = LoadPreference("last_nickname", "主机城主"),
                externalTicket = "",
                supportsFriendInvite = true,
                supportsCloudSave = true
            });
        }

        public bool InviteFriendToCity(string cityId, string cityName) => true;
        public bool ShareBattleInviteCode(string inviteCode, string cityName, string modeZh) => true;
        public void ShowVoluntaryRewardedAd(string placement, bool hasAdFreeCard, Action<bool, string> callback) => callback?.Invoke(true, "主机买断端零广告直接发放");
        public void RequestStorePurchase(string skuId, Action<bool, string> callback) => callback?.Invoke(true, $"[{DisplayNameZh}] DLC 商店预留接口就绪");
        public void UnlockAchievement(string achievementId) => SavePreference("ach_" + achievementId, "1");
        public void SavePreference(string key, string value) { PlayerPrefs.SetString("yj_" + key, value ?? ""); PlayerPrefs.Save(); }
        public string LoadPreference(string key, string defaultValue = "") => PlayerPrefs.GetString("yj_" + key, defaultValue);
        public Rect GetSafeAreaNormalized() => new Rect(0.03f, 0.03f, 0.94f, 0.94f); // TV Title-Safe Overscan 3%
        public void TriggerLightHaptic() { }
    }
}
