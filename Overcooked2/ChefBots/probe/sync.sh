#!/bin/bash
# Without the game, in a few seconds: does a player lookup that guests' machines do (the game's own code, with DIYChef's arguments)
# find each bot and not the host, does its slot survive the trip, and does every Harmony patch of ChefBots.dll find its method (one that
# doesn't stops all the others). Usage: sync.sh [ChefBots.dll] (without it: builds one).
set -euo pipefail
P="$(cd "$(dirname "$0")" && pwd)"; WORK="$(cd "$P/../../.." && pwd)/.tools/chefbots-work/sync"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
rm -rf "$WORK"; mkdir -p "$WORK"
if [ -n "${1:-}" ]; then cp "$1" "$WORK/ChefBots.dll"; else "$P/../build.sh" "$WORK/ChefBots.dll" > /dev/null; fi
cat > "$WORK/Check.cs" <<'CS'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Team17.Online;

static class Check
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
    static int bad;

    static void Main(string[] dirs)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => dirs.Select(d => d + "/" + new AssemblyName(e.Name).Name + ".dll").Where(System.IO.File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        Run(Assembly.LoadFrom(dirs[0] + "/ChefBots.dll"));
        Console.WriteLine(bad == 0 ? "OK" : bad + " wrong");
        Environment.Exit(bad == 0 ? 0 : 1);
    }

    static void Is(bool right, string what) { if (!right) { bad++; Console.WriteLine("WRONG: " + what); } }

    static User Player(EngagementSlot slot)
    {
var user = (User)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(User));   // its constructor needs the game running
        user.Machine = User.MachineID.One;
        user.Engagement = slot;
        user.Split = User.SplitStatus.NotSplit;
        return user;
    }

    static void Run(Assembly mod)
    {
        Type team = mod.GetType("ChefBots.Team");
        MethodInfo free = team.GetMethod("FreeSlot", All), isBot = team.GetMethod("IsBot", All, null, new[] { typeof(User) }, null);
        var users = new FastList<User>(4);
        users.Add(Player(EngagementSlot.One));
        for (int i = 1; i < 4; i++) users.Add(Player(free != null ? (EngagementSlot)free.Invoke(null, new object[] { users }) : EngagementSlot.Count));
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < 4; i++)
            {
                User u = users._items[i];
                Is(UserSystemUtils.FindUser(users, null, u.Machine, u.Engagement, TeamID.Count, u.Split) == u, "player " + i + " is taken for another one");
                Is((bool)isBot.Invoke(null, new object[] { u }) == (i > 0), "player " + i + ": bot or not");
                Is(((int)u.Engagement & 7) == (int)u.Engagement, "slot " + (int)u.Engagement + " doesn't fit the 3 bits sent");
            }
            users.RemoveAt(1);   // the first bot goes, another one comes
            users.Add(Player(free != null ? (EngagementSlot)free.Invoke(null, new object[] { users }) : EngagementSlot.Count));
        }

        int patches = 0;
        foreach (Type t in mod.GetTypes())
        {
            var found = HarmonyMethodExtensions.GetFromType(t);
            if (found == null || found.Count == 0) continue;
            HarmonyMethod h = HarmonyMethod.Merge(found);
            if (h.declaringType == null) continue;   // names its methods itself (TargetMethod)
            MethodInfo target = h.methodName == null ? null : AccessTools.DeclaredMethod(h.declaringType, h.methodName, h.argumentTypes);
            Is(target != null, t.Name + ": no " + h.declaringType.Name + "." + h.methodName);
            if (target == null) continue;
            patches++;
            foreach (MethodInfo m in t.GetMethods(All).Where(m => m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer"))
                foreach (ParameterInfo p in m.GetParameters())
                    Is(p.Name.StartsWith("___") ? AccessTools.Field(h.declaringType, p.Name.Substring(3)) != null
                        : p.Name.StartsWith("__") || target.GetParameters().Any(q => q.Name == p.Name), t.Name + "." + m.Name + ": no " + p.Name);
        }
        MethodInfo speed = AccessTools.Method(typeof(RigidbodyMotion), "GetVelocity");
        byte[] il = AccessTools.Method(typeof(PlayerAnimationDecisions), "UpdateVariables").GetMethodBody().GetILAsByteArray();
        int calls = Enumerable.Range(0, il.Length - 4).Count(i => (il[i] == 0x28 || il[i] == 0x6F) && BitConverter.ToInt32(il, i + 1) == speed.MetadataToken);
        Is(calls == 1, "UpdateVariables asks for the body's speed " + calls + " times, not once (TrailPatch)");
        Console.WriteLine(patches + " patches looked at");
    }
}
CS
mcs -langversion:7 -nowarn:1701,1702 -out:"$WORK/Check.exe" -r:"$M/Assembly-CSharp.dll" -r:"$M/UnityEngine.CoreModule.dll" -r:"$C/0Harmony.dll" -r:"$M/Assembly-CSharp-firstpass.dll" "$WORK/Check.cs"
mono "$WORK/Check.exe" "$WORK" "$M" "$C"
