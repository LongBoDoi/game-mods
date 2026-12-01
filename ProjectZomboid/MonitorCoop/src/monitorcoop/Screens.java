package monitorcoop;

import java.util.ArrayList;
import se.krka.kahlua.vm.KahluaTable;
import zombie.GameTime;
import zombie.characters.IsoPlayer;
import zombie.core.SpriteRenderer;
import zombie.core.Translator;
import zombie.ui.TextManager;
import zombie.ui.UIElement;
import zombie.ui.UIElementInterface;
import zombie.ui.UIFont;
import zombie.ui.UIManager;

/**
 * What makes each player's monitor behave like a screen of its own, rather than a piece of one
 * big screen: whose screen each of the game's windows belongs to, keeping it there, keeping the
 * mouse and keyboard (which are player one's) out of everybody else's windows, and the
 * "screen scope" that lets a menu built for a whole screen fill one monitor.
 *
 * <p>The game's UI is Lua, and a lot of it lays itself out against
 * {@code getCore():getScreenWidth()} - written for one screen, which with the window spread over
 * every monitor is all of them. Inside a scope, those two calls made from Lua answer the size of
 * one player's screen instead (see {@link LuaBridge}), so the pause menu, the map and the join
 * screen lay themselves out for that monitor alone. The game's own Java never sees a scope.</p>
 *
 * <p>Everything here runs on the thread that runs the game's UI and Lua, and does nothing while
 * no layout is live or {@code SeparateScreens} is off.</p>
 */
public final class Screens {
    /**
     * The key the Lua side puts on a window laid out for a whole screen: the player it is for, or
     * for a player still joining (who has no screen in the layout yet) the rectangle itself.
     */
    static final String VIRTUAL = "monitorCoopScreen";
    /** The key for a window the Lua side knows the owner of for certain. */
    static final String PLAYER = "monitorCoopPlayer";
    /** The key for a window the Lua side could only guess the owner of: whoever was acting. */
    static final String GUESSED = "monitorCoopOwner";
    /** The key for a window the mod must leave exactly where the game puts it. */
    static final String IGNORE = "monitorCoopIgnore";

    /** Windows the game deliberately places against the whole window, which moving would break. */
    private static final String[] LEAVE_ALONE = {
        "ISTensionUI",          // the fishing line gauge draws at offsets from the window centre
    };

    private static final Rect[] stack = new Rect[64];
    private static int depth;
    private static Thread owner;

    private Screens() {
    }

    // --- The scope -----------------------------------------------------------------------------

    /** The screen Lua should treat as the whole screen right now, or null for the whole window. */
    static Rect current() {
        if (depth == 0 || Thread.currentThread() != owner || Hooks.plan == null) {
            return null;
        }
        return stack[Math.min(depth, stack.length) - 1];
    }

    /** Enters a screen's scope; null leaves every scope for the time being. Always pair with pop. */
    static void push(Rect screen) {
        if (depth == 0) {
            owner = Thread.currentThread();
        } else if (Thread.currentThread() != owner) {
            return;
        }
        if (depth < stack.length) {
            stack[depth] = screen;
        }
        depth++;
    }

    static void pop() {
        if (depth > 0 && Thread.currentThread() == owner) {
            depth--;
            if (depth < stack.length) {
                stack[depth] = null;
            }
        }
    }

    /** Once a frame: a scope can never outlive the frame it was entered in. */
    static void reset() {
        while (depth > 0) {
            depth--;
            if (depth < stack.length) {
                stack[depth] = null;
            }
        }
    }

    // --- Whose window it is ----------------------------------------------------------------------

    static boolean active() {
        return Hooks.plan != null && Session.separateScreens();
    }

    private static KahluaTable table(UIElementInterface element) {
        return element instanceof UIElement ui ? ui.getTable() : null;
    }

    /** The screen a whole-screen window is laid out for, or null when it is an ordinary window. */
    static Rect virtualScreen(UIElementInterface element) {
        if (!active()) {
            return null;
        }
        KahluaTable table = table(element);
        return table == null ? null : virtualScreen(table, Hooks.plan);
    }

