using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 一次性：拉远第二关正交相机，显示更大范围。
[InitializeOnLoad]
public static class MVCameraZoomLvl2
{
    const string FlagName = "mv_lvl2_zoom.flag";
    static double next;

    static MVCameraZoomLvl2()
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
        catch (Exception e) { Debug.LogError("[MV] 第二关相机拉远失败: " + e); }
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
            var rig = UnityEngine.Object.FindObjectsByType<IsometricCameraRig>(FindObjectsSortMode.None).FirstOrDefault(r => r.gameObject.scene == scene);
            if (rig == null) throw new Exception("第二关找不到 IsometricCameraRig");
            float old = rig.orthoSize;

            Undo.RecordObject(rig, "第二关相机拉远");
            rig.orthoSize = 16f;
            EditorUtility.SetDirty(rig);
            var cam = rig.GetComponent<Camera>();
            if (cam != null)
            {
                Undo.RecordObject(cam, "第二关相机拉远");
                cam.orthographic = true;
                cam.orthographicSize = 16f;
                EditorUtility.SetDirty(cam);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MV] 第二关相机视野已拉远：正交尺寸 " + old + " → 16。模型、节点和路径均未改动。");
        }
        finally
        {
            if (!string.IsNullOrEmpty(returnPath) && returnPath != lvl2 && File.Exists(returnPath))
                EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
        }
    }
}
