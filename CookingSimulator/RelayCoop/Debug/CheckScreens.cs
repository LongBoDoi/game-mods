#pragma warning disable CS0618 // pinnedRecipeTemplates match on Recipe.Id
using System.Collections;
using System.Linq;
using CS.GUI.ScreenUI;
using CS.GUI.TV;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using WIUtils;

namespace RelayCoop
{
    // Self-check that a controller player can use the kitchen's screens (-relaycoop-players 2 -relaycoop-check-screens, on a
    // save with recipes). Player 2's window plugs in a simulated controller, takes it with LB + RB, then opens and closes a
    // pinned recipe on the TV and picks another page on the computer, with nothing but that controller's buttons and sticks.
    public class CheckScreens : Module
    {
        private static bool started;
        private static float readyAt = -1f;
        private bool enabled;

        public override void Init()
        {
            enabled = LocalCoop.IsGuest && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-screens") >= 0;
            if (!enabled) return;
            Session.WorldEntered += () => readyAt = Time.unscaledTime + 8f;
            Log.Info("SelfTest: screens check armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Run());
        }

        private static void Report(bool ok, string what)
        {
            if (ok) Log.Info($"SelfTest PASS: {what}");
            else Log.Warn($"SelfTest FAIL: {what}");
        }

        private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);

        private static IEnumerator Press(Gamepad pad, params GamepadButton[] buttons)
        {
            var state = new GamepadState();
            foreach (var b in buttons) state = state.WithButton(b);
            InputSystem.QueueStateEvent(pad, state);
            yield return Wait(0.15f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Wait(0.6f);
        }

        private static IEnumerator Run()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            yield return Wait(1f);
            yield return Press(pad, GamepadButton.LeftShoulder, GamepadButton.RightShoulder);
            Report(InputOwnership.MyPad == pad, "Player 2 took the simulated controller");
            Report(Game.Input.IsUsingGamepad, "the game sees a controller player");
            yield return Tv(pad);
            yield return Computer(pad);
            InputSystem.RemoveDevice(pad);
            Log.Info("SelfTest DONE screens");
        }

        private static IEnumerator Tv(Gamepad pad)
        {
            var rm = TemporalSingleton<RecipesManager>.Me;
            var rec = rm.knownRecipes.FirstOrDefault(x => x != null && !rm.pinnedRecipeTemplates.Contains(x.Id));
            var tv = TVUI.GetTVs().FirstOrDefault(t => t != null && t.isActiveAndEnabled);
            if (rec == null || tv == null) { Log.Info($"SelfTest SKIP: TV (recipe {rec != null}, TV {tv != null})"); yield break; }
            var tmpl = rm.GetRecipeTemplate(rec.Id);
            TVUI.CreateRecipeTemplate(tmpl);
            yield return Wait(2f);
            var icon = tv.GetComponentsInChildren<TVUIRecipeTemplateIcon>().FirstOrDefault(i => i.recipe.Id == tmpl.Id);
            if (icon == null) { Report(false, "the pinned recipe has an icon on the TV"); yield break; }

            // Stand in front of the TV and turn until the icon is where the game aims: 20 px under the middle of the screen.
            var cam = FpsCamera.Me.normalCamera;
            var facing = Vector3.ProjectOnPlane(tv.transform.forward, Vector3.up).normalized;
            var stand = tv.transform.position - facing * 1.1f;
            stand.y = Player.Me.transform.position.y;
            var look = Quaternion.LookRotation(facing).eulerAngles;
            Vector2 off = Vector2.zero;
            for (int i = 0; i < 40; i++)
            {
                Player.Me.SetPlayerPositionAndRotation(stand, Quaternion.Euler(look));
                yield return null;
                yield return null;
                off = (Vector2)cam.WorldToScreenPoint(icon.transform.position) - new Vector2(Screen.width / 2f, Screen.height / 2f - 20f);
                float degPerPx = cam.fieldOfView / Screen.height * 0.5f;
                look += new Vector3(-off.y * degPerPx, off.x * degPerPx, 0f);
            }
            yield return Wait(0.5f);
            Log.Info($"SelfTest: at the TV, {Vector3.Distance(Player.Me.transform.position, tv.transform.position):0.00} m away, icon {off} px off the aim; " +
                     $"window {Screen.width}x{Screen.height}, cursor {Cursor.lockState}");
            Report(TVUI.CursorIsOverAnyTV, "the controller player's pointer is on the TV");
            yield return Press(pad, GamepadButton.South);
            Report(Progression.TvMode(tv) == TVUIMode.RecipeInfo, $"A opens the recipe aimed at (TV shows {Progression.TvMode(tv)})");
            yield return Press(pad, GamepadButton.East);
            Report(Progression.TvMode(tv) == TVUIMode.IconGrid, $"B goes back to the orders (TV shows {Progression.TvMode(tv)})");
            rm.pinnedRecipeTemplates.Remove(tmpl.Id);
            TVUI.RemoveOrder(tmpl);
        }

        private static string Page(ScreenGUI s) => string.Join("+", s.AllWindows.Where(w => w != null && w.IsActive).Select(w => w.name));

        private static IEnumerator Computer(Gamepad pad)
        {
            var trigger = Object.FindAnyObjectByType<ScreenGUITrigger>();
            var screen = ScreenGUI.Me;
            if (trigger == null || screen == null) { Log.Info("SelfTest SKIP: computer (none in this kitchen)"); yield break; }
            trigger.OnLeftClick();
            yield return Wait(2f);
            string before = Page(screen);
            var button = screen.GetComponentsInChildren<ScreenGUISideButton>().LastOrDefault();
            if (!screen.IsActive || button == null) { Report(false, $"the computer opens (open {screen.IsActive}, button {button != null})"); yield break; }
            Vector2 gap;
            for (float end = Time.unscaledTime + 8f; Time.unscaledTime < end;)
            {
                gap = (Vector2)Camera.main.WorldToScreenPoint(button.transform.position) - screen.virtualCursor.GetPositionOnScreen();
                if (gap.magnitude < 6f) break;
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.ClampMagnitude(gap / 60f, 1f) });
                yield return null;
            }
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Wait(0.3f);
            yield return Press(pad, GamepadButton.South);
            Report(Page(screen) != before, $"the left stick and A pick another page on the computer ({before} -> {Page(screen)})");
            yield return Press(pad, GamepadButton.East);
            Report(!screen.IsActive, "B leaves the computer");
        }
    }
}
