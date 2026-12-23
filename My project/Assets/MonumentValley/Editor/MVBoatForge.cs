using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// 从 Kenney Nature 导入现成独木舟和船桨。
[InitializeOnLoad]
public static class MVBoatForge
{
    const string FlagName = "mv_boat.flag";
    const string SrcDir = @"D:\unity_study\_downloads\kenney_nature\Models\FBX format";
    const string FbxDir = "Assets/MonumentValley/ThirdParty/KenneyNature/FBX";
    const string MatDir = "Assets/MonumentValley/Materials/Nature";
    const string OutDir = "Assets/MonumentValley/Prefabs/Nature/Boat";
    static double next;

    static MVBoatForge()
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
        catch (Exception e) { Debug.LogError("[MV] 小船生成失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    [MenuItem("Monument Valley/94. 生成小船预制体")]
    static void MenuRun()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 小船生成失败: " + e); }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Material GetMaterial(string name)
    {
        string path = MatDir + "/N_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Color color = name == "leafsFall" ? new Color(0.82f, 0.47f, 0.25f) : new Color(0.78f, 0.53f, 0.36f);
        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Smoothness", 0.15f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Vector3 CreateOne(string sourceName, string prefabName)
    {
        string src = Path.Combine(SrcDir, sourceName + ".fbx");
        if (!File.Exists(src)) throw new FileNotFoundException("缺少模型", src);
        string fbxAsset = FbxDir + "/" + sourceName + ".fbx";
        string fbxAbs = Path.Combine(Directory.GetCurrentDirectory(), fbxAsset);
        if (!File.Exists(fbxAbs)) File.Copy(src, fbxAbs, false);
        AssetDatabase.ImportAsset(fbxAsset, ImportAssetOptions.ForceSynchronousImport);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAsset);
        if (asset == null) throw new Exception("无法读取 " + fbxAsset);

        var go = UnityEngine.Object.Instantiate(asset);
        go.name = prefabName;
        foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                string matName = slots[i] == null ? "wood" : slots[i].name.Replace(" (Instance)", "").Trim();
                slots[i] = GetMaterial(matName);
            }
            renderer.sharedMaterials = slots;
        }

        bool first = true;
        Vector3 min = Vector3.zero, max = Vector3.zero;
        foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter == null || filter.sharedMesh == null) continue;
            Bounds b = filter.sharedMesh.bounds;
            Vector3 scale = filter.transform.lossyScale;
            Vector3 half = Vector3.Scale(b.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * 0.5f;
            Vector3 center = filter.transform.TransformPoint(b.center);
            if (first) { min = center - half; max = center + half; first = false; }
            else { min = Vector3.Min(min, center - half); max = Vector3.Max(max, center + half); }
        }

        PrefabUtility.SaveAsPrefabAsset(go, OutDir + "/" + prefabName + ".prefab");
        if (go != null) UnityEngine.Object.DestroyImmediate(go);
        return first ? Vector3.zero : max - min;
    }

    static void Run()
    {
        EnsureFolder(FbxDir);
        EnsureFolder(MatDir);
        EnsureFolder(OutDir);
        Vector3 boat = CreateOne("canoe", "Boat_小船");
        Vector3 paddle = CreateOne("canoe_paddle", "Boat_船桨");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string path = OutDir + "/Boat_小船.prefab";
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EditorGUIUtility.PingObject(Selection.activeObject);
        Debug.Log("[MV] 小船预制体已生成：" + path + "；尺寸 " + boat.x.ToString("F2") + " x " + boat.y.ToString("F2") + " x " + boat.z.ToString("F2") + "；船桨尺寸 " + paddle.x.ToString("F2") + " x " + paddle.y.ToString("F2") + " x " + paddle.z.ToString("F2"));
    }
}