    static Rect virtualScreen(KahluaTable table, Plan live) {
        Object mark = table.rawget(VIRTUAL);
        if (mark == null || live == null) {
            return null;
        }
        if (mark instanceof KahluaTable rect) {
            int w = whole(rect.rawget("w"));
            int h = whole(rect.rawget("h"));
            return w > 0 && h > 0 ? new Rect(whole(rect.rawget("x")), whole(rect.rawget("y")), w, h) : null;
        }
        int player = player(mark);
        return player >= 0 && player < live.count ? live.slot(player) : null;
    }

    private static int whole(Object value) {
        return value instanceof Double number ? (int)Math.round(number.doubleValue()) : 0;
    }

    /**
     * The player a window certainly belongs to: one the Lua side has said, or one the game itself
     * keeps on the window - most of the game's per-player windows remember their player as
     * {@code playerNum}, {@code player} or the character they are about.
     */
    static int knownOwner(KahluaTable table) {
        return knownOwner(table, 0);
    }

    private static int knownOwner(KahluaTable table, int depth) {
        if (table == null || depth > 3) {
            return -1;
        }
        int player = player(table.rawget(VIRTUAL));
        if (player < 0) {
            player = player(table.rawget(PLAYER));
        }
        if (player < 0) {
            player = player(table.rawget("playerNum"));
        }
        if (player < 0) {
            player = player(table.rawget("playerIndex"));
        }
        if (player < 0) {
            player = player(table.rawget("player"));
        }
        if (player < 0) {
            player = player(table.rawget("character"));
        }
        if (player < 0) {
            player = player(table.rawget("chr"));
        }
        if (player < 0 && table.rawget("contextMenu") instanceof KahluaTable menu) {
            player = knownOwner(menu, depth + 1);
        }
        if (player < 0 && table.rawget("owner") instanceof KahluaTable ownerWindow) {
            player = knownOwner(ownerWindow, depth + 1);
        }
        return player;
    }

    /** A player index from whatever the game keeps: a number, or the player themselves. */
    static int player(Object value) {
        int player = -1;
        if (value instanceof Double number) {
            double d = number.doubleValue();
            if (d == Math.floor(d)) {
                player = (int)d;
            }
        } else if (value instanceof IsoPlayer character) {
            player = character.getIndex();
        }
        return player >= 0 && player < Plan.MAX_PLAYERS ? player : -1;
    }

    /** A field on a Lua object, looked up the way Lua would: on it, then on its class. */
    static Object lookup(KahluaTable table, String key) {
        KahluaTable at = table;
        for (int i = 0; at != null && i < 8; i++) {
            Object value = at.rawget(key);
            if (value != null) {
                return value;
            }
            KahluaTable meta = at.getMetatable();
            Object index = meta == null ? null : meta.rawget("__index");
            at = index instanceof KahluaTable next && next != at ? next : null;
        }
        return null;
    }

    // --- The mouse and the keyboard are player one's -------------------------------------------

    /**
     * Whether player one's mouse or keyboard must not reach this window: it is another player's.
     * On two machines nobody's mouse clicks in somebody else's menu, and nobody's click elsewhere
     * closes somebody else's context menu either, which is what the "outside" calls would do.
     */
    static boolean notPlayerOnes(UIElementInterface element) {
        if (!active()) {
            return false;
        }
        KahluaTable table = table(element);
        return table != null && knownOwner(table) > 0;
    }

    // --- Keeping every window on its owner's screen --------------------------------------------

    /**
     * Once before the UI is updated and once before it is drawn: every top-level window that is
     * not on its owner's screen is moved onto it (see {@link Layout#keepOnScreen}), and every
     * whole-screen window is kept in the corner of the screen it was laid out for.
     */
    static void keepWindowsOnTheirScreens() {
        Plan live = Hooks.plan;
        if (live == null || !Session.separateScreens()) {
            return;
        }
        ArrayList<UIElementInterface> windows = UIManager.getUI();
        double windowW = live.window.w;
        double windowH = live.window.h;
        for (int i = 0; i < windows.size(); i++) {
            if (!(windows.get(i) instanceof UIElement window) || window.getParent() != null) {
                continue;
            }
            KahluaTable table = window.getTable();
            if (table == null || !Boolean.TRUE.equals(window.isVisible())) {
                continue;
            }
            try {
                keepOnItsScreen(window, table, live, windowW, windowH);
            } catch (Throwable t) {
                // One odd window is never worth the rest of them.
            }
        }
    }

