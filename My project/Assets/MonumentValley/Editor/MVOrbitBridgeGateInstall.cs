using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 第二关：只有小人走到 K_bridge-draw 的范围内才能旋转世界。
[InitializeOnLoad]
public static class MVOrbitBridgeGateInstall
{
    const string FlagName = "mv_orbit_bridge_gate.flag";
    static double next;

    static MVOrbitBridgeGateInstall()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 0.6;
        string flag = Path.Combine(Directory.GetCurrentDirectory(), FlagName);
        if (!File.Exists(flag)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 桥面旋转条件安装失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    static void Run()
    {
        string returnPath = SceneManager.GetActiveScene().path;
        const string lvl2 = "Assets/Scenes/Lvl_02.unity";
        EditorSceneManager.SaveOpenScenes();
        try
        {
            var scene = EditorSceneManager.OpenScene(lvl2, OpenSceneMode.Single);
            var transforms = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
            var bridges = transforms.Where(t => t.name == "K_bridge-draw" || t.name.StartsWith("K_bridge-draw (")).ToArray();
            if (bridges.Length != 1) throw new Exception("第二关需要且只能有一个 K_bridge-draw，当前数量 " + bridges.Length);
            var orbit = UnityEngine.Object.FindObjectsByType<MVOrbit>(FindObjectsSortMode.None).FirstOrDefault(o => o.gameObject.scene == scene);
            if (orbit == null) throw new Exception("第二关找不到 MVOrbit");
            var walker = UnityEngine.Object.FindObjectsByType<MVWalker>(FindObjectsSortMode.None).FirstOrDefault(w => w.gameObject.scene == scene);
            if (walker == null) throw new Exception("第二关找不到 MVWalker");

            Undo.RecordObject(orbit, "只有走到桥上才能旋转世界");
            orbit.walker = walker;
            orbit.rotationArea = bridges[0];
            orbit.rotationAreaPadding = 0.8f;
            EditorUtility.SetDirty(orbit);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var renderers = bridges[0].GetComponentsInChildren<Renderer>();
            Debug.Log("[MV] 第二关旋转条件已启用：只有小人进入 K_bridge-draw 范围（边缘额外放宽 0.8 米）才能旋转世界；第一关不限制。桥渲染器数量=" + renderers.Length + "，模型位置未改。");
        }
        finally
        {
            if (!string.IsNullOrEmpty(returnPath) && returnPath != lvl2 && File.Exists(returnPath))
                EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
        }
    }
}
