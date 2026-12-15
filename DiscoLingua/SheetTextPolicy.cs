using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;

internal static class SheetTextPolicy
{
    private enum Mode { Unchanged, Single, Dual }
    private static readonly HashSet<string> logged=new HashSet<string>();
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.sheet.ui");
        try
        {
            var prefix=new HarmonyMethod(typeof(SheetTextPolicy),nameof(Assign));
            h.Patch(AccessTools.PropertySetter(typeof(TMP_Text),"text"),prefix:prefix);
            h.Patch(AccessTools.Method(typeof(TMP_Text),"SetText",new[]{typeof(string),typeof(bool)}),prefix:prefix);
            Plugin.Logger.LogInfo("Character and thought UI control policy installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogError("Sheet UI policy: "+e);}
    }
    private static bool In(TMP_Text text,Transform root)
    {
        return root!=null&&(text.transform==root||text.transform.IsChildOf(root));
    }
    private static T Parent<T>(TMP_Text t) where T:Component
    {
        var items=t.GetComponentsInParent<T>(true);
        return items!=null&&items.Length>0?items[0]:null;
    }
    private static bool Has<T>(TMP_Text t) where T:Component
    {
        return Parent<T>(t)!=null;
    }
    private static Mode Resolve(TMP_Text t)
    {
        var c=Parent<CharacterSheetInfoPanel>(t);
        if(c!=null)
            return t==c.smallTitleText||t==c.textArea||t==c.infoText||In(t,c.largeTitle)||In(t,c.smallTitle)?Mode.Dual:Mode.Single;
        var i=Parent<Pages.Common.Charsheet.SkillInfoPage>(t);
        if(i!=null)return t==i.titleText||t==i.shortDescription||t==i.longDescription?Mode.Dual:Mode.Single;
        var o=Parent<SkillPortraitOverviewPanel>(t);
        if(o!=null)return t==o.titleText?Mode.Dual:Mode.Single;
        var d=Parent<Sunshine.ThoughtCabinetTooltip>(t);
        if(d!=null)return t==d.description?Mode.Dual:Mode.Single;
        var p=Parent<Pages.Gameplay.THC.THCDetailsPage>(t);
        if(p!=null)return t==p.description?Mode.Dual:Mode.Single;
        var s=Parent<Sunshine.Views.ThoughtSplashScreenView>(t);
        if(s!=null)return t==s.completionDescriptionText?Mode.Dual:Mode.Single;
        var sp=Parent<Pages.Gameplay.THC.THCSplashscreenPage>(t);
        if(sp!=null)return t==sp.conclusionText?Mode.Dual:Mode.Single;
        if(Has<StatPanel>(t)||Has<SkillPortraitPanel>(t)||Has<SkillPanel>(t)||
           Has<DiscoPages.Elements.Charsheet.PageSystemStatPanel>(t)||
           Has<DiscoPages.Elements.SkillPortraitPanelPageSystem>(t)||
           Has<CharsheetView>(t)||Has<Sunshine.Views.CharacterSheetView>(t)||
           Has<Pages.Common.Charsheet.CharsheetPage>(t)||Has<Pages.Common.Charsheet.SkillOverviewPage>(t)||
           Has<Sunshine.ThoughtSlot>(t)||Has<DiscoPages.Elements.THC.PageSystemThoughtSlot>(t)||
           Has<DiscoPages.Elements.THC.PageSystemThoughtOceanSlot>(t)||Has<Sunshine.AllThoughtsList>(t)||
           Has<Sunshine.Views.ThoughtCabinetView>(t)||Has<Pages.Gameplay.THC.THCPage>(t)||Has<Pages.Gameplay.THC.THCListPage>(t))
            return Mode.Single;
        return Mode.Unchanged;
    }
    private static string Single(string value,bool skillsOnly=false)
    {
        int from=0;
        while(true)
        {
            int start=Bilingual.FindMarker(value,from);
            if(start<0)break;
            int at=start+Bilingual.MarkerLength(value,start),depth=1;
            while(at<value.Length&&depth>0)
            {
                int open=value.IndexOf('<',at);
                if(open<0)break;
                int end=value.IndexOf('>',open+1);
                if(end<0)break;
                string tag=value.Substring(open,end-open+1);
                if(tag.StartsWith("<color=",StringComparison.OrdinalIgnoreCase))depth++;
                else if(tag.Equals("</color>",StringComparison.OrdinalIgnoreCase))depth--;
                at=end+1;
            }
            if(depth!=0)break;
            if(skillsOnly&&!Bilingual.IsSkillMarker(value,start)){from=at;continue;}
            int cut=start;
            if(cut>0&&value[cut-1]=='\n'){cut--;if(cut>0&&value[cut-1]=='\r')cut--;}
            value=value.Remove(cut,at-cut);
            from=cut;
        }
        return value;
    }
    public static void Assign(TMP_Text __instance,ref string __0)
    {
        if(__instance==null||string.IsNullOrEmpty(__0)||!Bilingual.HasMarker(__0))return;
        try
        {
            if(Has<SunshineResponseButton>(__instance)||Has<SunshineResponseButtonPageSystem>(__instance))
            {
                string single=Single(__0,true);
                if(single!=__0)
                {
                    __0=single;
                    if(logged.Add("response check single"))Plugin.Logger.LogInfo("Response check label single; bilingual body retained.");
                }
                return;
            }
            if(Has<Sunshine.InventoryTooltip>(__instance)||Has<Sunshine.Views.InventoryView>(__instance)||
               Has<Pages.Gameplay.Inventory.InventoryPage>(__instance)||Has<Pages.Gameplay.Inventory.InventoryItemsPage>(__instance))
            {
                __0=Single(__0,true);
                return;
            }
            var mode=Resolve(__instance);
            if(mode==Mode.Unchanged)return;
            if(mode==Mode.Single)__0=Single(__0);
            string key=__instance.gameObject.name+" | "+mode;
            if(logged.Add(key))Plugin.Logger.LogInfo("Sheet control "+key);
        }
        catch(Exception ex){if(logged.Add("error"))Plugin.Logger.LogWarning("Sheet control policy: "+ex);}
    }
}
