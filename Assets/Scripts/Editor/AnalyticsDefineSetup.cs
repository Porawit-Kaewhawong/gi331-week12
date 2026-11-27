using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

[InitializeOnLoad]
public static class AnalyticsDefineSetup
{
    private const string EventLogsDefine = "UNITY_ANALYTICS_EVENT_LOGS";

    static AnalyticsDefineSetup()
    {
        EditorApplication.delayCall += EnsureAnalyticsEventLogsDefine;
    }

    [MenuItem("Tools/Analytics/Enable Event Logs Define")]
    public static void EnsureAnalyticsEventLogsDefine()
    {
        BuildTargetGroup targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        if (targetGroup == BuildTargetGroup.Unknown)
        {
            return;
        }

        NamedBuildTarget namedTarget = NamedBuildTarget.FromBuildTargetGroup(targetGroup);
        string rawDefines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
        List<string> defines = new List<string>(
            rawDefines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

        if (!defines.Contains(EventLogsDefine))
        {
            defines.Add(EventLogsDefine);
            PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", defines));
            Debug.Log($"[AnalyticsDefineSetup] Added '{EventLogsDefine}' scripting define for {namedTarget.TargetName} so Unity Analytics prints server upload logs to Console.");
        }
    }
}
