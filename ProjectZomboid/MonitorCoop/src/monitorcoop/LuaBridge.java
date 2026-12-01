package monitorcoop;

import java.io.InputStream;
import java.io.InputStreamReader;
import java.io.Reader;
import java.nio.charset.StandardCharsets;
import se.krka.kahlua.integration.LuaReturn;
import se.krka.kahlua.luaj.compiler.LuaCompiler;
import se.krka.kahlua.vm.JavaFunction;
import se.krka.kahlua.vm.KahluaTable;
import se.krka.kahlua.vm.KahluaUtil;
import se.krka.kahlua.vm.LuaCallFrame;
import se.krka.kahlua.vm.LuaClosure;
import se.krka.kahlua.vm.Platform;
import zombie.Lua.LuaManager;
import zombie.core.Core;

/**
 * The mod's way into the game's Lua, where nearly all of the game's UI lives. Once the game has
 * loaded its client Lua (and every enabled mod's), this gives Lua a small {@code MonitorCoop} table
 * to ask the mod about the layout, makes {@code getCore():getScreenWidth()/getScreenHeight()}
 * answer the current screen scope (see {@link Screens}), and runs {@code MonitorCoop.lua} from
 * this jar, which teaches the pause menu, the map and the join screen to keep to one monitor.
 *
 * <p>Nothing is written to the game folder: the Lua is compiled from the jar, in memory, the same
 * way the game compiles its own files.</p>
 */
public final class LuaBridge {
    static final String SCRIPT = "/monitorcoop/MonitorCoop.lua";

    private LuaBridge() {
    }

    /** Called at the end of every LuaManager.LoadDirBase(dir, ...). */
    static void loaded(String dir) {
        if (!"client".equals(dir)) {
            return;
        }
        try {
            KahluaTable env = LuaManager.env;
            Platform platform = LuaManager.platform;
            if (env == null || platform == null) {
                return;
            }
            env.rawset("MonitorCoop", api(platform));
            scopeTheScreenSize(platform, env);
            run(env);
        } catch (Throwable t) {
            Log.error("Could not load the mod's Lua; each player's menus stay as the game ships them", t);
        }
    }

    // --- What Lua can ask -------------------------------------------------------------------------

    static KahluaTable api(Platform platform) {
        KahluaTable api = platform.newTable();
        api.rawset("version", Agent.VERSION);

        // Whether every player has a screen of their own right now.
        api.rawset("live", (JavaFunction)(frame, n) -> frame.push(Boolean.valueOf(Screens.active())));
        // How many players the layout is for, or 0.
        api.rawset("players", (JavaFunction)(frame, n) -> {
            Plan live = Hooks.plan;
            return frame.push(Double.valueOf(Screens.active() && live != null ? live.count : 0));
        });
        // x, y, w, h of a player's screen in window pixels, or nil.
        api.rawset("screen", (JavaFunction)(frame, n) -> {
            Plan live = Hooks.plan;
            int player = n > 0 ? Screens.player(frame.get(0)) : -1;
            Rect screen = Screens.active() && live != null && player >= 0 && player < live.count
                ? live.slot(player) : null;
            return pushRect(frame, screen);
        });
        // The screen a player would get once the layout is for this many players (somebody
        // joining has no screen yet), or nil.
        api.rawset("futureScreen", (JavaFunction)(frame, n) -> {
            int player = n > 0 ? Screens.player(frame.get(0)) : -1;
            int players = n > 1 && frame.get(1) instanceof Double d ? d.intValue() : 0;
            Plan future = Screens.active() ? Session.planFor(players) : null;
            Plan live = Hooks.plan;
            Rect screen = null;
            if (future != null && live != null && player >= 0 && player < future.count) {
                // Measured against the window as it is now, which is what the UI is drawn into.
                Rect rect = future.slot(player);
                int x = rect.x + future.window.x - live.window.x;
                int y = rect.y + future.window.y - live.window.y;
                if (x >= 0 && y >= 0 && x + rect.w <= live.window.w && y + rect.h <= live.window.h) {
                    screen = new Rect(x, y, rect.w, rect.h);
                }
            }
            return pushRect(frame, screen);
        });
        // The screen scope: pushScreen(player), pushScreen(x, y, w, h), or pushScreen(nil) for the
        // whole window; always paired with popScreen().
        api.rawset("pushScreen", (JavaFunction)(frame, n) -> {
            Rect screen = null;
            Plan live = Hooks.plan;
            if (Screens.active() && live != null) {
                if (n >= 4) {
                    int w = number(frame.get(2));
                    int h = number(frame.get(3));
                    screen = w > 0 && h > 0 ? new Rect(number(frame.get(0)), number(frame.get(1)), w, h) : null;
                } else if (n > 0) {
                    int player = Screens.player(frame.get(0));
                    screen = player >= 0 && player < live.count ? live.slot(player) : null;
                }
            }
            Screens.push(screen);
            return 0;
        });
        api.rawset("popScreen", (JavaFunction)(frame, n) -> {
            Screens.pop();
            return 0;
        });
        api.rawset("currentScreen", (JavaFunction)(frame, n) -> pushRect(frame, Screens.current()));
        // Whether opening the pause menu or the map should still pause everybody.
        api.rawset("pauseForEveryone", (JavaFunction)(frame, n) ->
            frame.push(Boolean.valueOf(Session.pauseForEveryone())));
        api.rawset("log", (JavaFunction)(frame, n) -> {
            Log.info(n > 0 ? String.valueOf(frame.get(0)) : "");
            return 0;
        });
        return api;
    }

