using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MVWalkerOffsetProbe
{
    const string FlagName = "mv_walker_probe.flag";
    static double next;
    static MVWalkerOffsetProbe() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 0.6;
        string flag = Path.Combine(Directory.GetCurrentDirectory(), FlagName);
        if (!File.Exists(flag)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        try { Run(); } catch (Exception e) { Debug.LogError("[MV] 小人偏移检查失败: " + e); }
        try { File.Delete(flag); } catch { }
    }
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Lvl_02") throw new Exception("当前不是 Lvl_02");
        var walker = UnityEngine.Object.FindObjectsByType<MVWalker>(FindObjectsSortMode.None).FirstOrDefault(w => w.gameObject.scene == scene);
        if (walker == null) throw new Exception("找不到 Walker");
        Debug.Log("[MV-PROBE] Walker 世界=" + walker.transform.position + " 本地=" + walker.transform.localPosition + " 父=" + (walker.transform.parent ? walker.transform.parent.name : "无") + " autoTarget=" + (walker.autoTarget ? walker.autoTarget.name : "空") + " autoDelay=" + walker.autoDelay);
        foreach (Transform child in walker.transform)
            Debug.Log("[MV-PROBE] 子物体 " + child.name + " 本地=" + child.localPosition + " 世界=" + child.position);
        var nodes = UnityEngine.Object.FindObjectsByType<MVNode>(FindObjectsSortMode.None).Where(n => n.gameObject.scene == scene)
            .OrderBy(n => Vector3.Distance(walker.transform.position, n.transform.position)).ToArray();
        foreach (var n in nodes)
            Debug.Log("[MV-PROBE] 节点 " + n.name + " 世界=" + n.transform.position + " 距Walker=" + Vector3.Distance(walker.transform.position, n.transform.position).ToString("F3") + " 父=" + (n.transform.parent ? n.transform.parent.name : "无"));
        var boat = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name.StartsWith("Boat_小船"));
        if (boat != null) Debug.Log("[MV-PROBE] 小船 世界=" + boat.position + " 本地=" + boat.localPosition + " 父=" + (boat.parent ? boat.parent.name : "无"));
        var orbit = UnityEngine.Object.FindObjectsByType<MVOrbit>(FindObjectsSortMode.None).FirstOrDefault(o => o.gameObject.scene == scene);
        if (orbit != null) Debug.Log("[MV-PROBE] World=" + (orbit.world ? orbit.world.name : "空") + " 位置=" + (orbit.world ? orbit.world.position.ToString() : "-") + " 旋转=" + (orbit.world ? orbit.world.eulerAngles.ToString() : "-"));
    }
}
