package monitorcoop;

import java.io.Reader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import se.krka.kahlua.converter.KahluaConverterManager;
import se.krka.kahlua.integration.LuaCaller;
import se.krka.kahlua.integration.LuaReturn;
import se.krka.kahlua.j2se.J2SEPlatform;
import se.krka.kahlua.j2se.MathLib;
import se.krka.kahlua.luaj.compiler.LuaCompiler;
import se.krka.kahlua.stdlib.BaseLib;
import se.krka.kahlua.stdlib.CoroutineLib;
import se.krka.kahlua.stdlib.OsLib;
import se.krka.kahlua.stdlib.StringLib;
import se.krka.kahlua.stdlib.TableLib;
import se.krka.kahlua.vm.JavaFunction;
import se.krka.kahlua.vm.KahluaTable;
import se.krka.kahlua.vm.KahluaThread;
import se.krka.kahlua.vm.KahluaUtil;
import se.krka.kahlua.vm.LuaClosure;

/**
 * Runs MonitorCoop.lua in the game's own Lua engine, against stand-ins for the parts of the game's
 * Lua it changes (stubs.lua) and the mod's real MonitorCoop table answering from a real layout,
 * then plays through what each player should and should not see of the others (scenarios.lua).
 *
 * <p>What this cannot check is the game's real Lua - only that the mod's wrappers do the right
 * thing with functions shaped like the game's. A game update that reshapes those functions is
 * for the in-game checklist in MonitorCoop\README.md.</p>
 */
final class LuaTests {
    private LuaTests() {
    }

    static void run(Path gameDir, Path modSrc, Path testSrc) {
        System.out.println();
        System.out.println("The Lua, in the game's own Lua engine");
        Plan before = Hooks.plan;
        try {
            J2SEPlatform platform = new J2SEPlatform();
            KahluaTable env = platform.newTable();
            env.rawset("_G", env);
            MathLib.register(platform, env);
            BaseLib.register(env);
            StringLib.register(platform, env);
            TableLib.register(platform, env);
            CoroutineLib.register(platform, env);
            OsLib.register(platform, env);
            LuaCompiler.register(env);
            KahluaThread thread = new KahluaThread(platform, env);
            thread.debugOwnerThread = Thread.currentThread();
            KahluaUtil.setupLibraryText(env, thread, gameDir.resolve("stdlib.lua").toFile());
            LuaCaller caller = new LuaCaller(new KahluaConverterManager());

            // Player one on the right-hand monitor, player two on the left.
            Rect nowhere = new Rect(5120, 1440, 1, 1);
            Hooks.plan = new Plan(new Rect(0, 0, 5120, 1440),
                new Rect[] { new Rect(2560, 0, 2560, 1440), new Rect(0, 0, 2560, 1440), nowhere, nowhere },
                new int[] { 1, 0, -1, -1 }, 2);
            env.rawset("MonitorCoop", LuaBridge.api(platform));

            scopedScreenSize(platform, env, caller, thread);

            if (!load(caller, thread, env, testSrc.resolve("stubs.lua"))
                || !load(caller, thread, env, modSrc.resolve("monitorcoop").resolve("MonitorCoop.lua"))
                || !load(caller, thread, env, testSrc.resolve("scenarios.lua"))) {
                return;
            }
            if (!scenario(caller, thread, env, "runLive")) {
                return;
            }
            Hooks.plan = null;
            scenario(caller, thread, env, "runOff");
        } catch (Throwable t) {
            Tests.fail("the Lua", "could not be run: " + t);
        } finally {
            Hooks.plan = before;
        }
    }

