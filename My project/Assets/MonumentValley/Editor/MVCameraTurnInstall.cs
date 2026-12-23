using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把「视角转 90°」装到第二关的相机上。
/// 只做三件事：
///   1. Main Camera 上挂 MVCameraTurn（引用它自己的 IsometricCameraRig）
///   2. 把「整图」上原来那个 MVOrbit 停用（否则 Q/E 会同时转地图和转视角）
///   3. 存场景
/// 触发：工程根出现 mv_turn.flag，或菜单 Monument Valley/12
/// </summary>
[InitializeOnLoad]
public static class MVCameraTurnInstall
{
    const string FlagPath = @"D:\unity_study\My project\mv_turn.flag";
    const string ScenePath = "Assets/Scenes/Lvl_02.unity";

    static double nextCheck;
    static bool toldAboutPlaymode;

    static MVCameraTurnInstall() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        // 播放模式里改不了场景，等退出播放；flag 留着
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!toldAboutPlaymode)
            {
                toldAboutPlaymode = true;
                Debug.Log("[MV] 正在播放模式，退出播放后自动装「视角旋转」");
            }
            return;
        }

        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update -= Tick;
        Run();
    }

    [MenuItem("Monument Valley/12. 第二关装上视角旋转", false, 32)]
    static void MenuRun() => Run();

    static void Run()
    {
        bool ok = false;
        try
        {
            EditorSceneManager.SaveOpenScenes();
            var sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var cam = Camera.main;
            if (cam == null) throw new System.Exception("Lvl_02 里找不到 Main Camera");

            var rig = cam.GetComponent<IsometricCameraRig>();
            if (rig == null) rig = Object.FindFirstObjectByType<IsometricCameraRig>();

            var turn = cam.GetComponent<MVCameraTurn>();
            if (turn == null) turn = cam.gameObject.AddComponent<MVCameraTurn>();
            turn.rig = rig;
            turn.useKeys = true;
            turn.clockwiseKey = KeyCode.E;
            turn.counterClockwiseKey = KeyCode.Q;
            turn.showButtons = true;
            EditorUtility.SetDirty(turn);

            // 旧的地图旋转和它抢同一个 Q/E，先停用（组件留着，随时能勾回来）
            var lvl = GameObject.Find("Lvl_02");
            var world = lvl != null ? lvl.transform.Find("World") : null;
            var rootT = world != null ? world.Find("整图") : null;
            if (rootT != null)
            {
                var orbit = rootT.GetComponent<MVOrbit>();
                if (orbit != null && orbit.enabled)
                {
                    orbit.enabled = false;
                    Debug.Log("[MV] 已停用「整图」上的 MVOrbit（它和视角旋转抢 Q/E）；" +
                              "想恢复地图旋转，在 Inspector 里勾回它即可");
                }
            }

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            ok = true;

            Debug.Log("[MV] 视角旋转已装好：相机 " + cam.name + " 挂 MVCameraTurn，" +
                      "Q 逆时针 / E 顺时针，各转 90°，也可以点左下角按钮");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[MV] 装视角旋转失败：" + e);
        }
        finally
        {
            if (ok && File.Exists(FlagPath)) File.Delete(FlagPath);
        }
    }
}