using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class MVPackBothOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_pack_both.flag";
    const string StatusPath = @"D:\unity_study\Build\mv_pack_both_status.txt";
    static double nextCheck;

    static MVPackBothOnce()
    {
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update += Tick;
    }

    [UnityEditor.Callbacks.DidReloadScripts]
    static void OnReload()
    {
        if (!File.Exists(FlagPath)) return;
        Run();
    }

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        Run();
    }

    static void Run()
    {
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        Directory.CreateDirectory(Path.GetDirectoryName(StatusPath));
        File.WriteAllText(StatusPath, "START " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine);
        try
        {
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            ConfigurePlayer();
            BuildOne("Lvl_01", @"D:\unity_study\Build\MV_Lvl01");
            BuildOne("Lvl_02", @"D:\unity_study\Build\MV_Lvl02");
            File.AppendAllText(StatusPath, "DONE " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine);
            Debug.Log("[MV] 两关打包流程结束");
        }
        catch (Exception e)
        {
            File.AppendAllText(StatusPath, "ERROR " + e + Environment.NewLine);
            Debug.LogError("[MV] 两关打包失败：" + e);
        }
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "DoubaoStudy";
        PlayerSettings.productName = "MonumentValley";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 960;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.runInBackground = true;
    }

    static void BuildOne(string level, string outDir)
    {
        string scene = "Assets/Scenes/" + level + ".unity";
        if (!File.Exists(scene)) throw new FileNotFoundException("找不到场景", scene);
        Directory.CreateDirectory(outDir);
        File.AppendAllText(StatusPath, "BUILD " + level + Environment.NewLine);
        Debug.Log("[MV] 开始打包 " + level);

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { scene },
            locationPathName = Path.Combine(outDir, "MonumentValley.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary s = report.summary;
        string line = string.Format("{0} {1} {2:F1}s {3:F1}MB {4}{5}", level, s.result,
            s.totalTime.TotalSeconds, s.totalSize / (1024.0 * 1024.0), s.outputPath, Environment.NewLine);
        File.AppendAllText(StatusPath, line);
        Debug.Log("[MV] " + line);
        if (s.result != BuildResult.Succeeded)
            throw new Exception(level + " 打包结果：" + s.result);
    }
}
