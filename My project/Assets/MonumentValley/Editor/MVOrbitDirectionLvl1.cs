using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 一次性：把第一关的整体旋转也改为先顺时针 90°，再逆时针返回。
[InitializeOnLoad]
public static class MVOrbitDirectionLvl1
{
    const string FlagName = "mv_orbit_lvl1_cw.flag";
    static double next;

    static MVOrbitDirectionLvl1()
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
        catch (Exception e) { Debug.LogError("[MV] 第一关整体旋转方向修改失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    static void Run()
    {
        string returnPath = SceneManager.GetActiveScene().path;
        const string lvl1 = "Assets/Scenes/Lvl_01.unity";
        if (!File.Exists(lvl1)) throw new FileNotFoundException("找不到第一关", lvl1);
        EditorSceneManager.SaveOpenScenes();

        try
        {
            var scene = EditorSceneManager.OpenScene(lvl1, OpenSceneMode.Single);
            var orbit = UnityEngine.Object.FindObjectsByType<MVOrbit>(FindObjectsSortMode.None).FirstOrDefault(o => o.gameObject.scene == scene);
            if (orbit == null) throw new Exception("第一关找不到 MVOrbit");

            Undo.RecordObject(orbit, "第一关整体旋转改为先顺时针");
            orbit.limitStops = true;
            orbit.minStop = 0;
            orbit.maxStop = 1;
            EditorUtility.SetDirty(orbit);

            if (orbit.world != null)
            {
                Undo.RecordObject(orbit.world, "第一关整体旋转回到初始朝向");
                Vector3 euler = orbit.world.localEulerAngles;
                orbit.world.localEulerAngles = new Vector3(euler.x, 0f, euler.z);
                EditorUtility.SetDirty(orbit.world);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MV] 第一关整体旋转已改为：初始 0° → 顺时针 +90° → 逆时针回 0°；E/右按钮顺时针，Q/左按钮逆时针。");
        }
        finally
        {
            if (!string.IsNullOrEmpty(returnPath) && returnPath != lvl1 && File.Exists(returnPath))
                EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
        }
    }
}
