using System.Collections;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using LastFrontier.Game;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// Every machine: a small badge on each order ticket names the customer kind (GDD 5.2): a local regular,
    /// a traveler, the food critic, a catering plate or a festival guest. The host writes the kind per
    /// order id into the world (World.seated); each machine finds its own ticket widget for that id.
    /// </summary>
    internal static class Tickets
    {
        private const string BadgeName = "LF_Customer";
        private static readonly FieldInfo ActiveField = AccessTools.Field(typeof(ClientOrderControllerBase), "m_activeOrders");
        private static readonly FieldInfo GuiField = AccessTools.Field(typeof(ClientOrderControllerBase), "m_gui");
        private static FieldInfo s_idField, s_tokenField;
        private static ClientKitchenFlowControllerBase s_flow;
        private static bool s_warned;

        internal static void Reset()
        {
            s_flow = null;
        }

        internal static void Refresh(World w)
        {
            if (w == null || w.seated == null || ActiveField == null || GuiField == null) return;
            if (s_flow == null) s_flow = UnityEngine.Object.FindObjectOfType<ClientKitchenFlowControllerBase>();
            if (s_flow == null) return;
            ClientTeamMonitor monitor = s_flow.GetMonitorForTeam(TeamID.One);
            ClientOrderControllerBase orders = monitor != null ? monitor.OrdersController : null;
            if (orders == null) return;
            var active = ActiveField.GetValue(orders) as IList;
            var gui = GuiField.GetValue(orders) as RecipeFlowGUI;
            if (active == null || gui == null) return;
            foreach (object order in active)
            {
                if (order == null) continue;
                if (s_idField == null)
                {
                    s_idField = AccessTools.Field(order.GetType(), "ID");
                    s_tokenField = AccessTools.Field(order.GetType(), "UIToken");
                    if (s_idField == null || s_tokenField == null)
                    {
                        if (!s_warned) Plugin.Log.LogWarning("Last Frontier: không đọc được phiếu đơn hàng (ID / UIToken).");
                        s_warned = true;
                        return;
                    }
                }
                var id = (OrderController.OrderID)s_idField.GetValue(order);
                var token = (RecipeFlowGUI.ElementToken)s_tokenField.GetValue(order);
                RecipeFlowGUI.RecipeWidgetData data = gui.GetData(token);
                if (data == null || data.m_widget == null) continue;
                string kind;
                w.seated.TryGetValue(id.m_id.ToString(CultureInfo.InvariantCulture), out kind);
                Badge(data.m_widget.transform, kind ?? "");
            }
        }

        // One badge per ticket, changed only when the kind changes.
        private static void Badge(Transform ticket, string kind)
        {
            Transform old = ticket.Find(BadgeName);
            string icon = Icon(kind);
            if (old != null)
            {
                if (Tag(old) == kind) return;
                UnityEngine.Object.Destroy(old.gameObject);
            }
            if (icon == "") return;
            Sprite sprite;
            Color colour;
            if (!Icons.Get(icon, out sprite, out colour)) return;
            Image disc = Ui.AddImage(ticket, BadgeName, GameArt.Disc, Ui.Paper);
            disc.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            disc.raycastTarget = false;
            RectTransform rect = disc.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(34f, 34f);
            rect.anchoredPosition = new Vector2(6f, -6f);
            Image mark = Ui.AddImage(rect, "LF_Mark", sprite, colour);
            mark.raycastTarget = false;
            RectTransform m = mark.rectTransform;
            m.anchorMin = Vector2.zero;
            m.anchorMax = Vector2.one;
            m.offsetMin = new Vector2(5f, 5f);
            m.offsetMax = new Vector2(-5f, -5f);
            Outline line = mark.gameObject.AddComponent<Outline>();
            line.effectColor = Ui.Ink;
            line.effectDistance = new Vector2(1f, -1f);
            disc.gameObject.AddComponent<KindTag>().Kind = kind;
        }

        private static string Tag(Transform badge)
        {
            KindTag tag = badge.GetComponent<KindTag>();
            return tag != null ? tag.Kind : null;
        }

        private static string Icon(string kind)
        {
            switch (kind)
            {
                case "regular": return "house";
                case "traveler": return "arrow";
                case "critic": return "star";
                case "caterer": return "cloche";
                case "guest": return "trophy";
                default: return "";
            }
        }
    }

    /// <summary>The customer kind a ticket badge shows.</summary>
    internal sealed class KindTag : MonoBehaviour
    {
        internal string Kind = "";
    }
}
