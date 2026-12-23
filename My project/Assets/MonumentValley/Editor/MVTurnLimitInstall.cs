using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把第二关视角旋转的范围写死在场景里：初始 0°，只能往逆时针转一格（-90°），
/// 到了 -90° 就只能顺时针转回来。别的方向一律不允许。
/// 触发：工程根出现 mv_turnlimit.flag，或菜单 Monument Valley/13
/// </summary>
[InitializeOnLoad]
public static class MVTurnLimitInstall
{
    const string FlagPath = @"D:\unity_study\My project\mv_turnlimit.flag";
    const string ScenePath = "Assets/Scenes/Lvl_02.unity";

    static double nextCheck;
    static bool toldAboutPlaymode;

    static MVTurnLimitInstall() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!toldAboutPlaymode)
            {
                toldAboutPlaymode = true;
                Debug.Log("[MV] 正在播放模式，退出播放后自动写范围限制");
            }
            return;
        }

        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update -= Tick;
        Run();
    }

    [MenuItem("Monument Valley/13. 限制视角旋转只有 0° 与 -90°", false, 33)]
    static void MenuRun() => Run();

    static void Run()
    {
        bool ok = false;
        try
        {
            EditorSceneManager.SaveOpenScenes();
            var sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var turn = Object.FindFirstObjectByType<MVCameraTurn>();
            if (turn == null) throw new System.Exception("Lvl_02 里找不到 MVCameraTurn");

            turn.limitRange = true;
            turn.minSteps = -1;   // 只能往逆时针转一格
            turn.maxSteps = 0;    // 起步时不能再往顺时针转
            turn.invert = false;
            EditorUtility.SetDirty(turn);

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            ok = true;

            Debug.Log("[MV] 视角旋转已限位：0° ↔ -90°（初始只能逆时针，到 -90° 后只能顺时针回来）");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[MV] 写范围限制失败：" + e);
        }
        finally
        {
            if (ok && File.Exists(FlagPath)) File.Delete(FlagPath);
        }
    }
}