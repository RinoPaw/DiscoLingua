using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using PixelCrushers.DialogueSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[BepInPlugin("rino.discolingua","Disco Lingua","0.4.36")]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;
    internal static DiscoLingua Probe;
    public override void Load()
    {
        Logger=Log;
        Probe=AddComponent<DiscoLingua>();
        FontResidency.Install();
        Bilingual.Install();
        SheetTextPolicy.Install();
        InventoryTextPolicy.Install();
        LanguageFonts.Install();
        ResponseClickGuard.Install();
        DialogueDragGuard.Install();
        UnderlineSnap.Install();
        OrbHoverHold.Install();
        DialogueReplay.Install();
        DialogueRoots.Install();
        DiscoLingua.WarmDictionary();
        Log.LogInfo("DiscoLingua 0.4.36: runtime bilingual localization and dictionary.");
    }
}

public sealed class DiscoLingua : MonoBehaviour
{
    public DiscoLingua(IntPtr ptr):base(ptr){}
    private static readonly Regex WordRx=new Regex(@"[\u3400-\u9FFF\uF900-\uFAFF\u3040-\u30FF]|(?:(?![\u3400-\u9FFF\uF900-\uFAFF\u3040-\u30FF])[\p{L}\p{M}\p{N}])+(?:['\u2019-](?:(?![\u3400-\u9FFF\uF900-\uFAFF\u3040-\u30FF])[\p{L}\p{M}\p{N}])+)*");
    private static readonly Regex EnglishWordRx=new Regex(@"\A[A-Za-z]+(?:['\u2019-][A-Za-z]+)*\z");
    private static readonly Regex BoundRx=new Regex(@"(?:[.!?]+[\x22\u2019\u201d)]*(?:[\t ]+|$)|[\u3002\uFF01\uFF1F]+[\u201D\u300D\u300F]*|[\r\n]+)");
    private sealed class Word
    {
        internal TextMeshProUGUI Text;
        internal int Start, Length;
        internal string Value, Block;
    }
    private sealed class Edit
    {
        internal TextMeshProUGUI Text;
        internal string Original, Applied;
    }
    private Word hover, selection;
    private string lastLanguagePair;
    private Sunshine.GenericTooltip nativeTooltip;
    private Sunshine.TooltipSource nativeSource;
    private TooltipDescription nativeDescription;
    private bool tooltipInspected;
    private Button tooltipCopy;
    private readonly List<Image> copyStrokes=new List<Image>();
    private string copyText;
    private float copiedUntil;
    private Vector4 oldTitleMargin;
    private TextMeshProUGUI copyTitle;
    private CanvasGroup tooltipRevealGate;
    private Canvas.WillRenderCanvases tooltipRenderCallback;
    private readonly List<Edit> edits=new List<Edit>();
    private readonly List<TextMeshProUGUI> texts=new List<TextMeshProUGUI>();
    private readonly List<RectTransform> dialogueRoots=new List<RectTransform>();
    private bool rootsReady;
    private float nextScan,nextProbe;
    private static bool Same(Word a,Word b)
    {
        return a==b||(a!=null&&b!=null&&a.Text==b.Text&&a.Start==b.Start&&a.Length==b.Length&&a.Block==b.Block);
    }
    private void Update()
    {
        try
        {
            Bilingual.RefreshSettingsIfNeeded();
            if(!Application.isFocused){SetState(null,selection);return;}
            bool click=Input.GetMouseButtonDown(0);
            if(!click&&Time.unscaledTime<nextProbe)return;
            nextProbe=Time.unscaledTime+0.05f;
            CheckTextChanges();
            CompleteLookup();
            string pair=Bilingual.Primary+"|"+Bilingual.Secondary;
            if(pair!=lastLanguagePair){SetState(null,null);texts.Clear();nextScan=0;lastLanguagePair=pair;}
            if(!DialogueManager.IsConversationActive){SetState(null,null);texts.Clear();dialogueRoots.Clear();rootsReady=false;nextScan=0;return;}
            if(click||Time.unscaledTime>=nextScan)
            {
                nextScan=Time.unscaledTime+0.4f;
                RefreshDialogueTexts();
            }
            if(HandleCopyPointer(Input.mousePosition,click))return;
            if(click&&TryReplay(Input.mousePosition)){SetState(null,selection);return;}
            var word=Hit(Input.mousePosition);
            var next=selection;
            if(click)
            {
                if(word!=null&&IsResponseText(word.Text)){SetState(word,selection);return;}
                if(word==null||Same(word,selection))next=null;
                else if(!Interactive(word.Text.gameObject)&&!Interactive(Raycast(Input.mousePosition)))next=word;

            }
            SetState(word,next);
        }
        catch(Exception ex){Plugin.Logger.LogError("DiscoLingua: "+ex);}
    }
    [HideFromIl2Cpp]
    internal void ClearForLanguageRefresh(){SetState(null,null);texts.Clear();nextScan=0;}
    private void OnDisable(){SetState(null,null);}
    private void OnApplicationFocus(bool focus){if(!focus)SetState(null,selection);}
    private void AddDialogueTextRoot(RectTransform root)
    {
        if(root==null||!root.gameObject.activeInHierarchy)return;
        foreach(var t in root.GetComponentsInChildren<TextMeshProUGUI>(false))
            if(t!=null&&!texts.Exists(existing=>existing==t))texts.Add(t);
    }
    [HideFromIl2Cpp]
    internal void RegisterDialogueRoot(RectTransform root)
    {
        if(root!=null&&!dialogueRoots.Exists(r=>r==root)){dialogueRoots.Add(root);nextScan=0;}
    }
    private void DiscoverDialogueRoots()
    {
        rootsReady=true;
        foreach(var logger in UnityEngine.Object.FindObjectsOfType<Sunshine.ConversationLogger>())
            if(logger!=null&&logger.isActiveAndEnabled){RegisterDialogueRoot(logger.FODialogueUI);if(logger.ScrollController!=null)RegisterDialogueRoot(logger.ScrollController.content);if(logger.logRenderer!=null)RegisterDialogueRoot(logger.logRenderer.logPanel);}
        foreach(var logger in UnityEngine.Object.FindObjectsOfType<DiscoPages.Elements.Dialogue.ConversationLoggerPageSystem>())
            if(logger!=null&&logger.isActiveAndEnabled){if(logger.psScrollController!=null)RegisterDialogueRoot(logger.psScrollController.content);if(logger.logRenderer!=null)RegisterDialogueRoot(logger.logRenderer.logPanel);}
        foreach(var page in UnityEngine.Object.FindObjectsOfType<Pages.Gameplay.Dialogue.DialoguePage>())
            if(page!=null&&page.isActiveAndEnabled){RegisterDialogueRoot(page.dialoguePanel);if(page.psScrollController!=null)RegisterDialogueRoot(page.psScrollController.content);if(page.psLogRenderer!=null)RegisterDialogueRoot(page.psLogRenderer.logPanel);}
        foreach(var response in UnityEngine.Object.FindObjectsOfType<SunshineResponseButton>())
            if(response!=null&&response.isActiveAndEnabled)RegisterDialogueRoot(response.transform.Cast<RectTransform>());
        foreach(var response in UnityEngine.Object.FindObjectsOfType<SunshineResponseButtonPageSystem>())
            if(response!=null&&response.isActiveAndEnabled)RegisterDialogueRoot(response.transform.Cast<RectTransform>());
    }
    private void RefreshDialogueTexts()
    {
        texts.Clear();
        if(!rootsReady)DiscoverDialogueRoots();
        dialogueRoots.RemoveAll(r=>r==null);
        foreach(var root in dialogueRoots)AddDialogueTextRoot(root);
        if(selection!=null&&!texts.Exists(t=>t==selection.Text))SetState(null,null);
    }
    [HideFromIl2Cpp]
    private bool TryReplay(Vector3 pos)
    {
        var ray=Raycast(pos);
        if(Interactive(ray))return false;
        TextMeshProUGUI best=null;
        foreach(var t in texts)
        {
            if(t==null||!t.isActiveAndEnabled||t.canvasRenderer.cull||!t.text.Contains(DialogueReplay.LinkId))continue;
            var cam=CameraFor(t);
            if(!VisibleAt(t,pos,cam)||!DialogueReplay.IsReplayAt(t,pos,cam))continue;
            if(t.GetComponentInParent<LogEntry>()==null)continue;
            if(best==null||t.depth>best.depth)best=t;
        }
        if(best==null)return false;
        DialogueReplay.Play(best);
        return true;
    }
    private static Camera CameraFor(TextMeshProUGUI t)
    {
        var canvas=t.canvas;
        return canvas==null||canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera??Camera.main;
    }
    private static bool VisibleAt(TextMeshProUGUI t,Vector3 pos,Camera cam)
    {
        var point=new Vector2(pos.x,pos.y);
        if(!RectTransformUtility.RectangleContainsScreenPoint(t.rectTransform,point,cam))return false;
        foreach(var mask in t.GetComponentsInParent<RectMask2D>(false))
            if(mask.isActiveAndEnabled&&!RectTransformUtility.RectangleContainsScreenPoint(mask.rectTransform,point,cam))return false;
        return true;
    }
    [HideFromIl2Cpp]
    private Word Hit(Vector3 pos)
    {
        Word result=null;
        int layer=int.MinValue,order=int.MinValue,depth=int.MinValue;
        foreach(var t in texts)
        {
            if(t==null||!t.isActiveAndEnabled||t.canvasRenderer.cull||string.IsNullOrEmpty(t.text))continue;
            var cam=CameraFor(t);
            if(!VisibleAt(t,pos,cam))continue;
            if(IsResponseText(t)&&!Bilingual.HasDistinctPair)continue;
            if(!FindWordRectangle(t,pos,cam,out var token,out var block,out _))continue;
            var canvas=t.canvas;
            var root=canvas!=null?canvas.rootCanvas:null;
            int l=root!=null?SortingLayer.GetLayerValueFromID(root.sortingLayerID):0;
            int o=canvas!=null?canvas.sortingOrder:0;
            int d=t.depth;
            if(result!=null&&(l<layer||(l==layer&&(o<order||(o==order&&d<depth)))))continue;
            result=new Word{Text=t,Start=token.Index,Length=token.Length,Value=token.Value,Block=block};
            layer=l;order=o;depth=d;
        }
        return result;
    }
    private static bool IsResponseText(TextMeshProUGUI t)
    {
        return t!=null&&(t.gameObject.GetComponentInParent(Il2CppType.Of<SunshineResponseButton>(),false)!=null||
            t.gameObject.GetComponentInParent(Il2CppType.Of<SunshineResponseButtonPageSystem>(),false)!=null);
    }
    [HideFromIl2Cpp]
    internal bool HandleResponseClick(Button button,PointerEventData e)
    {
        if(!DialogueManager.IsConversationActive||!Bilingual.HasDistinctPair||e==null||e.button!=PointerEventData.InputButton.Left)return false;
        Component response=null;
        foreach(var r in UnityEngine.Object.FindObjectsOfType<SunshineResponseButton>())
            if(r!=null&&r.isActiveAndEnabled&&r.button==button){response=r;break;}
        if(response==null)
            foreach(var r in UnityEngine.Object.FindObjectsOfType<SunshineResponseButtonPageSystem>())
                if(r!=null&&r.isActiveAndEnabled&&r.button==button){response=r;break;}
        if(response==null)return false;
        Vector3 pos=new Vector3(e.position.x,e.position.y,0);
        Word word=null;
        bool englishLine=false;
        int depth=int.MinValue;
        foreach(var t in response.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            if(t==null||!t.isActiveAndEnabled||t.canvasRenderer.cull)continue;
            var cam=CameraFor(t);
            if(!VisibleAt(t,pos,cam))continue;
            if(FindWordRectangle(t,pos,cam,out var token,out var block,out _)&&t.depth>=depth)
            {
                word=new Word{Text=t,Start=token.Index,Length=token.Length,Value=token.Value,Block=block};
                depth=t.depth;
            }
            else if(IsEnglishLineAt(t,pos,cam))englishLine=true;
        }
        if(word==null&&!englishLine)return false;
        try
        {
            CheckTextChanges();
            if(word!=null)SetState(word,Same(word,selection)?null:word);
            else SetState(null,null);
        }
        catch(Exception ex){Plugin.Logger.LogWarning("Response lookup: "+ex.Message);}
        return true;
    }
    private static bool IsEnglishLineAt(TextMeshProUGUI t,Vector3 pos,Camera cam)
    {
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(t.rectTransform,new Vector2(pos.x,pos.y),cam,out var point))return false;
        var info=t.textInfo;
        for(int n=0;n<info.lineCount&&n<t.maxVisibleLines;n++)
        {
            var row=info.lineInfo[n];
            if(point.y<row.descender||point.y>row.ascender)continue;
            bool latin=false,other=false;
            float left=float.PositiveInfinity,right=float.NegativeInfinity;
            for(int i=Math.Max(0,row.firstCharacterIndex);i<=row.lastCharacterIndex&&i<info.characterCount&&i<t.maxVisibleCharacters;i++)
            {
                var ch=info.characterInfo[i];
                char c=ch.character;
                if((c>='A'&&c<='Z')||(c>='a'&&c<='z')){if(Bilingual.IsEnglishAt(t.text,ch.index))latin=true;else other=true;}
                else if(char.IsLetter(c))other=true;
                if(!ch.isVisible)continue;
                left=Mathf.Min(left,Mathf.Min(ch.origin,ch.xAdvance));
                right=Mathf.Max(right,Mathf.Max(ch.origin,ch.xAdvance));
            }
            if(latin&&!other&&point.x>=left&&point.x<=right)return true;
        }
        return false;
    }
    private static bool Interactive(GameObject g)
    {
        return g!=null&&(
            g.GetComponentInParent(Il2CppType.Of<IPointerClickHandler>(),false)!=null||
            g.GetComponentInParent(Il2CppType.Of<IPointerDownHandler>(),false)!=null||
            g.GetComponentInParent(Il2CppType.Of<IPointerUpHandler>(),false)!=null);
    }
    private static GameObject Raycast(Vector3 pos)
    {
        var es=EventSystem.current;
        if(es==null)return null;
        var data=new PointerEventData(es);
        data.position=new Vector2(pos.x,pos.y);
        var hits=new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        es.RaycastAll(data,hits);
        return hits.Count>0?hits[0].gameObject:null;
    }
    private static bool FindWordRectangle(TextMeshProUGUI t,Vector3 pos,Camera cam,out Match token,out string rendered,out int hit)
    {
        token=null;rendered=null;hit=-1;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(t.rectTransform,new Vector2(pos.x,pos.y),cam,out Vector2 point))return false;
        var info=t.textInfo;
        int count=info.characterCount;
        if(count<=0||info.lineCount<=0)return false;
        int limit=Math.Min(count,t.maxVisibleCharacters);
        var chars=info.characterInfo;
        var lines=info.lineInfo;
        var sb=new StringBuilder(count);
        for(int i=0;i<count;i++)sb.Append(chars[i].character);
        rendered=sb.ToString();
        float best=float.PositiveInfinity;
        foreach(Match m in WordRx.Matches(rendered))
        {
            if(!EnglishWordRx.IsMatch(m.Value)||!Bilingual.IsEnglishAt(t.text,chars[m.Index].index))continue;
            if(m.Index>=limit)break;
            int end=Math.Min(m.Index+m.Length,limit);
            for(int i=m.Index;i<end;)
            {
                int line=chars[i].lineNumber;
                int j=i+1;
                while(j<end&&chars[j].lineNumber==line)j++;
                if(line<0||line>=info.lineCount||line>=lines.Length||line>=t.maxVisibleLines){i=j;continue;}
                var row=lines[line];
                float bottom=row.descender,top=row.ascender;
                if(point.y<bottom||point.y>top){i=j;continue;}
                float left=float.PositiveInfinity,right=float.NegativeInfinity;
                int nearest=-1;
                float nearestDist=float.PositiveInfinity;
                for(int k=i;k<j;k++)
                {
                    var ch=chars[k];
                    if(!ch.isVisible)continue;
                    float a=Mathf.Min(ch.origin,ch.xAdvance),b=Mathf.Max(ch.origin,ch.xAdvance);
                    if(b-a<=0.0001f){a=ch.bottomLeft.x;b=ch.topRight.x;}
                    left=Mathf.Min(left,a);right=Mathf.Max(right,b);
                    float d=Mathf.Abs(point.x-(a+b)*0.5f);
                    if(d<nearestDist){nearestDist=d;nearest=k;}
                }
                if(nearest>=0&&point.x>=left&&point.x<right)
                {
                    float score=Mathf.Abs(point.y-(top+bottom)*0.5f);
                    if(score<best){best=score;token=m;hit=nearest;}
                }
                i=j;
            }
        }
        return token!=null;
    }


    private void CheckTextChanges()
    {
        bool changed=false;
        foreach(var edit in edits)
        {
            if(edit.Text!=null&&edit.Text.isActiveAndEnabled&&edit.Text.text==edit.Applied)continue;
            if(hover!=null&&hover.Text==edit.Text)hover=null;
            if(selection!=null&&selection.Text==edit.Text)selection=null;
            changed=true;
        }
        if(changed){Restore();Apply();if(selection==null)HideNativeTooltip();}
    }
    [HideFromIl2Cpp]
    private void SetState(Word h,Word s)
    {
        if(Same(h,hover)&&Same(s,selection))return;
        bool selectionChanged=!Same(s,selection);
        Restore();
        hover=h;selection=s;
        Apply();
        if(selectionChanged){lookupCancel?.Cancel();pendingLookup=null;lookupWord=null;HideNativeTooltip();if(selection!=null)LogWord(selection);}
    }
    private void Restore()
    {
        UnderlineSnap.Clear();
        foreach(var edit in edits)
        {
            var t=edit.Text;
            if(t==null||t.text!=edit.Applied)continue;
            t.text=edit.Original;
            if(t.isActiveAndEnabled)t.ForceMeshUpdate(false,true);
        }
        edits.Clear();
    }
    private void Apply()
    {
        if(selection!=null)Style(selection.Text);
        if(hover!=null&&(selection==null||hover.Text!=selection.Text))Style(hover.Text);
    }
    private static bool Contains(Word word,TextMeshProUGUI t,int i)
    {
        return word!=null&&word.Text==t&&i>=word.Start&&i<word.Start+word.Length;
    }
    private void Style(TextMeshProUGUI t)
    {
        if(t==null||!t.isActiveAndEnabled||!t.richText)return;
        string raw=t.text;
        var info=t.textInfo;
        var runs=new List<(int start,int end,string open,string close)>();
        for(int i=0;i<info.characterCount;i++)
        {
            bool h=Contains(hover,t,i),s=Contains(selection,t,i);
            if(!h&&!s)continue;
            var ch=info.characterInfo[i];
            int a=ch.index,b=a+ch.stringLength;
            if(a<0||b<=a||b>raw.Length)continue;
            string open="",close="";
            if(h){open+="<mark=#E2AD7A38>";close="</mark>"+close;}
            if(s){open+="<color=#E2AD7A><u color=#E2AD7A>";close="</u></color>"+close;}
            else if(h)
            {
                var c=ch.color;
                byte r=(byte)Mathf.Lerp(c.r,244,0.35f),g=(byte)Mathf.Lerp(c.g,216,0.35f),v=(byte)Mathf.Lerp(c.b,177,0.35f);
                open+="<color=#"+r.ToString("X2")+g.ToString("X2")+v.ToString("X2")+">";close="</color>"+close;
            }
            if(runs.Count>0)
            {
                var last=runs[runs.Count-1];
                if(a<last.end)continue;
                if(a==last.end&&open==last.open){runs[runs.Count-1]=(last.start,b,open,close);continue;}
            }
            runs.Add((a,b,open,close));
        }
        if(runs.Count==0)return;
        var sb=new StringBuilder(raw);
        for(int i=runs.Count-1;i>=0;i--)
        {
            var run=runs[i];sb.Insert(run.end,run.close);sb.Insert(run.start,run.open);
        }
        string applied=sb.ToString();
        t.text=applied;
        string assigned=t.text;
        edits.Add(new Edit{Text=t,Original=raw,Applied=assigned});
        if(selection!=null&&selection.Text==t)UnderlineSnap.Track(t,selection.Start,selection.Length,assigned);
        t.ForceMeshUpdate(false,true);
    }
    private sealed class LookupResult
    {
        internal string Display,Error;
        internal double Milliseconds;
    }
    private Task<LookupResult> pendingLookup;
    private CancellationTokenSource lookupCancel;
    private Word lookupWord;
    private static string DictionaryPath=>System.IO.Path.Combine(Paths.PluginPath,"DiscoLingua.dictionary","ecdict.db");
    [HideFromIl2Cpp]
    internal static void WarmDictionary()
    {
        string path=DictionaryPath;
        _=Task.Run(()=>{
            var watch=System.Diagnostics.Stopwatch.StartNew();
            try
            {
                long bytes=EnglishDictionary.WarmMemory(path);
                Plugin.Logger.LogInfo("Dictionary resident snapshot bytes="+bytes+" ms="+watch.Elapsed.TotalMilliseconds.ToString("F2"));
                watch.Restart();
                foreach(string word in new[]{"the","thought","covered","mirror","went"})EnglishDictionary.Lookup(path,word,out _);
                Plugin.Logger.LogInfo("Dictionary background warmup ms="+watch.Elapsed.TotalMilliseconds.ToString("F2"));
            }
            catch(Exception e){Plugin.Logger.LogWarning("Dictionary background warmup: "+e.Message);}
        });
    }
    [HideFromIl2Cpp]
    private void LogWord(Word word)
    {
        lookupWord=word;
        lookupCancel=new CancellationTokenSource();
        var token=lookupCancel.Token;
        string value=word.Value,path=DictionaryPath;
        pendingLookup=Task.Run(()=>{
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var result=new LookupResult();
            try{EnglishDictionary.Lookup(path,value,out result.Display,()=>token.IsCancellationRequested);}
            catch(Exception e){result.Error=e.Message;}
            result.Milliseconds=watch.Elapsed.TotalMilliseconds;
            return result;
        });
    }
    private void CompleteLookup()
    {
        if(pendingLookup==null||!pendingLookup.IsCompleted)return;
        var job=pendingLookup;
        var word=lookupWord;
        pendingLookup=null;lookupWord=null;
        if(!Same(word,selection))return;
        var result=job.GetAwaiter().GetResult();
        if(result.Milliseconds>100)Plugin.Logger.LogDebug("Slow dictionary lookup: "+result.Milliseconds.ToString("F2")+" ms");
        if(result.Error!=null){Plugin.Logger.LogWarning("Dictionary lookup failed: "+result.Error);return;}
        if(result.Display!=null)ShowNativeTooltip(result.Display);
    }

    private void ShowNativeTooltip(string content)
    {
        try
        {
            var tip=Sunshine.GenericTooltip.Singleton;
            if(tip==null||tip.Title==null||tip.Description==null||selection==null||selection.Text==null)
            {Plugin.Logger.LogWarning("Native GenericTooltip unavailable.");return;}
            var g=selection.Text.gameObject;
            if(g.GetComponent<Sunshine.TooltipSource>()!=null||g.GetComponent<TooltipDescription>()!=null)
            {Plugin.Logger.LogWarning("Selected text already has original tooltip source.");return;}
            if(tip.gameObject.activeInHierarchy&&tip.Source!=null)
            {Plugin.Logger.LogWarning("Native tooltip is occupied.");return;}
            int split=content.IndexOf('\n');
            string title=split<0?content:content.Substring(0,split);
            string body=split<0?"":content.Substring(split+1);
            nativeDescription=g.AddComponent<TooltipDescription>();
            nativeDescription.title=title;
            nativeDescription.Description=body;
            nativeDescription.NumericInfo="";
            nativeSource=g.AddComponent<Sunshine.TooltipSource>();
            nativeSource.tooltipType=TooltipType.GENERIC;
            nativeSource.tooltipDelay=0f;
            nativeSource.enabled=false;
            nativeTooltip=tip;
            tooltipInspected=false;
            copyText=selection.Value;
            BilingualFonts.Ensure(Bilingual.Primary,"Chinese");
            BilingualFonts.EnsureIpa();
            BilingualFonts.EnsureDictionaryGlyphs(tip.Description.font,body);
            tooltipRevealGate=tip.gameObject.AddComponent<CanvasGroup>();
            tooltipRevealGate.alpha=0f;
            tooltipRevealGate.blocksRaycasts=false;
            tooltipRevealGate.interactable=false;
            tooltipRenderCallback=Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Canvas.WillRenderCanvases>((Action)PrepareTooltipForRender);
            Canvas.willRenderCanvases+=tooltipRenderCallback;
            tip.Show(nativeSource,selection.Text.rectTransform,true);
            try{CreateCopyButton(tip);}catch(Exception e){Plugin.Logger.LogWarning("Copy control: "+e.Message);RemoveCopyButton();}
        }
        catch(Exception ex){Plugin.Logger.LogWarning("Native tooltip show: "+ex);HideNativeTooltip();}
    }
    private void PrepareTooltipForRender()
    {
        var tip=nativeTooltip;
        var gate=tooltipRevealGate;
        if(tip==null||nativeSource==null||gate==null)return;
        try
        {
            if(tip.Source!=nativeSource)
            {
                if(tooltipInspected||tip.Source!=null)ReleaseTooltipGate();
                return;
            }
            if(!tip.gameObject.activeInHierarchy)return;
            if(!tooltipInspected&&!string.Equals(tip.Title.text,nativeDescription.title,StringComparison.OrdinalIgnoreCase))return;
            bool positioned=PositionDictionaryTooltip(tip);
            gate.alpha=positioned?1f:0f;
            gate.blocksRaycasts=positioned;
            gate.interactable=positioned;
            if(positioned&&!tooltipInspected)
            {
                tooltipInspected=true;
            }
        }
        catch(Exception ex)
        {
            gate.alpha=0f;
            gate.blocksRaycasts=false;
            if(!tooltipInspected)Plugin.Logger.LogWarning("Tooltip render preparation: "+ex.Message);
        }
    }
    private static RectTransform CopyRect(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size)
    {
        var obj=new GameObject(name,Il2CppType.Of<RectTransform>());
        obj.layer=parent.gameObject.layer;
        var rect=obj.transform.Cast<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=anchor;
        rect.pivot=new Vector2(0.5f,0.5f);
        rect.anchoredPosition=position;
        rect.sizeDelta=size;
        return rect;
    }
    private void CopyStroke(RectTransform parent,float x,float y,float w,float h)
    {
        var r=CopyRect(parent,"Stroke",new Vector2(0.5f,0.5f),new Vector2(x,y),new Vector2(w,h));
        var image=r.gameObject.AddComponent<Image>();
        image.color=new Color(0.85f,0.72f,0.56f,1f);
        image.raycastTarget=false;
        copyStrokes.Add(image);
    }
    private void CreateCopyButton(Sunshine.GenericTooltip tip)
    {
        var r=CopyRect(tip.rectTransform,"DiscoLingua Copy",new Vector2(1,1),new Vector2(-21,-19),new Vector2(28,28));
        var layout=r.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout=true;
        var hitArea=r.gameObject.AddComponent<Image>();
        hitArea.color=Color.clear;
        hitArea.raycastTarget=true;
        tooltipCopy=r.gameObject.AddComponent<Button>();
        tooltipCopy.targetGraphic=hitArea;
        tooltipCopy.transition=Selectable.Transition.None;
        var nav=tooltipCopy.navigation;nav.mode=Navigation.Mode.None;tooltipCopy.navigation=nav;
        // Hollow overlapping pages: draw the exposed back-page contour only.
        CopyStroke(r,-3,9,12,1.35f);
        CopyStroke(r,-9,3,1.35f,12);
        CopyStroke(r,-5.5f,-3,7,1.35f);
        CopyStroke(r,3,7,1.35f,4);
        CopyStroke(r,3,5,12,1.35f);
        CopyStroke(r,-3,-2,1.35f,14);
        CopyStroke(r,9,-2,1.35f,14);
        CopyStroke(r,3,-9,12,1.35f);
        copyTitle=tip.Title;oldTitleMargin=copyTitle.margin;
        var margin=oldTitleMargin;margin.z+=32;copyTitle.margin=margin;
        r.SetAsLastSibling();
    }
    private bool HandleCopyPointer(Vector3 position,bool click)
    {
        if(tooltipCopy==null||nativeTooltip==null||nativeSource==null||
           nativeTooltip.Source!=nativeSource||!tooltipInspected||!tooltipCopy.gameObject.activeInHierarchy)return false;
        var rect=tooltipCopy.transform.Cast<RectTransform>();
        bool over=RectTransformUtility.RectangleContainsScreenPoint(rect,new Vector2(position.x,position.y),CameraFor(nativeTooltip.Description));
        if(click&&over&&!string.IsNullOrEmpty(copyText))
        {
            GUIUtility.systemCopyBuffer=copyText;
            copiedUntil=Time.unscaledTime+0.8f;
            Plugin.Logger.LogInfo("Dictionary tooltip copied.");
        }
        Color tint=Time.unscaledTime<copiedUntil?
            new Color(0.56f,0.79f,0.59f,1f):over?new Color(1f,0.87f,0.70f,1f):new Color(0.85f,0.72f,0.56f,1f);
        foreach(var stroke in copyStrokes)if(stroke!=null)stroke.color=tint;
        return over;
    }
    private void RemoveCopyButton()
    {
        if(copyTitle!=null)copyTitle.margin=oldTitleMargin;
        copyTitle=null;
        if(tooltipCopy!=null)UnityEngine.Object.DestroyImmediate(tooltipCopy.gameObject);
        tooltipCopy=null;copyStrokes.Clear();copyText=null;copiedUntil=0;
    }
    private void ReleaseTooltipGate()
    {
        RemoveCopyButton();
        var callback=tooltipRenderCallback;
        tooltipRenderCallback=null;
        try{if(callback!=null)Canvas.willRenderCanvases-=callback;}catch(Exception ex){Plugin.Logger.LogWarning("Tooltip callback cleanup: "+ex.Message);}
        var gate=tooltipRevealGate;
        tooltipRevealGate=null;
        if(gate!=null){gate.alpha=1f;UnityEngine.Object.DestroyImmediate(gate);}
    }
    private static void GetScreenBounds(RectTransform rt,Camera cam,out Vector2 min,out Vector2 max)
    {
        var r=rt.rect;
        var a=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(new Vector3(r.xMin,r.yMin,0)));
        var b=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(new Vector3(r.xMax,r.yMax,0)));
        min=Vector2.Min(a,b);max=Vector2.Max(a,b);
    }
    private bool PositionDictionaryTooltip(Sunshine.GenericTooltip tip)
    {
        if(selection==null||selection.Text==null||tip.rectTransform==null)return false;
        var text=selection.Text;
        var rt=tip.rectTransform;
        var cam=CameraFor(text);
        var tipCam=CameraFor(tip.Description);
        RectTransform dialogue=text.rectTransform;
        foreach(var scroll in text.GetComponentsInParent<ScrollRect>(true))
            if(scroll!=null)dialogue=scroll.transform.Cast<RectTransform>();
        foreach(var page in UnityEngine.Object.FindObjectsOfType<Pages.Gameplay.Dialogue.DialoguePage>())
            if(page!=null&&page.dialoguePanel!=null&&text.transform.IsChildOf(page.dialoguePanel))
                dialogue=page.dialoguePanel;
        GetScreenBounds(dialogue,cam,out var dialogueMin,out var dialogueMax);
        GetScreenBounds(rt,tipCam,out var min,out var max);
        float width=max.x-min.x,height=max.y-min.y;
        if(width<=0||height<=0||height>Screen.height-16)return false;
        if(width>dialogueMin.x-20&&width>Screen.width-dialogueMax.x-20)return false;
        float top=dialogueMax.y;
        if(selection.Start<text.textInfo.characterCount)
        {
            var ch=text.textInfo.characterInfo[selection.Start];
            top=RectTransformUtility.WorldToScreenPoint(cam,text.rectTransform.TransformPoint(new Vector3(ch.origin,ch.ascender,0))).y;
        }
        float x=width<=dialogueMin.x-20?dialogueMin.x-width-12:dialogueMax.x+12;
        float y=Mathf.Clamp(top-height,8,Mathf.Max(8,Screen.height-height-8));
        var delta=new Vector2(x-min.x,y-min.y);
        tip.followMouseCursor=false;
        tip.positionNeedsUpdate=false;
        if(delta.sqrMagnitude>=0.25f)
        {
            var pivot=RectTransformUtility.WorldToScreenPoint(tipCam,rt.position);
            if(!RectTransformUtility.ScreenPointToWorldPointInRectangle(rt,pivot+delta,tipCam,out var world))return false;
            rt.position=world;
        }
        GetScreenBounds(rt,tipCam,out var actualMin,out var actualMax);
        return actualMin.x>=7&&actualMin.y>=7&&actualMax.x<=Screen.width-7&&actualMax.y<=Screen.height-7&&(actualMax.x<=dialogueMin.x-8||actualMin.x>=dialogueMax.x+8);
    }
    private void HideNativeTooltip()
    {
        var tip=nativeTooltip;
        var source=nativeSource;
        nativeTooltip=null;nativeSource=null;
        try
        {
            if(tip!=null&&source!=null&&tip.Source==source)tip.Hide(source);
        }
        catch(Exception ex){Plugin.Logger.LogWarning("Native tooltip hide: "+ex.Message);}
        ReleaseTooltipGate();
        if(source!=null)UnityEngine.Object.DestroyImmediate(source);
        if(nativeDescription!=null)UnityEngine.Object.DestroyImmediate(nativeDescription);
        nativeDescription=null;
    }
    private static string SentenceAt(string text,int start,int length)
    {
        int a=0,b=text.Length;
        foreach(Match m in BoundRx.Matches(text))
        {
            if(m.Index+m.Length<=start)a=m.Index+m.Length;
            else if(m.Index>=start+length){b=m.Index+m.Length;break;}
        }
        return text.Substring(a,b-a).Trim();
    }
}
internal static class DialogueDragGuard
{
    private static bool logged;
    private static bool failed;
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.drag");
        try
        {
            foreach(string name in new[]{"OnBeginDrag","OnDrag","OnEndDrag"})
            {
                var m=AccessTools.Method(typeof(ScrollRect),name,new[]{typeof(PointerEventData)});
                if(m==null)throw new MissingMethodException("ScrollRect",name);
                h.Patch(m,prefix:new HarmonyMethod(typeof(DialogueDragGuard),nameof(ScrollPrefix)));
            }
            foreach(string name in new[]{"OnBeginDrag","OnDrag","OnEndDrag"})
            {
                var m=AccessTools.Method(typeof(VerticalStepScrollView),name,new[]{typeof(PointerEventData)});
                if(m==null)throw new MissingMethodException("VerticalStepScrollView",name);
                h.Patch(m,prefix:new HarmonyMethod(typeof(DialogueDragGuard),nameof(StepPrefix)));
            }
            Plugin.Logger.LogInfo("Dialogue drag guard installed; wheel and scrollbar unchanged.");
        }
        catch(Exception ex){h.UnpatchSelf();Plugin.Logger.LogError("Drag guard installation failed: "+ex);}
    }
    private static bool IsDialogue(ScrollRect target)
    {
        if(target==null)return false;
        foreach(var logger in UnityEngine.Object.FindObjectsOfType<Sunshine.ConversationLogger>())
            if(logger!=null&&logger.ScrollController==target)return true;
        foreach(var logger in UnityEngine.Object.FindObjectsOfType<DiscoPages.Elements.Dialogue.ConversationLoggerPageSystem>())
            if(logger!=null&&logger.psScrollController==target)return true;
        foreach(var page in UnityEngine.Object.FindObjectsOfType<Pages.Gameplay.Dialogue.DialoguePage>())
            if(page!=null&&page.psScrollController==target)return true;
        return false;
    }
    private static bool Allow(ScrollRect target,PointerEventData e)
    {
        try
        {
            if(e==null||e.button!=PointerEventData.InputButton.Left||!IsDialogue(target))return true;
            if(!logged){logged=true;Plugin.Logger.LogInfo("Blocked dialogue content drag: "+target.gameObject.name);}
            return false;
        }
        catch(Exception ex)
        {
            if(!failed){failed=true;Plugin.Logger.LogWarning("Drag guard lookup failed; preserving game input: "+ex);}
            return true;
        }
    }
    public static bool ScrollPrefix(ScrollRect __instance,PointerEventData __0)=>Allow(__instance,__0);
    public static bool StepPrefix(VerticalStepScrollView __instance,PointerEventData __0)=>Allow(__instance.scrollRect,__0);
}





















internal static class ResponseClickGuard
{
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.response");
        try
        {
            var method=AccessTools.Method(typeof(Button),nameof(Button.OnPointerClick),new[]{typeof(PointerEventData)});
            if(method==null)throw new MissingMethodException("Button","OnPointerClick");
            h.Patch(method,prefix:new HarmonyMethod(typeof(ResponseClickGuard),nameof(Prefix)));
            Plugin.Logger.LogInfo("Bilingual-only English response text click guard installed.");
        }
        catch(Exception ex){h.UnpatchSelf();Plugin.Logger.LogError("Response click guard: "+ex);}
    }
    public static bool Prefix(Button __instance,PointerEventData __0)
    {
        try{return Plugin.Probe==null||!Plugin.Probe.HandleResponseClick(__instance,__0);}
        catch(Exception ex){Plugin.Logger.LogWarning("Response click guard: "+ex.Message);return true;}
    }
}
