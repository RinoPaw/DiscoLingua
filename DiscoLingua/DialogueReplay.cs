using System;
using System.Collections.Generic;
using HarmonyLib;
using PixelCrushers.DialogueSystem;
using TMPro;
using UnityEngine;
using VOTool;

internal static class DialogueReplay
{
    internal const string LinkId="rino_vo_replay";
    private static readonly HashSet<string> reported=new HashSet<string>();
    internal static void Install()
    {
        var h=new Harmony("rino.discolingua.replay");
        try
        {
            foreach(string name in new[]{"FormatLogEntry","FormatCheckEntry","FormatCheckResultEntry"})
            {
                var m=AccessTools.Method(typeof(LogEntry),name,new[]{typeof(FinalEntry)});
                if(m==null)throw new MissingMethodException("LogEntry."+name);
                h.Patch(m,postfix:new HarmonyMethod(typeof(DialogueReplay),nameof(Format)));
            }
            Plugin.Logger.LogInfo("Native dialogue replay installed (ordinary and check entries).");
        }
        catch(Exception e){h.UnpatchSelf();Plugin.Logger.LogWarning("Dialogue replay install: "+e);}
    }
    private static void Warn(Exception e)
    {
        if(reported.Add(e.Message))Plugin.Logger.LogWarning("Dialogue replay: "+e);
    }
    public static void Format(FinalEntry __0,ref string __result)
    {
        try
        {
            if(__0==null||__0.entry==null||__0.OnlyCheck||string.IsNullOrWhiteSpace(__0.spokenLine)||string.IsNullOrEmpty(__result)||__result.Contains(LinkId))return;
            bool voiced=VoiceOverClipsPlayer.HaveVoiceClip(__0.entry);
            if(!voiced)return;
            __result+=" <link="+LinkId+"><color=#E2AD7A>[>]</color></link>";
            if(reported.Add("format"))Plugin.Logger.LogInfo("Replay marker appended to voiced dialogue.");
        }
        catch(Exception e){Warn(e);}
    }
    internal static bool IsReplayAt(TextMeshProUGUI text,Vector3 pos,Camera cam)
    {
        if(text==null||text.textInfo==null||text.textInfo.linkCount==0)return false;
        int index=TMP_TextUtilities.FindIntersectingLink(text,pos,cam);
        return index>=0&&index<text.textInfo.linkCount&&text.textInfo.linkInfo[index].GetLinkID()==LinkId;
    }
    internal static bool Play(TextMeshProUGUI text)
    {
        try
        {
            var log=text.GetComponentInParent<LogEntry>();
            var entry=log?.Entry?.entry;
            if(entry==null||!VoiceOverClipsPlayer.HaveVoiceClip(entry))return false;
            VoiceOverClipsPlayer.StopVoiceClipIfOneIsAlreadyPlaying();
            bool ok=VoiceOverClipsPlayer.PlayVoiceClip(entry);
            Plugin.Logger.LogInfo("Dialogue replay request "+entry.conversationID+":"+entry.id+" accepted="+ok);
            return ok;
        }
        catch(Exception e){Warn(e);return false;}
    }
}
