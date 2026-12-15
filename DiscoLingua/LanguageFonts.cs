using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;

internal static class LanguageFonts
{
    private const string TagPrefix="<font=DISCOLINGUAFONT";
    private static readonly HashSet<string> logged=new HashSet<string>();
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.languagefonts");
        try
        {
            var hook=new HarmonyMethod(typeof(LanguageFonts),nameof(Assign));
            hook.priority=Priority.Last;
            h.Patch(AccessTools.PropertySetter(typeof(TMP_Text),"text"),prefix:hook);
            h.Patch(AccessTools.Method(typeof(TMP_Text),"SetText",new[]{typeof(string),typeof(bool)}),prefix:hook);
            Plugin.Logger.LogInfo("Language-specific native font rendering installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogWarning("Language font install: "+e);}
    }
    public static void Assign(TMP_Text __instance,ref string __0)
    {
        if(__instance==null||string.IsNullOrEmpty(__0)||!Bilingual.HasMarker(__0)||__0.Contains(TagPrefix))return;
        try
        {
            if(!__instance.richText||!Bilingual.HasDistinctPair)return;
            if(InventoryTextPolicy.IsDescription(__instance))return;
            var font=BilingualFonts.ForSecondary(__instance.font,Bilingual.Secondary);
            if(font==null)return;
            string alias=BilingualFonts.ExplicitAlias(font);
            if(alias==null)return;
            string opening="<font="+alias+">";
            int from=0;
            while(true)
            {
                int mark=Bilingual.FindMarker(__0,from);
                if(mark<0)break;
                int start=mark+Bilingual.MarkerLength(__0,mark),at=start,depth=1,end=-1;
                while(at<__0.Length)
                {
                    int open=__0.IndexOf('<',at);
                    if(open<0)break;
                    int close=__0.IndexOf('>',open+1);
                    if(close<0)break;
                    string tag=__0.Substring(open,close-open+1);
                    if(tag.StartsWith("<color=",StringComparison.OrdinalIgnoreCase))depth++;
                    else if(tag.Equals("</color>",StringComparison.OrdinalIgnoreCase)&&--depth==0){end=open;break;}
                    at=close+1;
                }
                if(end<0)break;
                __0=__0.Insert(end,"</font>").Insert(start,opening);
                from=end+opening.Length+7;
            }
        }
        catch(Exception e){if(logged.Add("assign:"+e.Message))Plugin.Logger.LogWarning("Language font assign: "+e);}
    }
}
