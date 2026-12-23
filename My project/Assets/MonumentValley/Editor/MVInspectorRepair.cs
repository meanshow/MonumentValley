using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;

// 一次性工具：修复“检查器面板空白”
// 触发：工程根目录放 mv_insp.flag（内容含 hard 表示强制关闭重开）
[InitializeOnLoad]
public static class MVInspectorRepair
{
    const string FlagName = "mv_insp.flag";
    static double next;

    static MVInspectorRepair()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static string FlagPath { get { return Path.Combine(Directory.GetCurrentDirectory(), FlagName); } }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 0.4;
        if (!File.Exists(FlagPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;

        string mode = "";
        try { mode = File.ReadAllText(FlagPath); } catch { }
        try { Run(mode.IndexOf("hard", StringComparison.OrdinalIgnoreCase) >= 0); }
        catch (Exception e) { Debug.LogError("[MV] 修复检查器异常: " + e); }
        try { File.Delete(FlagPath); } catch { }
    }

    static void Run(bool hard)
    {
        if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[MV] 场景已保存");
        }

        var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.InspectorWindow");
        if (t == null) { Debug.LogError("[MV] 找不到 InspectorWindow 类型"); return; }

        var wins = Resources.FindObjectsOfTypeAll(t)
            .OfType<EditorWindow>()
            .ToList();
        Debug.Log("[MV] 检查器窗口数量 = " + wins.Count + " hard=" + hard);

        foreach (var w in wins)
        {
            // 解锁
            var lp = t.GetProperty("isLocked", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (lp != null && lp.CanWrite)
            {
                try { lp.SetValue(w, false); Debug.Log("[MV] 已解除锁定"); } catch { }
            }
        }

        if (!hard)
        {
            // 软修：调用内部强制重建
            bool called = false;
            foreach (var name in new[] { "ForceRebuildInspectors", "RebuildInspectors", "ReloadInspectors" })
            {
                var m = t.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (m != null)
                {
                    try { m.Invoke(null, null); Debug.Log("[MV] 调用 " + name + " 成功"); called = true; } catch (Exception e) { Debug.LogWarning("[MV] " + name + " 失败: " + e.Message); }
                }
            }
            foreach (var w in wins) w.Repaint();
            InternalEditorUtility.RepaintAllViews();
            Debug.Log("[MV] 软修完成 called=" + called);
            return;
        }

        // 硬修：关掉再开
        foreach (var w in wins) w.Close();
        EditorApplication.delayCall += () =>
        {
            bool ok = EditorApplication.ExecuteMenuItem("Window/General/Inspector");
            if (!ok) ok = EditorApplication.ExecuteMenuItem("窗口/常规/检查器");
            if (!ok)
            {
                var nw = EditorWindow.GetWindow(t, false, "检查器", false);
                if (nw != null) nw.Show();
            }
            InternalEditorUtility.RepaintAllViews();
            Debug.Log("[MV] 检查器已重新打开 ok=" + ok);
        };
    }

    [MenuItem("Monument Valley/90. 修复检查器窗口")]
    static void MenuRepair() { Run(true); }
}