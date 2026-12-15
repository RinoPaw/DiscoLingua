using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

internal static class OrbHoverHold
{
    private sealed class Entry
    {
        internal OrbUiElement Orb;
        internal FloatTemplate Float;
        internal FloatLabel Label;
        internal bool Held,TickSeen;
    }
    private static OrbUiElement spawning;
    private static readonly Dictionary<IntPtr,Entry> byLabel=new Dictionary<IntPtr,Entry>();
    private static readonly Dictionary<IntPtr,Entry> byTween=new Dictionary<IntPtr,Entry>();
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.orb.hover");
        try
        {
            h.Patch(AccessTools.Method(typeof(OrbUiElement),"SpawnFloatText"),prefix:new HarmonyMethod(typeof(OrbHoverHold),nameof(Spawn)),finalizer:new HarmonyMethod(typeof(OrbHoverHold),nameof(SpawnDone)));
            h.Patch(AccessTools.Method(typeof(FloatFactory),"ShowLocalizedFloat",new[]{typeof(string),typeof(string),typeof(Transform),typeof(Vector3),typeof(float)}),postfix:new HarmonyMethod(typeof(OrbHoverHold),nameof(Created)));
            h.Patch(AccessTools.Method(typeof(FloatLabel),"WaitAndFadeout"),prefix:new HarmonyMethod(typeof(OrbHoverHold),nameof(Wait)));
            h.Patch(AccessTools.Method(typeof(Voidforge.Tween),"OnUpdate"),prefix:new HarmonyMethod(typeof(OrbHoverHold),nameof(Tick)));
            foreach(var name in new[]{"Hide","Cleanup","OnEnable"})
                h.Patch(AccessTools.Method(typeof(FloatTemplate),name),prefix:new HarmonyMethod(typeof(OrbHoverHold),nameof(Clear)));
            Plugin.Logger.LogInfo("Orb hover hold installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogWarning("Orb hover hold installation: "+e);}
    }
    public static void Spawn(OrbUiElement __instance,out OrbUiElement __state)
    {
        __state=spawning;spawning=__instance;
    }
    public static void SpawnDone(OrbUiElement __state){spawning=__state;}
    public static void Created(FloatTemplate __result)
    {
        if(spawning==null||__result==null||__result.label==null)return;
        var label=__result.label;
        if(!byLabel.TryGetValue(label.Pointer,out var e)||e.Orb!=spawning)
        {
            Forget(label);
            e=new Entry{Orb=spawning,Label=label};
            byLabel[label.Pointer]=e;
        }
        e.Float=__result;
        RegisterTween(e);
        Plugin.Logger.LogInfo("Orb floater tracked: "+__result.name);
    }
    public static void Wait(FloatLabel __instance)
    {
        if(__instance==null)return;
        if(!byLabel.TryGetValue(__instance.Pointer,out var e))
        {
            if(spawning==null)return;
            e=new Entry{Orb=spawning,Label=__instance};
            byLabel[__instance.Pointer]=e;
        }
        RegisterTween(e);
    }
    private static void RegisterTween(Entry e)
    {
        if(e.Label==null)return;
        var a=e.Label.alpha;
        if(a==null)return;
        for(int i=0;i<a.Count;i++)
        {
            var tween=a[i];
            if(tween!=null)byTween[tween.Pointer]=e;
        }
        Plugin.Logger.LogInfo("Orb fade tracked: "+a.Count);
    }
    private static void Forget(FloatLabel label)
    {
        if(label==null||!byLabel.TryGetValue(label.Pointer,out var e))return;
        byLabel.Remove(label.Pointer);
        var remove=new List<IntPtr>();
        foreach(var p in byTween)if(p.Value==e)remove.Add(p.Key);
        foreach(var k in remove)byTween.Remove(k);
    }
    public static void Clear(FloatTemplate __instance)
    {
        if(__instance!=null)Forget(__instance.label);
    }
    private static bool Hovered(Entry e)
    {
        if(!Application.isFocused||e.Orb==null||!e.Orb.isActiveAndEnabled)return false;
        if(e.Orb.isHovered)return true;
        if(e.Float==null||!e.Float.isActiveAndEnabled)return false;
        var t=e.Float._text;
        if(t==null||!t.isActiveAndEnabled||t.canvasRenderer.cull)return false;
        var canvas=t.canvas;
        if(canvas==null)return false;
        var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera??Camera.main;
        return RectTransformUtility.RectangleContainsScreenPoint(t.rectTransform,Input.mousePosition,cam);
    }
    public static bool Tick(Voidforge.Tween __instance)
    {
        if(__instance==null||!byTween.TryGetValue(__instance.Pointer,out var e))return true;
        try
        {
            if(e.Label==null||e.Float==null||!e.Float.isActiveAndEnabled||e.Orb==null)
            {
                byTween.Remove(__instance.Pointer);
                if(e.Label!=null)Forget(e.Label);
                return true;
            }
            bool hold=Hovered(e);
            if(!e.TickSeen){e.TickSeen=true;Plugin.Logger.LogInfo("Orb native fade tick reached | time="+__instance.tweenTime+" hover="+hold);}
            if(hold!=e.Held)
            {
                e.Held=hold;
                Plugin.Logger.LogInfo(hold?"Orb fade paused on hover":"Orb fade resumed");
            }
            return !hold;
        }
        catch(Exception ex)
        {
            byTween.Remove(__instance.Pointer);
            Plugin.Logger.LogWarning("Orb fade hold: "+ex.Message);
            return true;
        }
    }
}
