using System;
using UnityEngine;

namespace Yunjian.Platform
{
    /// <summary>
    /// PC / 桌面端底座（Windows / macOS）：
    /// 覆盖 Steam（含 Steam Deck 16:10）、WeGame、Epic Games Store、TapTap PC、itch.io。
    /// 支持键鼠 + 手柄双输入，预留 Steamworks 票据、好友邀请、成就与云存档接缝。
    /// </summary>
    public sealed class DesktopPlatformService : IPlatformService
    {
        public PlatformFamily Family => PlatformFamily.Desktop;
        public PlatformChannel Channel { get; private set; } = PlatformChannel.StandalonePC;
        public string PlatformTag { get; private set; } = "pc_standalone";
        public string DisplayNameZh { get; private set; } = "PC 桌面端";
        public bool SupportsTouch => false;
        public bool SupportsGamepad => true;
        public PlatformAssetDeliveryConfig AssetConfig { get; private set; }
        public PlatformMonetizationPolicy Monetization { get; private set; }

        public void Initialize()
        {
            DetectDesktopChannel();
            AssetConfig = new PlatformAssetDeliveryConfig
            {
                bundleMode = "local_resources",
                preferredArtTier = Channel == PlatformChannel.SteamDeck ? "medium" : "large",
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
                summaryZh = "PC/桌面端良心策略：低价买断本体 + 高性价比内容/节气外观 DLC（0 广告、0 数值付费）"
            };
        }

        private void DetectDesktopChannel()
        {
#if STEAMWORKS_NET
            Channel = IsSteamDeckAspect() ? PlatformChannel.SteamDeck : PlatformChannel.Steam;
            PlatformTag = Channel == PlatformChannel.SteamDeck ? "steam_deck" : "steam";
            DisplayNameZh = Channel == PlatformChannel.SteamDeck ? "Steam Deck" : "Steam PC";
#elif WEGAME_SDK
            Channel = PlatformChannel.WeGame;
            PlatformTag = "wegame_pc";
            DisplayNameZh = "WeGame PC";
#elif EPIC_EOS_SDK
            Channel = PlatformChannel.EpicGames;
            PlatformTag = "epic_pc";
            DisplayNameZh = "Epic Games";
#elif TAPTAP_PC_SDK
            Channel = PlatformChannel.TapTapPC;
            PlatformTag = "taptap_pc";
            DisplayNameZh = "TapTap PC";
#else
            if (IsSteamDeckAspect())
            {
                Channel = PlatformChannel.SteamDeck;
                PlatformTag = "pc_16x10";
                DisplayNameZh = "PC 桌面端 (16:10 / 掌机适配)";
            }
            else
            {
                Channel = PlatformChannel.StandalonePC;
                PlatformTag = Application.platform == RuntimePlatform.OSXPlayer ? "macos_pc" : "windows_pc";
                DisplayNameZh = Application.platform == RuntimePlatform.OSXPlayer ? "macOS 桌面端" : "Windows PC 桌面端";
            }
#endif
        }

        public void RequestAuthTicket(Action<PlatformAuthTicket> callback)
        {
            callback?.Invoke(new PlatformAuthTicket
            {
                channelTag = PlatformTag,
                accountHint = LoadPreference("last_account", "mayor_pc"),
                nicknameHint = LoadPreference("last_nickname", "青云子"),
                externalTicket = "",
                supportsFriendInvite = Channel == PlatformChannel.Steam || Channel == PlatformChannel.SteamDeck || Channel == PlatformChannel.WeGame || Channel == PlatformChannel.EpicGames,
                supportsCloudSave = Channel == PlatformChannel.Steam || Channel == PlatformChannel.SteamDeck || Channel == PlatformChannel.WeGame
            });
        }

        public bool InviteFriendToCity(string cityId, string cityName)
        {
            string shareText = $"【云间城记】邀请你共筑仙城「{cityName}」（房间号：{cityId}）";
            GUIUtility.systemCopyBuffer = shareText;
            Debug.Log($"[DesktopPlatform] Copied multiplayer invite link for city={cityId} channel={PlatformTag}");
            return true;
        }

        public bool ShareBattleInviteCode(string inviteCode, string cityName, string modeZh)
        {
            string shareText = $"【云间城记】邀请你加入「{cityName}」{modeZh}！输入邀请码：{inviteCode}";
            GUIUtility.systemCopyBuffer = shareText;
            return true;
        }

        public void ShowVoluntaryRewardedAd(string placement, bool hasAdFreeCard, Action<bool, string> callback)
        {
            // PC 买断端完全无广告，所有权益直接开放
            callback?.Invoke(true, "PC 买断端零广告特权生效，已直接发放纯外观/重随权益");
        }

        public void RequestStorePurchase(string skuId, Action<bool, string> callback)
        {
            Debug.Log($"[DesktopPlatform] DLC/Cosmetic store hook ready for channel={PlatformTag} sku={skuId}");
            callback?.Invoke(true, $"[{DisplayNameZh}] 渠道 DLC/外观直购预留回调成功（当前为开发核验模式）");
        }

        public void UnlockAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return;
            SavePreference("ach_" + achievementId, "1");
            Debug.Log($"[DesktopPlatform] Achievement unlocked locally (SDK hook ready): {achievementId}");
        }

        public void SavePreference(string key, string value)
        {
            PlayerPrefs.SetString("yj_" + key, value ?? "");
            PlayerPrefs.Save();
        }

        public string LoadPreference(string key, string defaultValue = "")
        {
            return PlayerPrefs.GetString("yj_" + key, defaultValue);
        }

        public Rect GetSafeAreaNormalized()
        {
            // Steam Deck / 16:10 宽屏微留安全边距，避免 HUD 贴边
            if (IsSteamDeckAspect())
                return new Rect(0.01f, 0.01f, 0.98f, 0.98f);
            return new Rect(0f, 0f, 1f, 1f);
        }

        public void TriggerLightHaptic() { }

        private static bool IsSteamDeckAspect()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return false;
            float aspect = (float)Screen.width / Screen.height;
            return Mathf.Abs(aspect - 1.6f) < 0.04f && Screen.width <= 1440;
        }
    }
}
