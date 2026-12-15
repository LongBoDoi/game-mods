using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChefCam
{
    /// <summary>
    /// A Camera distance setting in MOD Settings, drawn like MOD Settings' own number slider (the value above, the bar
    /// below) but saved at every 0.05 step: its own slider only saves when the mouse lets go, and puts the old value
    /// back when the selection moves on or the page closes, so the camera never moved while the slider did.
    /// </summary>
    internal sealed class DistanceSlider : T17Slider
    {
        private const float Steps = 20f;   // slider positions per 1.0 of distance: one step is 0.05
        private static readonly Color Bar = new Color(0.35f, 0.42f, 0.47f, 0.7f);   // MOD Settings' slider colours
        private static readonly Color Lit = new Color(0f, 0.47f, 0.84f, 1f);
        private static readonly Color Knob = new Color(0.9f, 0.94f, 0.98f);

        private ConfigEntry<float> entry;
        private Func<object, IDictionary<string, object>> commit;
        private Image bar;
        private Text label;
        private bool refreshing, closed, selected, hovered;

        internal static IDisposable Create(RectTransform area, ConfigEntryBase configEntry, IDictionary<string, object> context)
        {
            // MOD Settings' number row is 154 tall: the value fills the top of this area, the bar the bottom strip.
            if (context.ContainsKey("SetHeight")) ((Action<float>)context["SetHeight"])(154f);
            Text sample = area.parent != null ? area.parent.GetComponentInChildren<Text>(true) : null;

            var value = new GameObject("Value", typeof(RectTransform));
            value.layer = area.gameObject.layer;
            var valueRect = (RectTransform)value.transform;
            valueRect.SetParent(area, false);
            valueRect.anchorMin = new Vector2(0f, 0.2f);
            valueRect.anchorMax = new Vector2(0.82f, 1f);
            valueRect.offsetMin = new Vector2(8f, 2f);
            valueRect.offsetMax = new Vector2(-4f, -2f);
            Text label = value.AddComponent<Text>();
            label.font = sample != null && sample.font != null ? sample.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 22;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = Color.white;
            label.raycastTarget = false;

            var range = new GameObject("Range", typeof(RectTransform));
            range.layer = area.gameObject.layer;
            var rangeRect = (RectTransform)range.transform;
            rangeRect.SetParent(area, false);
            rangeRect.anchorMin = new Vector2(0.025f, 0.03f);
            rangeRect.anchorMax = new Vector2(1f, 0.19f);
            rangeRect.offsetMin = Vector2.zero;
            rangeRect.offsetMax = Vector2.zero;
            Image bar = range.AddComponent<Image>();
            bar.color = Bar;
            var handle = new GameObject("Handle", typeof(RectTransform));
            handle.layer = area.gameObject.layer;
            var handleRect = (RectTransform)handle.transform;
            handleRect.SetParent(rangeRect, false);
            handleRect.sizeDelta = new Vector2(14f, 0f);
            Image knob = handle.AddComponent<Image>();
            knob.color = Knob;
            knob.raycastTarget = false;

            DistanceSlider slider = range.AddComponent<DistanceSlider>();
            slider.entry = (ConfigEntry<float>)configEntry;
            slider.commit = (Func<object, IDictionary<string, object>>)context["Commit"];
            slider.bar = bar;
            slider.label = label;
            slider.transition = Transition.None;
            slider.targetGraphic = knob;
            slider.handleRect = handleRect;
            slider.wholeNumbers = true;   // a step of the keyboard or a controller is then one 0.05
            slider.minValue = Mathf.Round(Plugin.MinDistance * Steps);
            slider.maxValue = Mathf.Round(Plugin.MaxDistance * Steps);
            T17EventSystem domain = context.ContainsKey("Domain") ? context["Domain"] as T17EventSystem : null;
            if (domain != null) slider.SetEventSystem(domain);   // the page's own event system, as MOD Settings' slider does
            slider.onValueChanged.AddListener(slider.Changed);
            Action<Selectable> registerSelectable = context.ContainsKey("RegisterSelectable") ? context["RegisterSelectable"] as Action<Selectable> : null;
            if (registerSelectable != null) registerSelectable(slider);
            if (context.ContainsKey("SetCallbacks"))
            {
                // Refresh only: no pending value, so nothing to confirm or cancel when the page closes.
                var callbacks = new Dictionary<string, object>();
                callbacks["Refresh"] = (Action)slider.Refresh;
                ((Action<IDictionary<string, object>>)context["SetCallbacks"])(callbacks);
            }
            slider.Refresh();
            return new MonitorPicker.Lease(delegate { if (slider != null) slider.closed = true; });
        }

        /// <summary>Reads the setting again (MOD Settings calls it after every change, ours included).</summary>
        private void Refresh()
        {
            if (closed || this == null) return;
            refreshing = true;
            value = Mathf.Round(Mathf.Clamp(entry.Value, Plugin.MinDistance, Plugin.MaxDistance) * Steps);
            refreshing = false;
            Show(entry.Value);
        }

        private void Changed(float position)
        {
            float distance = position / Steps;
            Show(distance);
            if (refreshing || closed || distance == entry.Value) return;
            try
            {
                IDictionary<string, object> result = commit(distance);
                object ok;
                if (result != null && result.TryGetValue("Success", out ok) && ok is bool && !(bool)ok)
                {
                    object error;
                    result.TryGetValue("Error", out error);
                    Plugin.Log.LogWarning("Không lưu được khoảng cách camera: " + error);
                }
            }
            catch (Exception error) { Plugin.Log.LogWarning("Không lưu được khoảng cách camera: " + error.Message); }
        }

        private void Show(float distance)
        {
            if (label != null) label.text = distance.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void Restyle()
        {
            if (bar != null) bar.color = selected || hovered ? Lit : Bar;
        }

        public override void OnSelect(BaseEventData eventData) { base.OnSelect(eventData); selected = true; Restyle(); }
        public override void OnDeselect(BaseEventData eventData) { base.OnDeselect(eventData); selected = false; Restyle(); }
        public override void OnPointerEnter(PointerEventData eventData) { base.OnPointerEnter(eventData); hovered = true; Restyle(); }
        public override void OnPointerExit(PointerEventData eventData) { base.OnPointerExit(eventData); hovered = false; Restyle(); }
    }
}
