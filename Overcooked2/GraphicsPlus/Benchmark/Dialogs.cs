using System;
using System.Globalization;

namespace GraphicsPlus
{
    /// <summary>The game's own dialog box with our words (the ModUpdater pattern): a quoted tag is
    /// shown as it is, titles and buttons in capitals like the game's.</summary>
    internal static class Dialogs
    {
        internal static bool Busy { get { return T17DialogBoxManager.Instance == null || T17DialogBoxManager.HasAnyOpenDialogs(); } }

        /// <summary>Shows a dialog; <paramref name="decline"/> may be empty. Returns false if the
        /// game had no dialog to give.</summary>
        internal static bool Ask(string title, string message, string confirm, string decline, string cancel,
            Action onConfirm, Action onDecline, Action onCancel)
        {
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog == null) return false;
            dialog.Initialize(Caps(title), message, Quote(confirm), Quote(decline), Quote(cancel),
                T17DialogBox.Symbols.Unassigned, false, false);
            if (onConfirm != null) dialog.OnConfirm = delegate { Safe(onConfirm); };
            if (onDecline != null) dialog.OnDecline = delegate { Safe(onDecline); };
            if (onCancel != null) dialog.OnCancel = delegate { Safe(onCancel); };
            dialog.Show();
            return true;
        }

        private static void Safe(Action action)
        {
            try { action(); }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (benchmark dialog): " + error); }
        }

        private static string Caps(string text) { return text.ToUpper(CultureInfo.InvariantCulture); }

        private static string Quote(string text) { return string.IsNullOrEmpty(text) ? "" : "\"" + Caps(text) + "\""; }
    }
}
