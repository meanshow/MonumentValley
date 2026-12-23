using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 把第二关的小人起点移到场景中的小船位置，不移动任何场景模型。
[InitializeOnLoad]
public static class MVStartAtBoat
{
    const string FlagName = "mv_start_boat.flag";
    static double next;

    static MVStartAtBoat()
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
        catch (Exception e) { Debug.LogError("[MV] 起点移到小船失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    [MenuItem("Monument Valley/95. 小人起点移到小船")]
    static void MenuRun()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 起点移到小船失败: " + e); }
    }

    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Lvl_02") throw new Exception("当前打开的不是 Lvl_02，未做任何修改");
        EditorSceneManager.SaveOpenScenes();

        var transforms = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
        var boats = transforms.Where(t => t.name == "Boat_小船" || t.name.StartsWith("Boat_小船 (")).ToArray();
        if (boats.Length == 0) throw new Exception("场景中找不到 Boat_小船，未做任何修改");
        if (boats.Length > 1) throw new Exception("场景里有多艘 Boat_小船，请只保留一艘或改名后重试，未做任何修改");
        Transform boat = boats[0];

        var walker = UnityEngine.Object.FindObjectsByType<MVWalker>(FindObjectsSortMode.None).FirstOrDefault(w => w.gameObject.scene == scene);
        if (walker == null) throw new Exception("场景中找不到 MVWalker，未做任何修改");
        var start = transforms.Select(t => t.GetComponent<MVNode>()).FirstOrDefault(n => n != null && n.name == "N_起点");
        if (start == null) throw new Exception("场景中找不到 N_起点，未做任何修改");

        Vector3 oldWalker = walker.transform.position;
        Vector3 oldNode = start.transform.position;
        Vector3 target = boat.transform.position;

        Undo.RecordObjects(new UnityEngine.Object[] { walker.transform, start.transform }, "小人起点移到小船");
        start.transform.position = target;
        walker.transform.position = target;
        EditorUtility.SetDirty(start);
        EditorUtility.SetDirty(walker);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[MV] 起点已移到小船：N_起点 " + oldNode + " → " + target + "；Walker " + oldWalker + " → " + target + "。小船坐标保持 " + boat.transform.position + "，路径连接未改。");
    }
}
