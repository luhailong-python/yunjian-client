using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.Platform;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// 在线城主头像栏、角色头像切换与城池防拆权限管理面板（接入 avatar_01..08 与三类身份头像框）。
    /// </summary>
    public class OnlineRosterPanel : MonoBehaviour
    {
        private static readonly (string id, string title)[] AvatarOptions =
        {
            ("avatar_01", "孙权·执政"), ("avatar_02", "孙尚香·执政"), ("avatar_03", "诸葛亮·谋士"), ("avatar_04", "汤隆·工造"),
            ("avatar_05", "柴进·商贸"), ("avatar_06", "沙悟净·水利"), ("avatar_07", "赵云·巡城"), ("avatar_08", "公孙胜·阵法")
        };

        private YunjianNetClient _net;
        private CityMapState _state;

        private GameObject _modalRoot;
        private Transform _memberListRoot;
        private Text _openBuildBtnText;
        private Text _permHintText;

        public bool IsOpen => _modalRoot != null && _modalRoot.activeSelf;

        public void Initialize(Transform parent, YunjianNetClient net, CityMapState state)
        {
            _net = net;
            _state = state;

            _modalRoot = new GameObject("OnlineRosterModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_modalRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _modalRoot.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.56f);

            var panel = TaoistUiFactory.CreatePanel(_modalRoot.transform, "RosterPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(1040, 650);

            var allyIcon = TaoistUiFactory.CreatePanel(panel.transform, "AllianceIcon", "mp_alliance", Color.clear);
            allyIcon.preserveAspect = true;
            var aiRt = allyIcon.rectTransform;
            aiRt.anchorMin = new Vector2(0f, 1f);
            aiRt.anchorMax = new Vector2(0f, 1f);
            aiRt.pivot = new Vector2(0f, 1f);
            aiRt.anchoredPosition = new Vector2(74, -44);
            aiRt.sizeDelta = new Vector2(46, 46);

            var title = TaoistUiFactory.CreateText(panel.transform, "Title", "城池同盟协理权限 · 城主形象", 28, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0, -48);
            tRt.sizeDelta = new Vector2(-160, 44);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 18, () => SetVisible(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-42, -40);
            cRt.sizeDelta = new Vector2(54, 54);

            // 左侧：8 张三国/水浒/西游道家Q版头像切换
            var leftTitle = TaoistUiFactory.CreateText(panel.transform, "AvTitle", "更换我的城主形象（实时同步队友与战局）", 20, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            var ltRt = leftTitle.rectTransform;
            ltRt.anchorMin = new Vector2(0f, 1f);
            ltRt.anchorMax = new Vector2(0.48f, 1f);
            ltRt.pivot = new Vector2(0f, 1f);
            ltRt.anchoredPosition = new Vector2(74, -108);
            ltRt.sizeDelta = new Vector2(-74, 34);

            var gridGo = new GameObject("AvatarGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(panel.transform, false);
            var gRt = gridGo.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0f, 0f);
            gRt.anchorMax = new Vector2(0.48f, 1f);
            gRt.offsetMin = new Vector2(74, 68);
            gRt.offsetMax = new Vector2(-12, -150);
            var glg = gridGo.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(96, 114);
            glg.spacing = new Vector2(10, 10);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;

            foreach (var opt in AvatarOptions)
            {
                string avId = opt.id;
                var card = TaoistUiFactory.CreatePanel(gridGo.transform, "Av_" + avId, "list_card_normal", TaoistUiFactory.PaperFallback);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() =>
                {
                    if (_net.IsOnline) _net.SendUpdateAvatar(avId);
                    else Refresh();
                    _permHintText.text = $"已切换城主形象：{opt.title}";
                });

                var avImg = TaoistUiFactory.CreatePanel(card.transform, "Img", avId, Color.clear);
                avImg.preserveAspect = true;
                var aRt = avImg.rectTransform;
                aRt.anchorMin = new Vector2(0.5f, 1f);
                aRt.anchorMax = new Vector2(0.5f, 1f);
                aRt.pivot = new Vector2(0.5f, 1f);
                aRt.anchoredPosition = new Vector2(0, -6);
                aRt.sizeDelta = new Vector2(74, 74);

                var frImg = TaoistUiFactory.CreatePanel(avImg.transform, "Frame", "avatar_frame_visitor", Color.clear);
                frImg.preserveAspect = true;
                TaoistUiFactory.Stretch(frImg.rectTransform, -4, -4, 4, 4);

                var lbl = TaoistUiFactory.CreateText(card.transform, "Lbl", opt.title, 13, TaoistUiFactory.InkDark, TextAnchor.LowerCenter);
                TaoistUiFactory.Stretch(lbl.rectTransform, 2, 4, -2, -78);
            }

            // 右侧：在线城主与防拆权限管理
            var rightTitle = TaoistUiFactory.CreateText(panel.transform, "MemTitle", "城池在线成员与防拆权限", 20, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            var rtRt = rightTitle.rectTransform;
            rtRt.anchorMin = new Vector2(0.50f, 1f);
            rtRt.anchorMax = new Vector2(1f, 1f);
            rtRt.pivot = new Vector2(0f, 1f);
            rtRt.anchoredPosition = new Vector2(16, -108);
            rtRt.sizeDelta = new Vector2(-90, 34);

            var openBtn = TaoistUiFactory.CreateButton(panel.transform, "ToggleOpenBuild", "开放共建：开启", "button_primary", 16, () =>
            {
                if (_net.IsOnline) _net.SendSetOpenBuild(!_state.OpenBuild);
                else _permHintText.text = "离线预览默认可自由建造";
            });
            _openBuildBtnText = openBtn.GetComponentInChildren<Text>();
            var obRt = openBtn.GetComponent<RectTransform>();
            obRt.anchorMin = new Vector2(0.50f, 1f);
            obRt.anchorMax = new Vector2(0.80f, 1f);
            obRt.pivot = new Vector2(0f, 1f);
            obRt.anchoredPosition = new Vector2(16, -150);
            obRt.sizeDelta = new Vector2(-22, 48);

            var inviteBtn = TaoistUiFactory.CreateButton(panel.transform, "InviteFriendBtn", "邀请好友", "button_secondary", 16, () =>
            {
                bool ok = PlatformServiceLocator.Current.InviteFriendToCity(_state.CityId, _state.CityName);
                _permHintText.text = ok
                    ? $"已通过【{PlatformServiceLocator.Current.DisplayNameZh}】复制/拉起联机邀请（房间号：{_state.CityId}）"
                    : $"房间号：{_state.CityId}，发送给好友即可加入联机";
            });
            inviteBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var invRt = inviteBtn.GetComponent<RectTransform>();
            invRt.anchorMin = new Vector2(0.80f, 1f);
            invRt.anchorMax = new Vector2(1f, 1f);
            invRt.pivot = new Vector2(0f, 1f);
            invRt.anchoredPosition = new Vector2(0, -150);
            invRt.sizeDelta = new Vector2(-74, 48);

            var listBox = TaoistUiFactory.CreatePanel(panel.transform, "MemberListBox", "paper_tile", new Color(0.97f, 0.95f, 0.90f, 0.92f));
            var lbRt = listBox.rectTransform;
            lbRt.anchorMin = new Vector2(0.50f, 0f);
            lbRt.anchorMax = new Vector2(1f, 1f);
            lbRt.offsetMin = new Vector2(16, 108);
            lbRt.offsetMax = new Vector2(-74, -208);
            var vlg = listBox.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _memberListRoot = listBox.transform;

            _permHintText = TaoistUiFactory.CreateText(panel.transform, "PermHint", "陌生访客默认只读（可救火驰援），防恶意拆城。", 16, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            var phRt = _permHintText.rectTransform;
            phRt.anchorMin = new Vector2(0.50f, 0f);
            phRt.anchorMax = new Vector2(1f, 0f);
            phRt.pivot = new Vector2(0f, 0f);
            phRt.anchoredPosition = new Vector2(16, 62);
            phRt.sizeDelta = new Vector2(-90, 38);

            _state.OnRosterChanged += Refresh;
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (_modalRoot != null) _modalRoot.SetActive(visible);
            if (visible) Refresh();
        }

        public void Refresh()
        {
            if (_memberListRoot == null || _state == null) return;
            if (_openBuildBtnText != null)
                _openBuildBtnText.text = _state.OpenBuild ? "当前：开放共建（点击改为仅主城主/协理可建）" : "当前：防拆保护中（点击改为全员开放共建）";

            for (int i = _memberListRoot.childCount - 1; i >= 0; i--)
                Destroy(_memberListRoot.GetChild(i).gameObject);

            bool isOwner = !_net.IsOnline || _state.OwnerId == _net.PlayerId || _state.OwnerId == "system";
            var roster = _state.OnlineRoster;
            if (roster == null || roster.Count == 0)
            {
                AddMemberRow(new OnlinePlayerDto
                {
                    playerId = _net.PlayerId ?? "local",
                    nickname = string.IsNullOrEmpty(_net.PlayerNickname) ? "本地城主" : _net.PlayerNickname,
                    avatarId = _net.PlayerAvatarId,
                    role = "owner"
                }, false);
                return;
            }
            foreach (var p in roster)
            {
                AddMemberRow(p, isOwner && p.playerId != _state.OwnerId);
            }
        }

        private void AddMemberRow(OnlinePlayerDto p, bool canToggleRole)
        {
            var row = TaoistUiFactory.CreatePanel(_memberListRoot, "Mem_" + p.playerId, "list_row_normal", TaoistUiFactory.PaperFallback);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;

            var av = TaoistUiFactory.CreatePanel(row.transform, "Avatar", string.IsNullOrEmpty(p.avatarId) ? "avatar_01" : p.avatarId, Color.clear);
            av.preserveAspect = true;
            var aRt = av.rectTransform;
            aRt.anchorMin = new Vector2(0f, 0.5f);
            aRt.anchorMax = new Vector2(0f, 0.5f);
            aRt.pivot = new Vector2(0f, 0.5f);
            aRt.anchoredPosition = new Vector2(10, 0);
            aRt.sizeDelta = new Vector2(48, 48);

            string frameId = p.role == "owner" ? "avatar_frame_owner" : "avatar_frame_visitor";
            var fr = TaoistUiFactory.CreatePanel(av.transform, "Frame", frameId, Color.clear);
            fr.preserveAspect = true;
            TaoistUiFactory.Stretch(fr.rectTransform, -4, -4, 4, 4);

            string roleZh = p.role == "owner" ? "主城主" : (p.role == "builder" ? "协理共建" : "只读访客");
            var txt = TaoistUiFactory.CreateText(row.transform, "Info", $"{p.nickname}  [{roleZh}]", 18, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            var tRt = txt.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.68f, 1f);
            tRt.offsetMin = new Vector2(68, 0);
            tRt.offsetMax = Vector2.zero;

            if (canToggleRole)
            {
                string nextRole = p.role == "builder" ? "visitor" : "builder";
                string btnLbl = p.role == "builder" ? "降为访客" : "授权协理";
                var btn = TaoistUiFactory.CreateButton(row.transform, "RoleBtn", btnLbl, "button_secondary", 15, () =>
                {
                    _net.SendSetMemberRole(p.playerId, nextRole);
                });
                btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                var bRt = btn.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.70f, 0.16f);
                bRt.anchorMax = new Vector2(0.97f, 0.84f);
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
            }
        }
    }
}
