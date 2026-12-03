using System;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// The RUN BENCHMARK row at the top of Advanced Graphics. It is a button, not a setting, and
    /// looks it: a copy of the game's plain clickable row (Screen Area Adjustment) with a
    /// full-width orange bar behind it and its title centred, with no ◀ value ▶. It selects,
    /// scrolls and sounds like the rows around it. Greyed while the benchmark can't run (the
    /// preview says why).
    /// </summary>
    internal static class BenchmarkRow
    {
        internal const string Name = MenuRows.Prefix + "Benchmark";

        /// <summary>The game's orange "go" colour, from its confirm buttons.</summary>
        private static readonly Color Bar = new Color(0.96f, 0.55f, 0.13f, 1f);

        internal static string Title { get { return "▶  " + Lang.T("RUN BENCHMARK", "CHẠY ĐO HIỆU NĂNG"); } }

        internal static string Description
        {
            get
            {
                string text = Lang.T("Finds the best settings your computer can run at 60 fps. The game plays two demo kitchens for 2 to 3 minutes, starting from the highest settings and lowering them until the frame rate holds, then comes back here and shows the result. You choose whether to apply it. Back stops it with nothing changed.",
                    "Tìm cài đặt đẹp nhất mà máy bạn chạy được ở 60 fps. Game sẽ chơi thử hai nhà bếp trong 2 đến 3 phút, bắt đầu từ cài đặt cao nhất và hạ dần đến khi giữ được tốc độ khung hình, rồi quay lại đây và cho xem kết quả. Bạn chọn có áp dụng hay không. Nhấn Quay lại để dừng, không thay đổi gì.");
                string why = BenchmarkRun.Blocked();
                return why == null ? text : why + "\n" + text;
            }
        }

        /// <summary>A new button row copied from <paramref name="source"/> (a plain clickable row of
        /// Game Settings), under <paramref name="holder"/>.</summary>
        internal static GameObject Build(Transform source, Transform holder, Font font)
        {
            if (source == null || source.GetComponent<T17Button>() == null) return null;
            GameObject row = UnityEngine.Object.Instantiate(source.gameObject, holder, false);
            row.name = Name;
            T17Button click = row.GetComponent<T17Button>();
            click.onClick = new Button.ButtonClickedEvent();
            click.onClick.AddListener(delegate
            {
                try { BenchmarkRun.Ask(font); }
                catch (Exception error) { Plugin.Log.LogError("Graphics Plus (benchmark): " + error); }
            });

            // The bar: behind everything in the row, the row's full size.
            var bar = new GameObject("Bar", typeof(RectTransform));
            bar.layer = row.layer;
            bar.transform.SetParent(row.transform, false);
            bar.transform.SetAsFirstSibling();
            var rect = (RectTransform)bar.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, 3f);
            rect.offsetMax = new Vector2(0f, -3f);
            Image image = bar.AddComponent<Image>();
            image.color = Bar;
            image.raycastTarget = false;

            Transform titleObject = row.transform.Find("Title");
            T17Text title = titleObject != null ? titleObject.GetComponent<T17Text>() : row.GetComponentInChildren<T17Text>(true);
            if (title != null)
            {
                var titleRect = title.rectTransform;
                titleRect.anchorMin = new Vector2(0f, titleRect.anchorMin.y);
                titleRect.anchorMax = new Vector2(1f, titleRect.anchorMax.y);
                titleRect.offsetMin = new Vector2(0f, titleRect.offsetMin.y);
                titleRect.offsetMax = new Vector2(0f, titleRect.offsetMax.y);
                title.alignment = TextAnchor.MiddleCenter;
                title.fontStyle = FontStyle.Bold;
                title.color = Color.white;
                MenuRows.Label(title, delegate { return Title; });
            }
            // Nothing else of the copied row shows (its arrow or value, if any).
            foreach (Transform child in row.transform)
                if (child != bar.transform && (title == null || child != title.transform) && child.GetComponent<Graphic>() is Text)
                    child.gameObject.SetActive(false);

            row.AddComponent<Marker>();
            return row;
        }

        /// <summary>Marks the row, and fades it while the benchmark can't run.</summary>
        internal sealed class Marker : MonoBehaviour
        {
            private CanvasGroup group;
            private float next;

            private void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.5f;
                if (group == null) group = gameObject.GetComponent<CanvasGroup>();
                if (group == null) group = gameObject.AddComponent<CanvasGroup>();
                group.alpha = BenchmarkRun.Blocked() == null ? 1f : 0.45f;
            }
        }
    }
}
