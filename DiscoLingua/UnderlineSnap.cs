using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using HarmonyLib;
using Il2CppInterop.Runtime;
internal static class UnderlineSnap
{
    private sealed class Segment
    {
        internal int Index,Count;
        internal Vector3[] Original;
        internal Vector3 Offset;
    }
    private static TextMeshProUGUI target;
    private static int start,length;
    private static bool generating,working,reported,failed;
    private static string expected;
    private static readonly List<Segment> ranges=new List<Segment>();
    private static Canvas.WillRenderCanvases callback;
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.underline.snap");
        try
        {
            var generate=AccessTools.Method(typeof(TextMeshProUGUI),"GenerateTextMesh",Type.EmptyTypes);
            var draw=AccessTools.Method(typeof(TMP_Text),"DrawUnderlineMesh",new[]{typeof(Vector3),typeof(Vector3),typeof(int).MakeByRefType(),typeof(float),typeof(float),typeof(float),typeof(float),typeof(Color32)});
            if(generate==null||draw==null)throw new MissingMethodException("TMP underline geometry");
            h.Patch(generate,prefix:new HarmonyMethod(typeof(UnderlineSnap),nameof(Begin)),postfix:new HarmonyMethod(typeof(UnderlineSnap),nameof(End)));
            h.Patch(draw,prefix:new HarmonyMethod(typeof(UnderlineSnap),nameof(BeforeDraw)),postfix:new HarmonyMethod(typeof(UnderlineSnap),nameof(AfterDraw)));
            Plugin.Logger.LogInfo("Native underline pixel alignment installed.");
        }
        catch(Exception e){h.UnpatchSelf();failed=true;Plugin.Logger.LogWarning("Underline hooks: "+e.Message);}
    }
    internal static void Track(TextMeshProUGUI t,int s,int n,string text)
    {
        if(failed)return;
        target=t;start=s;length=n;expected=text;
        ranges.Clear();
        if(callback==null)
        {
            callback=DelegateSupport.ConvertDelegate<Canvas.WillRenderCanvases>((Action)Apply);
            Canvas.willRenderCanvases+=callback;
        }
    }
    internal static void Clear()
    {
        target=null;expected=null;generating=false;ranges.Clear();
    }
    public static void Begin(TextMeshProUGUI __instance)
    {
        if(target==null||__instance!=target)return;
        ranges.Clear();generating=__instance.text==expected;
    }
    public static void BeforeDraw(TMP_Text __instance,ref int __2,out int __state)
    {
        __state=generating&&target!=null&&__instance.Pointer==target.Pointer?__2:-1;
    }
    public static void AfterDraw(TMP_Text __instance,ref int __2,int __state)
    {
        if(__state>=0&&__2>__state&&__2-__state==12)
            ranges.Add(new Segment{Index=__state,Count=__2-__state});
    }
    public static void End(TextMeshProUGUI __instance)
    {
        if(target==null||__instance!=target||!generating)return;
        generating=false;
        try
        {
            var info=target.textInfo;
            var selected=new HashSet<int>();
            var others=new HashSet<int>();
            for(int i=0;i<info.characterCount;i++)
            {
                var c=info.characterInfo[i];
                if((c.style&FontStyles.Underline)==0||!c.isVisible)continue;
                if(i>=start&&i<start+length)selected.Add(c.underlineVertexIndex);
                else others.Add(c.underlineVertexIndex);
            }
            var vertices=info.meshInfo[0].vertices;
            ranges.RemoveAll(r=>!selected.Contains(r.Index)||others.Contains(r.Index)||r.Index<0||r.Index+r.Count>vertices.Length);
            foreach(var r in ranges)
            {
                r.Original=new Vector3[r.Count];
                for(int i=0;i<r.Count;i++)r.Original[i]=vertices[r.Index+i];
            }
            if(ranges.Count>0&&!reported){reported=true;Plugin.Logger.LogInfo("Underline native ranges captured: "+ranges.Count+" / "+ranges[0].Count+" vertices");}
            Apply();
        }
        catch(Exception e){ranges.Clear();Plugin.Logger.LogWarning("Underline capture: "+e.Message);}
    }
    private static void Apply()
    {
        if(working||generating||target==null||ranges.Count==0||!target.isActiveAndEnabled||target.canvasRenderer.cull||target.text!=expected)return;
        working=true;
        try
        {
            var rt=target.rectTransform;
            var canvas=target.canvas;
            if(canvas==null)return;
            var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera??Camera.main;
            var vertices=target.textInfo.meshInfo[0].vertices;
            bool changed=false;
            foreach(var r in ranges)
            {
                if(r.Original==null||r.Index+r.Count>vertices.Length)continue;
                bool valid=true;
                for(int i=0;i<r.Count;i++)if((vertices[r.Index+i]-r.Original[i]-r.Offset).sqrMagnitude>0.0001f){valid=false;break;}
                if(!valid)continue;
                float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
                foreach(var v in r.Original)
                {
                    float y=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(v)).y;
                    bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);
                }
                float center=(bottom+top)*0.5f;
                float delta=Mathf.Floor(center)+0.5f-center;
                var point=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(r.Original[0]));
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,point,cam,out var a)||
                   !RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,point+new Vector2(0,delta),cam,out var b))continue;
                var offset=new Vector3(b.x-a.x,b.y-a.y,0);
                if((offset-r.Offset).sqrMagnitude<0.00000001f)continue;
                for(int i=0;i<r.Count;i++)vertices[r.Index+i]=r.Original[i]+offset;
                r.Offset=offset;changed=true;
            }
            if(changed)target.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
        catch(Exception e){ranges.Clear();Plugin.Logger.LogWarning("Underline alignment: "+e.Message);}
        finally{working=false;}
    }
}