    private static void keepOnItsScreen(UIElement window, KahluaTable table, Plan live,
                                        double windowW, double windowH) {
        if (lookup(table, IGNORE) == Boolean.TRUE || leaveAlone(lookup(table, "Type"))) {
            return;
        }
        double x = window.getX();
        double y = window.getY();
        double w = window.getWidth();
        double h = window.getHeight();
        if (x >= windowW || y >= windowH || x + w <= 0 || y + h <= 0) {
            return;     // parked off the window on purpose, which is how the game hides some
        }

        if (table.rawget(VIRTUAL) != null) {
            Rect screen = virtualScreen(table, live);
            if (screen != null && (x != screen.x || y != screen.y)) {
                move(window, table, screen.x, screen.y);
            }
            return;
        }

        boolean guessed = false;
        int player = knownOwner(table);
        if (player < 0) {
            player = player(table.rawget(GUESSED));
            guessed = true;
        }
        if (player < 0 || player >= live.count) {
            return;
        }
        if (guessed && (onSomebodysScreen(x, y, w, h, live) || (w >= windowW && h >= windowH))) {
            // A guess is only trusted for a window that is on nobody's screen as it stands.
            return;
        }
        double[] to = Layout.keepOnScreen(x, y, w, h, live.slot(player), windowW, windowH);
        if (to != null) {
            move(window, table, to[0], to[1]);
        }
    }

    private static boolean leaveAlone(Object type) {
        if (type instanceof String name) {
            for (String left : LEAVE_ALONE) {
                if (left.equals(name)) {
                    return true;
                }
            }
        }
        return false;
    }

    private static boolean onSomebodysScreen(double x, double y, double w, double h, Plan live) {
        for (int i = 0; i < live.count; i++) {
            Rect screen = live.slot(i);
            if (screen != null && x >= screen.x && y >= screen.y
                && x + w <= screen.right() && y + h <= screen.bottom()) {
                return true;
            }
        }
        return false;
    }

    /** Moves a window the way its own Lua setX/setY would, minus the clamp to the whole window. */
    private static void move(UIElement window, KahluaTable table, double x, double y) {
        window.setX(x);
        window.setY(y);
        table.rawset("x", Double.valueOf(x));
        table.rawset("y", Double.valueOf(y));
    }

    // --- "Game paused" on every screen ---------------------------------------------------------

    /**
     * The game writes "Game paused" once, in the middle of the whole window - on the seam between
     * two monitors. While a layout is live the mod writes it in the middle of each player's screen
     * instead, exactly the way the game draws its own.
     */
    static boolean gameDrawsPausedMessage() {
        return !active() && UIManager.isShowPausedMessage();
    }

    static void drawPausedMessages() {
        Plan live = Hooks.plan;
        if (live == null || !Session.separateScreens() || !UIManager.isShowPausedMessage()
            || !GameTime.isGamePaused() || !UIManager.visibleAllUi
            || (UIManager.modal != null && Boolean.TRUE.equals(UIManager.modal.isVisible()))) {
            return;
        }
        TextManager text = TextManager.instance;
        String message = Translator.getText("IGUI_GamePaused");
        int w = text.MeasureStringX(UIFont.Small, message) + 32;
        int line = text.font.getLineHeight();
        int h = (int)Math.ceil(line * 1.5);
        for (int i = 0; i < live.count; i++) {
            Rect screen = live.slot(i);
            if (screen == null) {
                continue;
            }
            int centreX = screen.x + screen.w / 2;
            int centreY = screen.y + screen.h / 6;
            SpriteRenderer.instance.renderi(null, centreX - w / 2, centreY - h / 2, w, h,
                0.0F, 0.0F, 0.0F, 0.75F, null);
            text.DrawStringCentre(centreX, centreY - line / 2, message, 1.0, 1.0, 1.0, 1.0);
        }
    }
}
