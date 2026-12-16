using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.SceneManagement;

// Throwaway driver for checking Chef Memory on the Mac game. Reads BepInEx/probe/memprobe.txt, one line:
// "EXPECT <chef>|PICK <chef>" (either part may be "-"). On the start screen it engages pad One, waits for the
// chef to be handed out (and for Chef Memory's late restore), logs "PROBE CHEF <name>", checks EXPECT, then
// picks PICK as DIYChef's grid does (ChefGridRoster.Select without its view), waits for the save and quits.
[BepInPlugin("zz.probe.chefmemory", "MemProbe", "0.1.0")]
public class MemProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private string dir, expect = "-", pick = "-";
    private int stage;
    private float due;
    private int fails;

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        string file = Path.Combine(dir, "memprobe.txt");
        if (File.Exists(file))
        {
            string[] parts = File.ReadAllText(file).Trim().Split('|');
            expect = parts[0].Replace("EXPECT", "").Trim();
            if (parts.Length > 1) pick = parts[1].Replace("PICK", "").Trim();
        }
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE " + s.name);
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        try
        {
            if (stage == 0 && SceneManager.GetActiveScene().name == "StartScreen") { stage = 1; due = now + 12f; }
            else if (stage == 1 && now >= due) { Engage(); stage = 2; due = now + 90f; }
            else if (stage == 2)
            {
                User user = Local();
                if (user != null && user.SelectedChefAvatar != 127 && Registered()) { stage = 3; due = now + 6f; }
                else if (now >= due) { Fail("no chef handed out within 90 s"); Quit(); }
            }
            else if (stage == 3 && now >= due)
            {
                string chef = Current();
                Logger.LogInfo("PROBE CHEF " + chef);
                var names = new List<string>();
                foreach (ChefAvatarData data in GameUtils.GetMetaGameProgress().GetUnlockedAvatars()) names.Add(data.HeadName);
                Logger.LogInfo("PROBE UNLOCKED " + string.Join(",", names.ToArray()));
                if (expect != "-" && !string.Equals(chef, expect, StringComparison.OrdinalIgnoreCase)) Fail("expected " + expect + ", got " + chef);
                else if (expect != "-") Logger.LogInfo("PROBE PASS restored " + chef);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "chef.png"));
                if (pick != "-") Pick(pick);
                stage = 4; due = now + 3f;
            }
            else if (stage == 4 && now >= due)
            {
                if (pick != "-")
                {
                    string chef = Current();
                    if (!string.Equals(chef, pick, StringComparison.OrdinalIgnoreCase)) Fail("pick did not take: " + chef);
                }
                Quit();
            }
        }
        catch (Exception e) { Fail(e.ToString()); Quit(); }
    }

    private void Fail(string why) { fails++; Logger.LogError("PROBE FAIL " + why); }

    private void Quit()
    {
        stage = 9;
        Logger.LogInfo("PROBE DONE fails=" + fails);
        Application.Quit();
    }

    private static Type Diy { get { return AccessTools.TypeByName("OC2DIYChef.DIYChefCustomisation"); } }

    private static bool Registered() { return (bool)AccessTools.Field(Diy, "registered").GetValue(null); }

    private static User Local()
    {
        FastList<User> users = ClientUserSystem.m_Users;
        return users.Count > 0 && users._items[0].IsLocal ? users._items[0] : null;
    }

    private static IEnumerable Customs() { return (IEnumerable)AccessTools.Field(Diy, "diyChefs").GetValue(null); }

    private static byte Id(object custom) { return (byte)AccessTools.Field(custom.GetType(), "id").GetValue(custom); }

    private static string Current()
    {
        User user = Local();
        byte custom = ((byte[])AccessTools.Field(Diy, "userDIYChefID").GetValue(null))[0];
        if (custom != 255)
            foreach (ChefAvatarData data in Customs()) if (Id(data) == custom) return data.HeadName;
        return GameUtils.GetAvatarDirectoryData().Avatars[user.SelectedChefAvatar].HeadName;
    }

    // ChefGridRoster.Select's effects for player 0, without the FrontendChefCustomisation it needs.
    private void Pick(string name)
    {
        User user = Local();
        uint official = 127;
        byte custom = 255;
        foreach (ChefAvatarData data in Customs())
            if (string.Equals(data.HeadName, name, StringComparison.OrdinalIgnoreCase)) { custom = Id(data); official = (uint)AccessTools.Field(Diy, "defaultChefID").GetValue(null); }
        ChefAvatarData[] avatars = GameUtils.GetAvatarDirectoryData().Avatars;
        for (int i = 0; custom == 255 && i < avatars.Length; i++)
            if (avatars[i] != null && string.Equals(avatars[i].HeadName, name, StringComparison.OrdinalIgnoreCase)) official = (uint)i;
        if (official == 127) { Fail("no chef " + name); return; }
        ((byte[])AccessTools.Field(Diy, "userDIYChefID").GetValue(null))[0] = custom;
        user.SelectedChefAvatar = official;
        AccessTools.Method("ClientMessenger:ChefAvatar").Invoke(null, new object[] { official, user });
        AccessTools.Method(Diy, "SendClientDIYChefMessage").Invoke(null, new object[] { custom, user });
        AccessTools.Method("OC2DIYChef.PlayerHatNetwork:Send").Invoke(null, new object[] { user });
        if (ClientUserSystem.usersChanged != null) ClientUserSystem.usersChanged();
        Logger.LogInfo("PROBE PICK " + name + " official=" + official + " custom=" + custom);
    }

    private void Engage()
    {
        var flow = StartScreenFlow.Instance;
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow, typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement(ControlPadInput.PadNum.One, new EngagmentCircumstances(), cb);
        Logger.LogInfo("PROBE ENGAGE One");
    }
}
