using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// A controller for one chef that the benchmark's script holds instead of a player: the chef's
    /// controls (<see cref="PlayerControls.ControlSchemeData"/>) read its buttons and stick like a
    /// pad's, so every pick-up, chop and dash goes through the game's own code.
    /// </summary>
    internal sealed class ScriptedPad
    {
        internal readonly Button Pickup = new Button();
        internal readonly Button Use = new Button();
        internal readonly Button Dash = new Button();
        internal readonly Button Curse = new Button();
        internal readonly Value MoveX = new Value();
        internal readonly Value MoveY = new Value();

        /// <summary>Plugs this pad into <paramref name="chef"/>, as player one's controls would be.</summary>
        internal void Attach(PlayerControls chef)
        {
            var scheme = new PlayerControls.ControlSchemeData(PlayerInputLookup.Player.One, chef);
            scheme.m_pickupButton = Pickup;
            scheme.m_worksurfaceUseButton = Use;
            scheme.m_dashButton = Dash;
            scheme.m_curseButton = Curse;
            scheme.m_moveX = MoveX;
            scheme.m_moveY = MoveY;
            chef.SetControlSchemeData(scheme);
        }

        /// <summary>Steers toward world direction <paramref name="direction"/> (y ignored); zero stops.
        /// The game turns the stick into a world direction with a sign per axis
        /// (PlayerControlsHelper.GetControlAxis): x = sx · stickX, z = −sy · stickY.</summary>
        internal void Steer(PlayerControls chef, Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
            {
                MoveX.Amount = 0f;
                MoveY.Amount = 0f;
                return;
            }
            direction.Normalize();
            PlayerControls.MovementData movement = chef.Movement;
            float sx = movement.XAxisAllignment != PlayerControls.InversionType.Normal ? -1f : 1f;
            float sy = movement.YAxisAllignment != PlayerControls.InversionType.Normal ? -1f : 1f;
            MoveX.Amount = direction.x * sx;
            MoveY.Amount = -direction.z * sy;
        }

        internal void Release()
        {
            Pickup.Down = Use.Down = Dash.Down = Curse.Down = false;
            MoveX.Amount = MoveY.Amount = 0f;
        }

        internal sealed class Button : LogicalButtonBase
        {
            internal bool Down;

            public override bool IsDown()
            {
                Update(Down);
                return Down;
            }

            // The game drops input while its window is in the background; the script's isn't input.
            protected override bool CanProcessInput() { return true; }

            public override void GetLogicTreeData(out AcyclicGraph<ILogicalElement, LogicalLinkInfo> tree, out AcyclicGraph<ILogicalElement, LogicalLinkInfo>.Node head)
            {
                tree = new AcyclicGraph<ILogicalElement, LogicalLinkInfo>(this);
                head = tree.GetNode(this);
            }
        }

        internal sealed class Value : ILogicalValue
        {
            internal float Amount;

            public float GetValue() { return Amount; }

            public void GetLogicTreeData(out AcyclicGraph<ILogicalElement, LogicalLinkInfo> tree, out AcyclicGraph<ILogicalElement, LogicalLinkInfo>.Node head)
            {
                tree = new AcyclicGraph<ILogicalElement, LogicalLinkInfo>(this);
                head = tree.GetNode(this);
            }
        }
    }
}
