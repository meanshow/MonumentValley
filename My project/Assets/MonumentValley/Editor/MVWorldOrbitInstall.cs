using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 让第二关和第一关一样：转的是 World 本身，相机在 World 外面。
/// 相机塞在 World 里的时候，转 World 等于连着相机一起转，画面当然不动。
///
/// 做的五件事：
///   1. CamPivot / Main Camera / Directional Light 移出 World（挂到 World 的同级）
///   2. 把中间那个「整图」容器拆掉，里面的东西并回 World
///   3. 场景里其它散落的地图物体（比如拱臂）也收进 World，保证转的是整张图
///   4. MVOrbit 挂到 World 上，范围限死 0° ~ -90°（初始只能逆时针一格）
///   5. 停用相机上的 MVCameraTurn（它和 MVOrbit 抢 Q/E）
/// 触发：工程根出现 mv_worldorbit.flag，或菜单 Monument Valley/15
/// </summary>
[InitializeOnLoad]
public static class MVWorldOrbitInstall
{
    const string FlagPath = @"D:\unity_study\My project\mv_worldorbit.flag";
    const string ScenePath = "Assets/Scenes/Lvl_02.unity";

    // 这些留在 World 外面，不参与旋转
    static readonly HashSet<string> KeepOutside = new HashSet<string>
    {
        "Main Camera", "CamPivot", "Directional Light", "World", "Lvl_02"
    };

    static double nextCheck;
    static bool waited;

    static MVWorldOrbitInstall() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!waited) { waited = true; Debug.Log("[MV] 播放模式中，退出后自动把 World 变成旋转体"); }
            return;
        }
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update -= Tick;
        Run();
    }

    [MenuItem("Monument Valley/15. 第二关改成旋转 World", false, 35)]
    static void MenuRun() => Run();

    static void Run()
    {
        bool ok = false;
        try
        {
            EditorSceneManager.SaveOpenScenes();
            var sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 不按层级写死，按名字找：World 之前被拖成了根物体，不能再假设它在 Lvl_02 下面
            var world = GameObject.Find("World");
            if (world == null) throw new System.Exception("场景里找不到名为 World 的物体");
            var host = world.transform.parent;
            var log = new System.Text.StringBuilder();

            // 1. 相机 / 灯 / pivot 移到 World 外面
            foreach (var n in new[] { "CamPivot", "Main Camera", "Directional Light" })
            {
                var t = world.transform.Find(n);
                if (t == null) continue;
                t.SetParent(host, true);
                log.AppendLine("移出 World：" + n);
            }

            // 2. 拆「整图」，内容并回 World
            var zt = world.transform.Find("整图");
            if (zt != null)
            {
                var kids = new List<Transform>();
                foreach (Transform c in zt) kids.Add(c);
                foreach (var c in kids) c.SetParent(world.transform, true);
                log.AppendLine($"拆掉「整图」，{kids.Count} 个物体并回 World");
                Object.DestroyImmediate(zt.gameObject);
            }

            // 3. 其余散落的地图物体也收进 World
            var roots = new List<GameObject>();
            foreach (var go in sc.GetRootGameObjects()) roots.Add(go);
            foreach (var go in roots)
            {
                if (KeepOutside.Contains(go.name)) continue;
                if (go == world) continue;
                go.transform.SetParent(world.transform, true);
                log.AppendLine("收进 World：" + go.name);
            }

            // 4. MVOrbit
            var orbit = world.GetComponent<MVOrbit>();
            if (orbit == null) orbit = world.AddComponent<MVOrbit>();

            var walker = Object.FindFirstObjectByType<MVWalker>();
            orbit.world = world.transform;
            orbit.walker = walker;
            orbit.steps = 4;
            orbit.limitStops = true;
            orbit.minStop = -1;
            orbit.maxStop = 0;
            orbit.dragDegrees = 160f;
            orbit.snapDuration = 0.4f;
            orbit.showButtons = true;
            orbit.enabled = true;
            EditorUtility.SetDirty(orbit);

            // 5. 相机旋转让位（组件留着，随时能勾回来）
            var turn = Object.FindFirstObjectByType<MVCameraTurn>();
            if (turn != null) turn.enabled = false;

            var children = new List<string>();
            foreach (Transform c in world.transform) children.Add(c.name);
            log.AppendLine("World 现在包含：" + string.Join("、", children));
            log.AppendLine("Walker：" + (walker != null ? walker.name : "没找到！"));

            File.WriteAllText(@"D:\unity_study\_downloads\lvl2_orbit.txt", log.ToString(), System.Text.Encoding.UTF8);

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            ok = true;

            Debug.Log("[MV] 第二关已改成旋转 World：相机在 World 外，转 World 画面就会转；" +
                      "范围 0° ~ -90°");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[MV] 改造失败：" + e);
        }
        finally
        {
            if (ok && File.Exists(FlagPath)) File.Delete(FlagPath);
        }
    }
}