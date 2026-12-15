using System;
using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using I2.Loc;
internal static class BilingualFonts
{
    private static readonly Dictionary<string,string[]> sources=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase)
    {
        {"English",new[]{"english","sinanova-medium sdf","dobra-medium sdf"}},
        {"Chinese",new[]{"chinese","notoserifcjksc-medium sdf","notosanshans-medium sdf"}},
        {"Traditional Chinese",new[]{"traditionalchinese","notoserifcjksc-medium-zh-tw sdf","notosanshans-medium-zh-tw sdf"}},
        {"Japanese",new[]{"japanese","shipporimincho-medium sdf","bizudgothic-regular sdf"}},
        {"Korean",new[]{"korean","notoserifcjksc-medium-korean sdf","notosanscjk-medium-ko sdf"}},
        {"Russian",new[]{"russian","minionpro-medium_russian sdf","notosanshans-medium-russian sdf"}},
        {"Arabic",new[]{"arabic","notosansarabic sdf"}}
    };
    private static readonly Dictionary<string,List<TMP_FontAsset>> retained=new Dictionary<string,List<TMP_FontAsset>>(StringComparer.OrdinalIgnoreCase);
    private static readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
    private static readonly HashSet<string> warnings=new HashSet<string>();
    private static bool preparing;
    internal static void Ensure(string first,string second)
    {
        if(preparing)return;
        preparing=true;
        try{EnsureLanguage(second);EnsureLanguage(first);if(retained.Count>0)EnsureIpa();}
        catch(Exception ex){Warn("Font initialization: "+ex);}
        finally{preparing=false;}
    }
    private static void Warn(string s){if(warnings.Add(s))Plugin.Logger.LogWarning(s);}
    private static T Keep<T>(T o) where T:UnityEngine.Object
    {
        if(o!=null){o.hideFlags|=HideFlags.DontUnloadUnusedAsset;owned.Add(o);}
        return o;
    }
    private static void Register(TMP_FontAsset f)
    {
        var settings=TMP_Settings.instance;
        if(settings==null)return;
        var list=TMP_Settings.fallbackFontAssets;
        if(list==null){list=new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();settings.m_fallbackFontAssets=list;}
        if(!list.Contains(f))list.Add(f);
    }
    private static TMP_FontAsset CloneStatic(TMP_FontAsset source,Dictionary<int,TMP_FontAsset> seen)
    {
        if(source==null)return null;
        int id=source.GetInstanceID();
        if(seen.TryGetValue(id,out var found))return found;
        var clone=Keep(UnityEngine.Object.Instantiate(source));
        if(clone==null)throw new InvalidOperationException("Font clone failed");
        seen.Add(id,clone);
        clone.name="Bilingual static "+source.name;
        clone.atlasPopulationMode=AtlasPopulationMode.Static;
        var original=source.atlasTextures;
        if(original==null||original.Length==0)throw new InvalidOperationException("No baked atlas: "+source.name);
        var textures=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Texture2D>(original.Length);
        for(int i=0;i<original.Length;i++)
        {
            if(original[i]==null)throw new InvalidOperationException("Missing atlas: "+source.name);
            var src=original[i];
            textures[i]=Keep(new Texture2D(src.width,src.height,src.format,src.mipmapCount,true));
            textures[i].name="Bilingual atlas "+src.name;
            textures[i].filterMode=src.filterMode;
            textures[i].wrapMode=src.wrapMode;
            if(textures[i].width!=src.width||textures[i].height!=src.height||textures[i].format!=src.format)throw new InvalidOperationException("Atlas allocation mismatch");
            Graphics.CopyTexture(src,textures[i]);
            Plugin.Logger.LogInfo("Atlas GPU copy "+src.name+" "+src.width+"x"+src.height+" format="+src.format);
        }
        clone.atlasTextures=textures;
        clone.m_AtlasTexture=textures[0];
        clone.material=Keep(UnityEngine.Object.Instantiate(source.material));
        clone.material.mainTexture=textures[0];
        if(clone.material.mainTexture!=textures[0]||clone.atlasTexture!=textures[0])throw new InvalidOperationException("Atlas references inconsistent");
        var fallback=new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
        var old=source.fallbackFontAssetTable;
        if(old!=null)for(int i=0;i<old.Count;i++)
        {
            var child=CloneStatic(old[i],seen);
            if(child!=null&&child!=clone&&!fallback.Contains(child))fallback.Add(child);
        }
        clone.fallbackFontAssetTable=fallback;
        clone.m_CharacterLookupDictionary=null;
        clone.m_GlyphLookupDictionary=null;
        clone.ReadFontAssetDefinition();
        Plugin.Logger.LogInfo("Static font: "+clone.name+" chars="+clone.characterLookupTable.Count+" atlases="+textures.Length);
        return clone;
    }
    private static void EnsureLanguage(string language)
    {
        if(string.IsNullOrEmpty(language))return;
        if(!sources.TryGetValue(language,out var spec))spec=sources["English"];
        string key=spec[0];
        if(retained.TryGetValue(key,out var cache))
        {
            foreach(var f in cache)Register(f);
            return;
        }
        var manager=LocalizationAssetBundlesManager.Instance;
        if(manager==null||manager.sharedBundle==null)return;
        var bundle=FontResidency.GetOrLoad(key);
        if(bundle==null){Warn("Original font bundle unavailable: "+key);return;}
        try
        {
            var names=bundle.GetAllAssetNames();
            var created=new List<TMP_FontAsset>();
            var seen=new Dictionary<int,TMP_FontAsset>();
            for(int i=1;i<spec.Length;i++)
            {
                string assetPath=null;
                foreach(string name in names)
                    if(name.EndsWith("/"+spec[i]+".asset",StringComparison.OrdinalIgnoreCase)){assetPath=name;break;}
                if(assetPath==null){Warn("Original font not found: "+spec[i]);continue;}
                var obj=bundle.LoadAsset<TMP_FontAsset>(assetPath);
                if(obj==null){Warn("Original font load failed: "+spec[i]);continue;}
                var copy=CloneStatic(obj,seen);
                if(copy!=null)created.Add(copy);
            }
            if(created.Count==0)return;
            retained.Add(key,created);
            foreach(var f in created)Register(f);
            Plugin.Logger.LogInfo("Original static font family registered: "+key+" roots="+created.Count);
        }
        finally{}
    }
    private static readonly Dictionary<string,TMP_FontAsset> explicitFonts=new Dictionary<string,TMP_FontAsset>(StringComparer.OrdinalIgnoreCase);
    internal static TMP_FontAsset ForSecondary(TMP_FontAsset current,string language)
    {
        if(current==null||string.IsNullOrEmpty(language))return null;
        if(!sources.TryGetValue(language,out var spec))spec=sources["English"];
        string name=current.name.ToLowerInvariant();
        if(name.StartsWith("bilingual static "))name=name.Substring(17);
        int role=-1;
        if(name.Contains("dyslexic")||name.Contains("bizudgothic")||name.Contains("nanumsquare")||name.Contains("adys"))
            return null;
        foreach(var candidate in sources.Values)
        {
            if(candidate.Length>1&&name==candidate[1]){role=1;break;}
            if(candidate.Length>2&&name==candidate[2]){role=2;break;}
        }
        if(role<0)return null;
        if(spec[0]=="japanese"&&role==2)role=1;
        if(spec.Length<=role)role=1;
        string target=spec[role];
        if(name==target)return null;
        EnsureLanguage(language);
        if(!retained.TryGetValue(spec[0],out var list))return null;
        foreach(var font in list)
            if(font!=null&&font.name.Equals("Bilingual static "+target,StringComparison.OrdinalIgnoreCase))return font;
        return null;
    }
    internal static string ExplicitAlias(TMP_FontAsset font)
    {
        if(font==null)return null;
        string alias="DISCOLINGUAFONT"+font.GetInstanceID().ToString("X8");
        if(explicitFonts.ContainsKey(alias))return alias;
        int hash=TMP_TextParsingUtilities.GetHashCode(alias);
        var manager=MaterialReferenceManager.instance;
        if(manager==null)return null;
        manager.m_FontAssetReferenceLookup[hash]=font;
        manager.m_FontMaterialReferenceLookup[hash]=font.material;
        if(!MaterialReferenceManager.TryGetFontAsset(hash,out var found)||found!=font)return null;
        explicitFonts.Add(alias,font);
        Plugin.Logger.LogInfo("Explicit native font alias "+alias+" -> "+font.name);
        return alias;
    }
    private static readonly List<TMP_FontAsset> dictionaryFallbacks=new List<TMP_FontAsset>();
    private static bool dictionaryFontsPrepared;
    internal static void EnsureDictionaryGlyphs(TMP_FontAsset current,string text)
    {
        if(current==null||string.IsNullOrEmpty(text))return;
        try
        {
            var missing=new HashSet<char>();
            bool tag=false;
            foreach(char ch in text)
            {
                if(ch=='<'){tag=true;continue;}
                if(ch=='>'){tag=false;continue;}
                if(tag||char.IsWhiteSpace(ch)||char.IsControl(ch)||ch<128)continue;
                if(!current.HasCharacter(ch,true,false))missing.Add(ch);
            }
            if(missing.Count==0)return;
            if(!dictionaryFontsPrepared)
            {
                dictionaryFontsPrepared=true;
                foreach(string file in new[]{"simsun.ttc","msyh.ttc","simhei.ttf"})
                {
                    string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),file);
                    if(!File.Exists(path))continue;
                    try
                    {
                        var source=Keep(new Font());
                        Font.Internal_CreateFontFromPath(source,path);
                        var asset=Keep(TMP_FontAsset.CreateFontAsset(source));
                        if(asset==null)continue;
                        asset.name="DiscoLingua dictionary fallback "+file;
                        asset.atlasPopulationMode=AtlasPopulationMode.Dynamic;
                        asset.isMultiAtlasTexturesEnabled=true;
                        dictionaryFallbacks.Add(asset);
                    }
                    catch(Exception e){Warn("Dictionary font "+file+": "+e.Message);}
                }
            }
            // Keep the native font and existing fallbacks first; only supply missing glyphs.
            foreach(var font in dictionaryFallbacks)
            {
                if(missing.Count==0)break;
                var chars=new char[missing.Count];missing.CopyTo(chars);
                font.TryAddCharacters(new string(chars),false);
                Register(font);
                int supplied=0;
                foreach(char ch in chars)if(font.HasCharacter(ch,false,false)){missing.Remove(ch);supplied++;}
                if(supplied>0)Plugin.Logger.LogInfo("Dictionary fallback "+font.name+": "+supplied+" glyph(s)");
            }
            foreach(char ch in missing)Warn("Dictionary glyph unavailable: U+"+((int)ch).ToString("X4"));
        }
        catch(Exception e){Warn("Dictionary font fallback: "+e.Message);}
    }
    private static TMP_FontAsset ipa;
    internal static void EnsureIpa()
    {
        if(ipa!=null){Register(ipa);return;}
        try
        {
            var source=Keep(new Font());
            Font.Internal_CreateFontFromPath(source,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),"arial.ttf"));
            var asset=Keep(TMP_FontAsset.CreateFontAsset(source));
            if(asset==null)throw new InvalidOperationException("IPA asset creation failed");
            asset.name="Dictionary static IPA";
            string path=Path.Combine(BepInEx.Paths.PluginPath,"DiscoLingua.dictionary","ipa-characters.txt");
            string sample=File.Exists(path)?File.ReadAllText(path):"\u0259\u04d9\u028c\u014b\u03b8\u0283\u0292\u0252\u0251\u00e6\u00f0\u026a\u028a\u02c8\u02cc\u02d0\u025c";
            asset.TryAddCharacters(sample,false);
            asset.atlasPopulationMode=AtlasPopulationMode.Static;
            asset.ReadFontAssetDefinition();
            var textures=asset.atlasTextures;
            foreach(var t in textures)Keep(t);
            Keep(asset.material);
            int count=0;
            foreach(char c in sample)if(asset.HasCharacter(c,false,false))count++;
            Plugin.Logger.LogInfo("Static IPA glyph coverage: "+count+"/"+sample.Length);
            ipa=asset;Register(ipa);
        }
        catch(Exception ex){Warn("IPA initialization: "+ex);}
    }
}
