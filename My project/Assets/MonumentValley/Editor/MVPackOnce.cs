using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 Lvl_01 打成 Windows 可执行 demo。
///   分辨率固定 1920×960（2:1）—— 相机的正交构图是按这个宽高比调出来的，
///   窗口可以随意改尺寸的话，画面左右会多露或少露，摆好的东西会跑位。
/// 触发：工程根出现 mv_pack.flag
/// </summary>
[InitializeOnLoad]
public static class MVPackOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_pack.flag";
    const string ScenePath = "Assets/Scenes/Lvl_01.unity";
    const string OutDir = @"D:\unity_study\Build\MV_Lvl01";
    const string ExeName = "MonumentValley.exe";

    static double nextCheck;

    static MVPackOnce()
    {
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update += Tick;
    }

    /// <summary>
    /// 兜底：编译一结束就检查一次。update 轮询在编辑器持续导入资产时会被饿死，
    /// DidReloadScripts 在域重载后必定执行，更可靠。
    /// </summary>
    [UnityEditor.Callbacks.DidReloadScripts]
    static void OnReload()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        Debug.Log("[MV] 由 DidReloadScripts 触发打包");
        try { Pack(); }
        catch (System.Exception e) { Debug.LogError("[MV] 打包失败：" + e); }
        Debug.Log("[MV] pack done");
    }

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        Run();
    }

    static void Run()
    {
        try { Pack(); }
        catch (System.Exception e) { Debug.LogError("[MV] 打包失败：" + e); }
        if (File.Exists(FlagPath)) File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        Debug.Log("[MV] pack done");
    }

    // 备注：每次改动场景后重新打包，只需在工程根放一个 mv_pack.flag 并触发一次脚本重编译。
    static void Pack()
    {
        Directory.CreateDirectory(OutDir);

        // 0. 先把当前打开的场景落盘，避免把"内存里的改动"漏掉
        try { UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); }
        catch (System.Exception e) { Debug.LogWarning("[MV] 保存场景失败：" + e.Message); }

        // 1. 产品信息与窗口
        PlayerSettings.companyName = "DoubaoStudy";
        PlayerSettings.productName = "MonumentValley";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 960;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.runInBackground = true;

        // 2. 场景列表：只放第一关，且排在第一位
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true)
        };

        // 3. 构建
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;

        Debug.Log($"[MV] 打包结果：{s.result}，耗时 {s.totalTime.TotalSeconds:F1}s，" +
                  $"大小 {s.totalSize / (1024.0 * 1024.0):F1} MB，输出 {s.outputPath}");
        if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            Debug.LogError("[MV] 打包未成功，看 Console 里的 error/exception 行");
    }
}
