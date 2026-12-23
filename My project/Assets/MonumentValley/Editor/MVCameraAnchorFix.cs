using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 修复第二关进入播放模式时画面跳动：让相机支架的 pivot 对齐编辑器中的实际画面中心。
[InitializeOnLoad]
public static class MVCameraAnchorFix
{
    const string FlagName = "mv_camera_anchor.flag";
    static double next;

    static MVCameraAnchorFix()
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
        catch (Exception e) { Debug.LogError("[MV] 相机观察中心修复失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Lvl_02") throw new Exception("当前打开的不是 Lvl_02，未做修改");
        EditorSceneManager.SaveOpenScenes();

        var rig = UnityEngine.Object.FindObjectsByType<IsometricCameraRig>(FindObjectsSortMode.None).FirstOrDefault(r => r.gameObject.scene == scene);
        if (rig == null) throw new Exception("找不到 IsometricCameraRig");
        var cam = rig.GetComponent<Camera>();
        if (cam == null) throw new Exception("相机支架上没有 Camera");

        Transform pivot = rig.pivot;
        if (pivot == null)
        {
            pivot = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "CamPivot");
            if (pivot == null)
            {
                var go = new GameObject("CamPivot");
                SceneManager.MoveGameObjectToScene(go, scene);
                pivot = go.transform;
            }
        }

        Vector3 oldPivot = pivot.position;
        Vector3 oldEuler = cam.transform.eulerAngles;
        // 反推当前画面正在看的位置：相机位置 + 前方 * 支架距离。
        Vector3 viewCenter = cam.transform.position + cam.transform.forward * rig.distance;

        Undo.RecordObjects(new UnityEngine.Object[] { pivot, rig }, "对齐第二关相机观察中心");
        pivot.position = viewCenter;
        rig.pivot = pivot;
        // 同步实际相机角度，避免播放时朝向也发生跳变。
        rig.pitch = oldEuler.x > 180f ? oldEuler.x - 360f : oldEuler.x;
        rig.yaw = oldEuler.y;
        EditorUtility.SetDirty(pivot);
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[MV] 第二关相机观察中心已对齐：CamPivot " + oldPivot + " → " + viewCenter + "；pitch=" + rig.pitch + "，yaw=" + rig.yaw + "。进入播放时不再重新跳到别的画面中心。");
    }
}
