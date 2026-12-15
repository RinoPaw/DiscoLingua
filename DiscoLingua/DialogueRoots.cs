using System;
using HarmonyLib;
using UnityEngine;

internal static class DialogueRoots
{
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.roots");
        foreach(var t in new[]{typeof(SunshineResponseButton),typeof(SunshineResponseButtonPageSystem)})
            h.Patch(AccessTools.Method(t,"OnEnable"),postfix:new HarmonyMethod(typeof(DialogueRoots),nameof(Response)));
        h.Patch(AccessTools.Method(typeof(LogRenderer),"AddToLog",new[]{typeof(FinalEntry)}),postfix:new HarmonyMethod(typeof(DialogueRoots),nameof(Log)));
    }
    public static void Response(Component __instance)
    {
        if(__instance!=null)Plugin.Probe?.RegisterDialogueRoot(__instance.transform.Cast<RectTransform>());
    }
    public static void Log(LogRenderer __instance)
    {
        if(__instance!=null)Plugin.Probe?.RegisterDialogueRoot(__instance.logPanel);
    }
}
