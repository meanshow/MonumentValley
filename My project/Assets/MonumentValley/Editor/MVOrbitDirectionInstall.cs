using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 第二关整体旋转：初始 0°，先顺时针到 +90°，再逆时针回到 0°。
[InitializeOnLoad]
public static class MVOrbitDirectionInstall
{
    const string FlagName = "mv_orbit_cw_first.flag";
    static double next;

    static MVOrbitDirectionInstall()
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
        catch (Exception e) { Debug.LogError("[MV] 整体旋转方向修改失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Lvl_02") throw new Exception("当前打开的不是 Lvl_02，未做修改");
        EditorSceneManager.SaveOpenScenes();
        var orbit = UnityEngine.Object.FindObjectsByType<MVOrbit>(FindObjectsSortMode.None).FirstOrDefault(o => o.gameObject.scene == scene);
        if (orbit == null) throw new Exception("第二关找不到 MVOrbit，未做修改");

        Undo.RecordObject(orbit, "整体旋转改为先顺时针");
        orbit.limitStops = true;
        orbit.minStop = 0;
        orbit.maxStop = 1;
        EditorUtility.SetDirty(orbit);

        // 回到规定的初始朝向，避免保存时恰好停在旧范围导致无法操作。
        if (orbit.world != null)
        {
            Undo.RecordObject(orbit.world, "整体旋转回到初始朝向");
            Vector3 euler = orbit.world.localEulerAngles;
            orbit.world.localEulerAngles = new Vector3(euler.x, 0f, euler.z);
            EditorUtility.SetDirty(orbit.world);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MV] 第二关整体旋转已改为：初始 0° → 顺时针 +90° → 逆时针回 0°；E/右按钮顺时针，Q/左按钮逆时针。");
    }
}