    /** Core.getScreenWidth as Lua sees it: the game's own answer, except inside a scope. */
    private static void scopedScreenSize(J2SEPlatform platform, KahluaTable env, LuaCaller caller,
                                         KahluaThread thread) throws Exception {
        KahluaTable methods = platform.newTable();
        methods.rawset("getScreenWidth", (JavaFunction)(frame, n) -> frame.push(Double.valueOf(5120)));
        Tests.is("getScreenWidth can be scoped", "true", String.valueOf(LuaBridge.scope(methods, "getScreenWidth", true)));
        env.rawset("scopedWidth", methods.rawget("getScreenWidth"));
        Tests.is("getScreenWidth outside a scope is the game's", "5120.0",
            String.valueOf(eval(caller, thread, env, "return scopedWidth(nil)")));
        Tests.is("getScreenWidth in player two's scope", "2560.0", String.valueOf(eval(caller, thread, env,
            "MonitorCoop.pushScreen(1) local w = scopedWidth(nil) MonitorCoop.popScreen() return w")));
        Tests.is("getScreenWidth in a rectangle's scope", "1280.0", String.valueOf(eval(caller, thread, env,
            "MonitorCoop.pushScreen(0, 0, 1280, 720) local w = scopedWidth(nil) MonitorCoop.popScreen() return w")));
        Tests.is("getScreenWidth with the scope left", "5120.0", String.valueOf(eval(caller, thread, env,
            "MonitorCoop.pushScreen(1) MonitorCoop.pushScreen(nil) local w = scopedWidth(nil)"
                + " MonitorCoop.popScreen() MonitorCoop.popScreen() return w")));
        Tests.is("player one's screen", "2560,0,2560,1440", String.valueOf(eval(caller, thread, env,
            "local x, y, w, h = MonitorCoop.screen(0) return x .. ',' .. y .. ',' .. w .. ',' .. h")));
        Tests.is("no third player", "nil", String.valueOf(eval(caller, thread, env,
            "return tostring(MonitorCoop.screen(2))")));
    }

    private static Object eval(LuaCaller caller, KahluaThread thread, KahluaTable env, String source) throws Exception {
        LuaClosure closure = LuaCompiler.loadstring(source, "check", env);
        LuaReturn result = caller.protectedCall(thread, closure);
        if (!result.isSuccess()) {
            return "error: " + result.getErrorString();
        }
        return result.isEmpty() ? null : result.getFirst();
    }

    private static boolean load(LuaCaller caller, KahluaThread thread, KahluaTable env, Path file) throws Exception {
        LuaClosure closure;
        try (Reader reader = Files.newBufferedReader(file, StandardCharsets.UTF_8)) {
            closure = LuaCompiler.loadis(reader, file.getFileName().toString(), env);
        } catch (Exception e) {
            Tests.fail(file.getFileName().toString(), "does not compile: " + e.getMessage());
            return false;
        }
        LuaReturn result = caller.protectedCall(thread, closure);
        if (!result.isSuccess()) {
            Tests.fail(file.getFileName().toString(), "failed: " + result.getErrorString() + "\n" + result.getLuaStackTrace());
            return false;
        }
        Tests.pass();
        return true;
    }

    private static boolean scenario(LuaCaller caller, KahluaThread thread, KahluaTable env, String name) {
        LuaReturn result = caller.protectedCall(thread, env.rawget(name));
        if (!result.isSuccess()) {
            Tests.fail(name, "stopped: " + result.getErrorString() + "\n" + result.getLuaStackTrace());
            return false;
        }
        // The scenarios' own counters run on from one run to the next.
        int checks = result.getFirst() instanceof Double d ? d.intValue() : 0;
        KahluaTable failures = result.getSecond() instanceof KahluaTable t ? t : null;
        int failed = failures == null ? 0 : failures.len();
        for (int i = counted[1] + 1; i <= failed; i++) {
            Tests.fail(name, String.valueOf(failures.rawget(i)));
        }
        int passed = (checks - counted[0]) - (failed - counted[1]);
        counted[0] = checks;
        counted[1] = failed;
        for (int i = 0; i < passed; i++) {
            Tests.pass();
        }
        return true;
    }

    /** Checks and failures already counted from the scenarios. */
    private static final int[] counted = { 0, 0 };
}
