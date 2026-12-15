using System;
using HarmonyLib;
using TMPro;
using Sunshine;
internal static class InventoryTextPolicy
{
    internal static bool IsDescription(TMP_Text text)
    {
        if(text==null)return false;
        var parents=text.GetComponentsInParent<InventoryTooltip>(true);
        foreach(var parent in parents)if(parent!=null&&parent.description==text)return true;
        return false;
    }
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.inventory");
        try
        {
            foreach(string name in new[]{"PrimeItem","OnLanguageChanged"})
            {
                var method=AccessTools.Method(typeof(InventoryTooltip),name);
                if(method!=null)h.Patch(method,postfix:new HarmonyMethod(typeof(InventoryTextPolicy),name=="PrimeItem"?nameof(AfterPrime):nameof(AfterLanguage)));
            }
            Plugin.Logger.LogInfo("Inventory description policy installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogWarning("Inventory policy: "+e);}
    }
    public static void AfterPrime(InventoryTooltip __instance,Sunshine.Metric.InventoryItem __0) => Apply(__instance,__0);
    public static void AfterLanguage(InventoryTooltip __instance) => Apply(__instance,InventoryTooltip.SelectedItem);
    private static void Apply(InventoryTooltip __instance,Sunshine.Metric.InventoryItem item)
    {
        try
        {
            var text=__instance.description;
            if(item==null||text==null||string.IsNullOrWhiteSpace(text.text))return;
            string original=text.text;
            string term="Items/"+item.listName+"/Description";
            string paired=Bilingual.PairInventoryDescription(term,original);
            if(paired==original)paired=Bilingual.PairInventoryDescription(item.descriptionTerm,original);
            if(paired!=original)
            {
                text.text=paired;
            }
        }
        catch(Exception e){Plugin.Logger.LogWarning("Inventory description: "+e.Message);}
    }
}
