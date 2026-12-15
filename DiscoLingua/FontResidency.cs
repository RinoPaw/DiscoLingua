using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using TMPro;
using I2.Loc;

internal static class FontResidency
{
    private static readonly Dictionary<string,AssetBundle> bundles=new Dictionary<string,AssetBundle>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ready=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<int> heldIds=new HashSet<int>();
    private static readonly List<UnityEngine.Object> held=new List<UnityEngine.Object>();
    private static readonly HashSet<string> keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"english","chinese","traditionalchinese","japanese","korean","russian","arabic"};
    private static readonly HashSet<string> warned=new HashSet<string>();
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.fontresidency");
        try
        {
            h.Patch(AccessTools.Method(typeof(AssetBundle),"Unload",new[]{typeof(bool)}),prefix:new HarmonyMethod(typeof(FontResidency),nameof(Unload)));
            h.Patch(AccessTools.Method(typeof(AssetBundle),"LoadFromFile_Internal",new[]{typeof(string),typeof(uint),typeof(ulong)}),prefix:new HarmonyMethod(typeof(FontResidency),nameof(Reuse)));
            h.Patch(AccessTools.Method(typeof(LocalizationAssetBundlesManager),"GetFontBundleForLanguage",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(FontResidency),nameof(GetFont)));
            Plugin.Logger.LogInfo("Native font bundle residency hooks installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogError("Font residency hooks: "+e);throw;}
    }
    private static string Key(string path)
    {
        if(string.IsNullOrEmpty(path))return null;
        var normalized=path.Replace('\\','/').TrimEnd('/');
        var parts=normalized.Split('/');
        if(parts.Length<2||!parts[parts.Length-2].Equals("fonts",StringComparison.OrdinalIgnoreCase))return null;
        var key=parts[parts.Length-1];
        return keys.Contains(key)?key:null;
    }
    private static bool TryGet(string key,out AssetBundle bundle)
    {
        bundle=null;
        return key!=null&&bundles.TryGetValue(key,out bundle)&&bundle!=null;
    }
    public static bool Unload(AssetBundle __instance)
    {
        foreach(var b in bundles.Values)if(b!=null&&b==__instance)return false;
        return true;
    }
    public static bool Reuse(string __0,ref AssetBundle __result)
    {
        if(!TryGet(Key(__0),out var bundle))return true;
        __result=bundle;return false;
    }
    public static bool GetFont(string __0,ref AssetBundle __result)
    {
        try
        {
            string key=Key(LocalizationAssetBundlesManager.GetFontBundlePath(__0));
            if(!TryGet(key,out var b))return true;
            __result=b;return false;
        }
        catch(Exception){return true;}
    }
    private static void Hold(UnityEngine.Object obj)
    {
        if(obj==null||!heldIds.Add(obj.GetInstanceID()))return;
        obj.hideFlags|=HideFlags.DontUnloadUnusedAsset;
        held.Add(obj);
    }
    private static void HoldFont(TMP_FontAsset font)
    {
        if(font==null||heldIds.Contains(font.GetInstanceID()))return;
        Hold(font);Hold(font.material);
        if(font.atlasTextures!=null)foreach(var tex in font.atlasTextures)Hold(tex);
        var fallbacks=font.fallbackFontAssetTable;
        if(fallbacks!=null)for(int i=0;i<fallbacks.Count;i++)HoldFont(fallbacks[i]);
        font.ReadFontAssetDefinition();
    }
    internal static AssetBundle GetOrLoad(string key)
    {
        if(!TryGet(key,out var bundle))
        {
            foreach(var candidate in AssetBundle.GetAllLoadedAssetBundles_Native())
                if(candidate!=null&&Key(candidate.name)==key){bundle=candidate;break;}
            if(bundle==null)bundle=AssetBundle.LoadFromFile(Path.Combine(Application.streamingAssetsPath,"AssetBundles","Windows","fonts",key));
            if(bundle==null)return null;
            bundles[key]=bundle;
        }
        if(!ready.Contains(key))
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            int fonts=0,materials=0;
            foreach(string name in bundle.GetAllAssetNames())
            {
                if(name.EndsWith(".asset",StringComparison.OrdinalIgnoreCase))
                {
                    var font=bundle.LoadAsset<TMP_FontAsset>(name);
                    if(font!=null){HoldFont(font);fonts++;}
                }
                else if(name.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))
                {
                    var mat=bundle.LoadAsset<Material>(name);
                    if(mat!=null){Hold(mat);Hold(mat.mainTexture);materials++;}
                }
            }
            ready.Add(key);
            Plugin.Logger.LogInfo("Resident native fonts: "+key+" fonts="+fonts+" materials="+materials+" ms="+watch.Elapsed.TotalMilliseconds.ToString("F2"));
        }
        return bundle;
    }
}
