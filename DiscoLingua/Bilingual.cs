using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using BepInEx;
using TMPro;
using UnityEngine;
using Native=LocalizationCustomSystem.LocalizationManager;
using I2Manager=I2.Loc.LocalizationManager;

internal static class Bilingual
{
    internal const string Marker="<color=#B8B0A2>";
    // Same visible color, distinct provenance for native skill-name terms.
    internal const string SkillMarker="<color=#B8B0A2FF>";
    internal static int FindMarker(string text,int from=0)
    {
        if(string.IsNullOrEmpty(text)||from<0||from>=text.Length)return -1;
        int a=text.IndexOf(Marker,from,StringComparison.OrdinalIgnoreCase);
        int b=text.IndexOf(SkillMarker,from,StringComparison.OrdinalIgnoreCase);
        return a<0?b:b<0?a:Math.Min(a,b);
    }
    internal static bool IsSkillMarker(string text,int at)
    {
        return at>=0&&at+SkillMarker.Length<=text.Length&&
            string.Compare(text,at,SkillMarker,0,SkillMarker.Length,StringComparison.OrdinalIgnoreCase)==0;
    }
    internal static int MarkerLength(string text,int at)=>IsSkillMarker(text,at)?SkillMarker.Length:Marker.Length;
    internal static bool HasMarker(string text)=>FindMarker(text)>=0;
    private static readonly Dictionary<string,Dictionary<string,string>> maps=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> languages=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {"English","Chinese","Traditional Chinese","Japanese","Korean","Arabic","French","German","Polish","Portuguese (Brazil)","Russian","Spanish","Turkish"};
    private static string lastPair;
    private static bool logged;
    internal static string Primary=>I2Manager.CurrentLanguage;
    internal static string Secondary=>Native.SecondLanguage;
    internal static bool HasDistinctPair=>languages.Contains(Primary??"")&&languages.Contains(Secondary??"")&&!string.Equals(Primary,Secondary,StringComparison.OrdinalIgnoreCase);
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.bilingual");
        try
        {
            var m=AccessTools.Method(typeof(I2Manager),"TryGetTranslation",new[]{typeof(string),typeof(string).MakeByRefType(),typeof(bool),typeof(int),typeof(bool),typeof(bool),typeof(GameObject),typeof(string),typeof(bool)});
            if(m==null)throw new MissingMethodException("I2","TryGetTranslation");
            h.Patch(m,postfix:new HarmonyMethod(typeof(Bilingual),nameof(Translate)));
            foreach(var signature in new[]{new[]{typeof(string),typeof(bool),typeof(bool)},new[]{typeof(string),typeof(string)}})
            {
                var method=AccessTools.Method(typeof(Native),"GetLocalizedTerm",signature);
                if(method==null)throw new MissingMethodException("Native","GetLocalizedTerm");
                h.Patch(method,postfix:new HarmonyMethod(typeof(Bilingual),signature.Length==3?nameof(NativeCurrent):nameof(NativeExplicit)));
            }

            foreach(var name in new[]{"currentLocalizedDialogueText","currentLocalizedMenuText","subtitleText","responseButtonText"})
            {
                var method=AccessTools.PropertyGetter(typeof(PixelCrushers.DialogueSystem.DialogueEntry),name);
                if(method!=null)h.Patch(method,postfix:new HarmonyMethod(typeof(Bilingual),name.Contains("Menu")||name=="responseButtonText"?nameof(EnglishMenu):nameof(EnglishDialogue)));
            }
            InstallSettingsRefresh();
            Plugin.Logger.LogInfo("Bilingual runtime localization installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogError("Bilingual installation: "+e);}
    }
    private static string observedPrimary,observedSecondary,pendingPrimary,pendingSecondary;
    private static int requestedFrame;
    private static void InstallSettingsRefresh()
    {
        var h=new Harmony("rino.discolingua.bilingual.settings");
        try
        {
            foreach(var t in new[]{typeof(LocalizationCustomSystem.LocalizationSettingsOption),typeof(LocalizationCustomSystem.SwitchableLocalizationSettingsOption)})
                h.Patch(AccessTools.Method(t,"OnValueChanged",new[]{typeof(bool)}),prefix:new HarmonyMethod(typeof(Bilingual),nameof(BeforeOption)),postfix:new HarmonyMethod(typeof(Bilingual),nameof(AfterOption)));
            h.Patch(AccessTools.Method(typeof(LocalizationCustomSystem.SmoothLanguageSwitch),"OnLanguageChangedInOptions"),postfix:new HarmonyMethod(typeof(Bilingual),nameof(OptionEvent)));

            Plugin.Logger.LogInfo("Native secondary-language settings refresh installed.");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogError("Settings refresh hook: "+e);}
    }
    public static void BeforeOption(out string __state){__state=Primary+"|"+Secondary;}
    public static void AfterOption(string __state)
    {
        if(string.IsNullOrEmpty(__state))return;
        int i=__state.IndexOf('|');
        if(i>=0)QueueRefresh(__state.Substring(0,i),__state.Substring(i+1));
    }
    public static void OptionEvent(){QueueRefresh(observedPrimary,observedSecondary);}
    private static void QueueRefresh(string beforePrimary,string beforeSecondary)
    {
        string first=Primary,second=Secondary;
        if(string.IsNullOrEmpty(beforePrimary)||string.IsNullOrEmpty(beforeSecondary)||string.IsNullOrEmpty(first)||string.IsNullOrEmpty(second))return;
        if(first!=beforePrimary||second==beforeSecondary)return;
        if(pendingPrimary==first&&pendingSecondary==second)return;
        pendingPrimary=first;pendingSecondary=second;requestedFrame=Time.frameCount;
        Plugin.Logger.LogInfo("Secondary setting changed: "+beforeSecondary+" -> "+second+"; refresh "+first);
    }
    internal static void RefreshSettingsIfNeeded()
    {
        string first=Primary,second=Secondary;
        observedPrimary=first;observedSecondary=second;
        if(pendingPrimary==null||Time.frameCount<=requestedFrame+1)return;
        if(first!=pendingPrimary||second!=pendingSecondary){pendingPrimary=null;pendingSecondary=null;return;}
        var sw=UnityEngine.Object.FindObjectOfType<LocalizationCustomSystem.SmoothLanguageSwitch>();
        if(sw==null||!sw.isActiveAndEnabled||sw.isChangingLanguage)return;
        pendingPrimary=null;pendingSecondary=null;
        try
        {
            BilingualFonts.Ensure(first,second);
            Plugin.Probe?.ClearForLanguageRefresh();
            Native.SetLanguage(first);
            int logs=0,responses=0;
            foreach(var entry in UnityEngine.Object.FindObjectsOfType<LogEntry>())
                if(entry!=null&&entry.isActiveAndEnabled){entry.OnEntryLocalized();logs++;}
            foreach(var button in UnityEngine.Object.FindObjectsOfType<SunshineResponseButton>())
                if(button!=null&&button.isActiveAndEnabled&&button.entry!=null){button.LocalizeResponse();responses++;}
            foreach(var button in UnityEngine.Object.FindObjectsOfType<SunshineResponseButtonPageSystem>())
                if(button!=null&&button.isActiveAndEnabled&&button.entry!=null){button.LocalizeResponse();responses++;}
            Plugin.Logger.LogInfo("Settings refresh completed: "+first+" / "+second+" | native entries="+logs+" responses="+responses);
        }
        catch(Exception ex){Plugin.Logger.LogWarning("Settings refresh failed: "+ex);}
    }
    private static Dictionary<string,string> Map(string language)
    {
        if(!languages.Contains(language??""))return null;
        if(maps.TryGetValue(language,out var data))return data;
        string path=Path.Combine(Paths.PluginPath,"DiscoLingua.languages",language+".bin");
        using var file=new BinaryReader(File.OpenRead(path),Encoding.UTF8);
        if(Encoding.ASCII.GetString(file.ReadBytes(4))!="DBL1")throw new InvalidDataException(path);
        int n=file.ReadInt32();
        if(n<0||n>100000)throw new InvalidDataException("Invalid term count");
        data=new Dictionary<string,string>(n,StringComparer.Ordinal);
        for(int i=0;i<n;i++)data.Add(Read(file),Read(file));
        if(file.BaseStream.Position!=file.BaseStream.Length)throw new InvalidDataException("Trailing bytes");
        maps.Add(language,data);
        Plugin.Logger.LogInfo("Official language loaded: "+language+" / "+n);
        return data;
    }
    private static string Read(BinaryReader r)
    {
        int n=r.ReadInt32();
        if(n<0||n>2000000)throw new InvalidDataException("String length");
        byte[] bytes=r.ReadBytes(n);
        if(bytes.Length!=n)throw new EndOfStreamException();
        return Encoding.UTF8.GetString(bytes);
    }
    private static void Error(Exception e)
    {
        if(!logged){logged=true;Plugin.Logger.LogWarning("Bilingual translation: "+e);}
    }
    internal static string PairInventoryDescription(string term,string original)
    {
        if(string.IsNullOrEmpty(term)||!term.StartsWith("Items/",StringComparison.Ordinal)||!term.EndsWith("/Description",StringComparison.Ordinal))return original;
        return Compose(term,original,null);
    }
    private static string Compose(string term,string original,string language,bool applyParams=false,GameObject root=null,bool allowParams=false)
    {
        if(string.IsNullOrEmpty(term)||!term.Contains("/"))return original;
        if(HasMarker(original))return original;
        string first=Primary,second=Secondary;
        if(!languages.Contains(first??"")||!languages.Contains(second??"")||
           string.Equals(first,second,StringComparison.OrdinalIgnoreCase))return original;
        if(!string.IsNullOrEmpty(language)&&!string.Equals(first,language,StringComparison.OrdinalIgnoreCase))return original;
        var a=Map(first);var b=Map(second);
        if(a==null||b==null||!a.TryGetValue(term,out string primary)||!b.TryGetValue(term,out string secondary))return original;
        string pair=first+" -> "+second;
        if(lastPair!=pair){lastPair=pair;Plugin.Logger.LogInfo("Bilingual active pair: "+pair);}
        if(string.IsNullOrEmpty(original)||original==term)
        {
            if(!string.Equals(first,"English",StringComparison.OrdinalIgnoreCase))return original;
            original=primary;
        }
        if(primary==secondary||original==secondary)return original;

        BilingualFonts.Ensure(first,second);
        if(applyParams)I2Manager.ApplyLocalizationParams(ref secondary,root,allowParams);
        return original+"\n"+(term.StartsWith("Skills/SKILL_NAME_",StringComparison.Ordinal)?SkillMarker:Marker)+secondary+"</color>";
    }
    public static void Translate(string __0,ref string __1,bool __5,GameObject __6,string __7,bool __8,ref bool __result)
    {
        try
        {
            string original=__1;
            string combined=Compose(__0,__result?original:null,__7,__5,__6,__8);
            if(combined!=null&&combined!=original){__1=combined;__result=true;}
        }
        catch(Exception e){Error(e);}
    }
    public static void NativeCurrent(string __0,ref string __result)
    {
        try{__result=Compose(__0,__result,null);}catch(Exception e){Error(e);}
    }
    public static void NativeExplicit(string __0,string __1,ref string __result)
    {
        try{__result=Compose(__0,__result,__1);}catch(Exception e){Error(e);}
    }
    internal static string PairEntry(PixelCrushers.DialogueSystem.DialogueEntry entry,string original,bool menu)
    {
        if(entry==null||string.IsNullOrWhiteSpace(original)||HasMarker(original)||string.IsNullOrEmpty(Primary)||string.IsNullOrEmpty(Secondary)||Primary==Secondary)return original;
        string id=null;
        var fields=entry.fields;
        if(fields==null)return original;
        for(int i=0;i<fields.Count;i++)
        {
            var field=fields[i];
            if(field!=null&&field.title=="Articy Id"){id=field.value;break;}
        }
        if(string.IsNullOrEmpty(id))return original;
        var map=Map(Primary);
        var other=Map(Secondary);
        if(map==null||other==null)return original;
        foreach(string field in menu?new[]{"Menu Text","Dialogue Text","Alternate1","Alternate2","Alternate3","Alternate4"}:new[]{"Dialogue Text","Alternate1","Alternate2","Alternate3","Alternate4","Menu Text"})
        {
            string key=field+"/"+id;
            if(!map.TryGetValue(key,out var raw)||!string.Equals(raw,original,StringComparison.Ordinal))continue;
            string value=Compose(key,original,null);
            return value;
        }
        return original;
    }
    public static void EnglishDialogue(PixelCrushers.DialogueSystem.DialogueEntry __instance,ref string __result)
    {
        try{__result=PairEntry(__instance,__result,false);}catch(Exception e){Error(e);}
    }
    public static void EnglishMenu(PixelCrushers.DialogueSystem.DialogueEntry __instance,ref string __result)
    {
        try{__result=PairEntry(__instance,__result,true);}catch(Exception e){Error(e);}
    }
    internal static bool IsEnglishAt(string raw,int offset)
    {
        try
        {
            string first=Primary,second=Secondary;
            bool primary=string.Equals(first,"English",StringComparison.OrdinalIgnoreCase);
            bool secondary=string.Equals(second,"English",StringComparison.OrdinalIgnoreCase);
            if(!primary&&!secondary)return false;
            if(string.IsNullOrEmpty(raw)||offset<0||offset>=raw.Length)return primary;
            int mark=Math.Max(raw.LastIndexOf(Marker,offset,StringComparison.OrdinalIgnoreCase),raw.LastIndexOf(SkillMarker,offset,StringComparison.OrdinalIgnoreCase));
            if(mark>=0&&offset>=mark+MarkerLength(raw,mark))
            {
                int depth=1;
                for(int at=mark+MarkerLength(raw,mark);at<offset;)
                {
                    int open=raw.IndexOf('<',at);
                    if(open<0||open>=offset)break;
                    int close=raw.IndexOf('>',open+1);
                    if(close<0||close>=offset)break;
                    string tag=raw.Substring(open,close-open+1);
                    if(tag.StartsWith("<color=",StringComparison.OrdinalIgnoreCase))depth++;
                    else if(tag.Equals("</color>",StringComparison.OrdinalIgnoreCase)&&--depth==0)break;
                    at=close+1;
                }
                if(depth>0)return secondary;
            }
            return primary;
        }
        catch(Exception e){Error(e);return false;}
    }
}