    private static int pushRect(LuaCallFrame frame, Rect rect) {
        if (rect == null) {
            frame.pushNil();
            return 1;
        }
        frame.push(Double.valueOf(rect.x));
        frame.push(Double.valueOf(rect.y));
        frame.push(Double.valueOf(rect.w));
        frame.push(Double.valueOf(rect.h));
        return 4;
    }

    private static int number(Object value) {
        return value instanceof Double d ? (int)Math.round(d.doubleValue()) : 0;
    }

    // --- getCore():getScreenWidth() inside a scope ----------------------------------------------

    /**
     * Lua finds a Java object's methods in a table per class, {@code __classmetatables}. Putting
     * a function of the mod's in place of Core's getScreenWidth and getScreenHeight there changes
     * what Lua gets back - only inside a screen scope - and nothing at all for the game's Java,
     * which calls the real methods directly.
     */
    private static void scopeTheScreenSize(Platform platform, KahluaTable env) {
        KahluaTable metatables = KahluaUtil.getClassMetatables(platform, env);
        Object meta = metatables == null ? null : metatables.rawget(Core.class);
        Object index = meta instanceof KahluaTable table ? table.rawget("__index") : null;
        if (!(index instanceof KahluaTable methods)) {
            Log.warn("Lua cannot see Core's methods where the mod expected them; menus built for a"
                + " whole screen will be laid out across every monitor.");
            return;
        }
        boolean width = scope(methods, "getScreenWidth", true);
        boolean height = scope(methods, "getScreenHeight", false);
        if (!width || !height) {
            Log.warn("Core.getScreenWidth/getScreenHeight are not where the mod expected them in Lua;"
                + " menus built for a whole screen will be laid out across every monitor.");
        }
    }

    static boolean scope(KahluaTable methods, String name, final boolean width) {
        Object found = methods.rawget(name);
        if (found instanceof ScopedSize) {
            return true;        // the Lua was reloaded; the table is the same one
        }
        if (!(found instanceof JavaFunction original)) {
            return false;
        }
        methods.rawset(name, new ScopedSize(original, width));
        return true;
    }

    /** Core.getScreenWidth or getScreenHeight as Lua sees it. */
    private static final class ScopedSize implements JavaFunction {
        private final JavaFunction original;
        private final boolean width;

        ScopedSize(JavaFunction original, boolean width) {
            this.original = original;
            this.width = width;
        }

        @Override
        public int call(LuaCallFrame frame, int arguments) {
            Rect screen = Screens.current();
            if (screen == null) {
                return this.original.call(frame, arguments);
            }
            return frame.push(Double.valueOf(this.width ? screen.w : screen.h));
        }

        @Override
        public String toString() {
            return "MonitorCoop " + this.original;
        }
    }

    // --- MonitorCoop.lua ---------------------------------------------------------------------------

    private static void run(KahluaTable env) throws Exception {
        try (InputStream stream = LuaBridge.class.getResourceAsStream(SCRIPT)) {
            if (stream == null) {
                Log.warn("MonitorCoop.lua is missing from the jar; each player's menus stay as the game ships them.");
                return;
            }
            LuaClosure closure;
            try (Reader reader = new InputStreamReader(stream, StandardCharsets.UTF_8)) {
                closure = LuaCompiler.loadis(reader, "MonitorCoop.lua", env);
            }
            LuaReturn result = LuaManager.caller.protectedCall(LuaManager.thread, closure);
            if (result.isSuccess()) {
                Log.info("Loaded MonitorCoop.lua (each player's own pause menu, map and windows).");
            } else {
                Log.warn("MonitorCoop.lua failed: " + result.getErrorString() + "\n" + result.getLuaStackTrace());
            }
        }
    }
}
