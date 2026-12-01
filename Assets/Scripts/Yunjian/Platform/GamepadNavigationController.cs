using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Yunjian.Platform
{
    /// <summary>
    /// PC 手柄（Steam Deck / Xbox / DualSense）与主机平台（Switch / PS5 / Xbox）统一 UI 焦点导航控制器。
    /// 避免写死纯鼠标交互：当玩家按下方向键、手柄键或 Tab 时自动维护有效按钮焦点，支持确认/返回。
    /// </summary>
    public class GamepadNavigationController : MonoBehaviour
    {
        private void Update()
        {
            if (EventSystem.current == null) return;

            bool navPressed = Input.GetKeyDown(KeyCode.Tab) ||
                              Input.GetKeyDown(KeyCode.JoystickButton0) ||
                              Input.GetKeyDown(KeyCode.JoystickButton1) ||
                              Input.GetKeyDown(KeyCode.JoystickButton4) ||
                              Input.GetKeyDown(KeyCode.JoystickButton5);

            if (!navPressed) return;

            GameObject current = EventSystem.current.currentSelectedGameObject;
            if (current != null && current.activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.Tab))
                    CycleSelectable(current);
                return;
            }

            FocusFirstActiveButton();
        }

        private static void FocusFirstActiveButton()
        {
            foreach (var sel in Selectable.allSelectablesArray)
            {
                if (sel != null && sel.isActiveAndEnabled && sel.interactable && sel.GetComponent<Button>() != null)
                {
                    EventSystem.current.SetSelectedGameObject(sel.gameObject);
                    return;
                }
            }
        }

        private static void CycleSelectable(GameObject current)
        {
            var all = Selectable.allSelectablesArray;
            if (all == null || all.Length == 0) return;
            int idx = -1;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject == current) { idx = i; break; }
            }
            for (int step = 1; step <= all.Length; step++)
            {
                var next = all[(idx + step + all.Length) % all.Length];
                if (next != null && next.isActiveAndEnabled && next.interactable)
                {
                    EventSystem.current.SetSelectedGameObject(next.gameObject);
                    return;
                }
            }
        }
    }
}
