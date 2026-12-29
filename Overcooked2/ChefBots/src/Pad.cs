using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// A bot's controller. A chef reads its buttons and stick from one object
    /// (<see cref="PlayerControls.ControlSchemeData"/>); the bot's own objects go in its place, so every pick-up,
    /// chop, wash and dash runs through the game's own code with the reach and facing rules a player has.
    /// </summary>
    internal sealed class BotPad
    {
        internal readonly PlayerControls Chef;
        internal readonly VButton Pickup, Use, Dash, Curse;
        internal readonly VAxis MoveX, MoveY;

        internal BotPad(PlayerControls chef)
        {
            Chef = chef;
            Pickup = new VButton(this);
            Use = new VButton(this);
            Dash = new VButton(this);
            Curse = new VButton(this);
            MoveX = new VAxis(this);
            MoveY = new VAxis(this);
        }

        internal bool Installed()
        {
            PlayerControls.ControlSchemeData s = Chef.ControlScheme;
            return s != null && s.m_pickupButton == Pickup && s.m_worksurfaceUseButton == Use
                && s.m_dashButton == Dash && s.m_moveX == MoveX && s.m_moveY == MoveY;
        }

        /// <summary>A fresh scheme each time (a reused one can keep a stale Use suppression).</summary>
        internal void Install()
        {
            if (Chef == null || !PlayerInputLookup.IsAwake()) return;   // the scheme's constructor registers there
            PlayerControls.ControlSchemeData scheme = new PlayerControls.ControlSchemeData(Chef.PlayerIDProvider.GetID(), Chef);
            scheme.m_pickupButton = Pickup;
            scheme.m_worksurfaceUseButton = Use;
            scheme.m_dashButton = Dash;
            scheme.m_curseButton = Curse;
            scheme.m_moveX = MoveX;
            scheme.m_moveY = MoveY;
            Chef.SetControlSchemeData(scheme);
            Chef.SetDirectlyUnderPlayerControl(true);
        }

        /// <summary>The game's own button gate (PlayerControls.CanButtonBePressed) without its window-focus test:
        /// nothing while the chef is held (respawn, cutscene, dialogue) or a dialog or menu is open.</summary>
        internal bool Live()
        {
            return Chef != null && Chef.GetDirectlyUnderPlayerControl() && !MenuOpen();
        }

        internal static bool MenuOpen()
        {
            if (T17DialogBoxManager.HasAnyOpenDialogs()) return true;
            T17InGameFlow flow = T17InGameFlow.Instance;
            return flow != null && flow.m_Rootmenu != null && flow.m_Rootmenu.GetCurrentOpenMenu() != null;
        }

        /// <summary>Walk along a world direction (y ignored); zero stops. The game turns the stick into a world
        /// direction with one sign per axis (PlayerControlsHelper.GetControlAxis): x = sx·stickX, z = −sy·stickY.</summary>
        internal void Steer(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f)
            {
                MoveX.Amount = 0f;
                MoveY.Amount = 0f;
                return;
            }
            dir.Normalize();
            PlayerControls.MovementData m = Chef.Movement;
            float sx = m.XAxisAllignment == PlayerControls.InversionType.Inverted ? -1f : 1f;
            float sy = m.YAxisAllignment == PlayerControls.InversionType.Inverted ? -1f : 1f;
            MoveX.Amount = dir.x * sx;
            MoveY.Amount = -dir.z * sy;
        }

        internal bool Steering { get { return MoveX.Amount != 0f || MoveY.Amount != 0f; } }

        /// <summary>The world direction Steer last set (zero: stands).</summary>
        internal Vector3 Way
        {
            get
            {
                PlayerControls.MovementData m = Chef.Movement;
                return new Vector3(m.XAxisAllignment == PlayerControls.InversionType.Inverted ? -MoveX.Amount : MoveX.Amount, 0f,
                    m.YAxisAllignment == PlayerControls.InversionType.Inverted ? MoveY.Amount : -MoveY.Amount);
            }
        }

        internal void ReleaseAll()
        {
            Pickup.Hold(false);
            Use.Hold(false);
            Dash.Hold(false);
            Curse.Hold(false);
            MoveX.Amount = 0f;
            MoveY.Amount = 0f;
        }

        private static readonly FieldInfo DashTimer = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_dashTimer");
        private static readonly FieldInfo ImpactTimer = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_impactTimer");

        /// <summary>The test the game runs on a dash press (Update_Movement): a press that fails it is used up for nothing.</summary>
        internal bool CanDash()
        {
            ClientPlayerControlsImpl_Default c = Chef.GetComponent<ClientPlayerControlsImpl_Default>();
            if (c == null || DashTimer == null || ImpactTimer == null) return false;
            PlayerControls.MovementData m = Chef.Movement;
            return m.DashTime - (float)DashTimer.GetValue(c) >= m.DashCooldown && (float)ImpactTimer.GetValue(c) < 0f;
        }
    }

    /// <summary>A button the bot presses. Presses are edges the game sees only when it polls the button while down,
    /// so a tap stays down for a few rendered frames.</summary>
    internal sealed class VButton : LogicalButtonBase
    {
        private readonly BotPad pad;
        private bool held;
        private int tapUntil = -1;

        internal VButton(BotPad pad) { this.pad = pad; }

        internal void Tap()
        {
            held = false;
            Update(false);   // re-arm the edge even if the game didn't poll the button while it was up
            tapUntil = Time.frameCount + 3;
        }

        internal void Hold(bool down)
        {
            held = down;
            if (!down) tapUntil = -1;
        }

        internal bool Held { get { return held; } }

        internal bool Tapping { get { return Time.frameCount < tapUntil; } }

        public override bool IsDown()
        {
            return (held || Time.frameCount < tapUntil) && pad.Live();
        }

        // The game drops a button's events while its window is in the background; a bot isn't a window.
        protected override bool CanProcessInput() { return true; }

        public override void GetLogicTreeData(out AcyclicGraph<ILogicalElement, LogicalLinkInfo> tree, out AcyclicGraph<ILogicalElement, LogicalLinkInfo>.Node head)
        {
            tree = new AcyclicGraph<ILogicalElement, LogicalLinkInfo>(this);
            head = tree.GetNode(this);
        }
    }

    internal sealed class VAxis : ILogicalValue
    {
        private readonly BotPad pad;
        internal float Amount;

        internal VAxis(BotPad pad) { this.pad = pad; }

        public float GetValue() { return pad.Live() ? Amount : 0f; }

        public void GetLogicTreeData(out AcyclicGraph<ILogicalElement, LogicalLinkInfo> tree, out AcyclicGraph<ILogicalElement, LogicalLinkInfo>.Node head)
        {
            tree = new AcyclicGraph<ILogicalElement, LogicalLinkInfo>(this);
            head = tree.GetNode(this);
        }
    }
}
