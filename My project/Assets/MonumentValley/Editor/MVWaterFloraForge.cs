using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 用 Kenney Nature Kit 里现成的模型（lily_large / lily_small / flower_purpleC）生成
/// 睡莲与荷花的预制体。不新建任何几何，只换材质、摆位。
///
/// 产物：Assets/MonumentValley/Prefabs/Nature/
///   SL_睡莲_大.prefab     荷叶（大，直径约 1m）
///   SL_睡莲_小.prefab     荷叶（小）
///   SL_荷花.prefab        大荷叶 + 花，花坐在荷叶中心
/// 触发：工程根出现 mv_flora.flag，或菜单 Monument Valley/14
/// </summary>
[InitializeOnLoad]
public static class MVWaterFloraForge
{
    const string FlagPath = @"D:\unity_study\My project\mv_flora.flag";
    const string FbxDir = "Assets/MonumentValley/ThirdParty/KenneyNature/FBX";
    const string MatDir = "Assets/MonumentValley/Materials";
    const string OutDir = "Assets/MonumentValley/Prefabs/Nature";

    static double nextCheck;
    static bool waited;

    static MVWaterFloraForge() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!waited) { waited = true; Debug.Log("[MV] 播放模式中，退出后生成睡莲预制体"); }
            return;
        }
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update -= Tick;
        Run();
    }

    [MenuItem("Monument Valley/14. 生成睡莲荷花预制体（现成模型）", false, 34)]
    static void MenuRun() => Run();

    static void Run()
    {
        bool ok = false;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var n in new[] { "lily_large", "lily_small", "flower_purpleC" })
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{FbxDir}/{n}.fbx") == null)
                    throw new System.Exception($"模型没导入成功：{FbxDir}/{n}.fbx");
            }

            var pad = Mat("SL_荷叶", new Color(0.451f, 0.663f, 0.400f));
            var petal = Mat("SL_荷花", new Color(0.941f, 0.616f, 0.706f));
            var core = Mat("SL_花芯", new Color(0.980f, 0.855f, 0.478f));

            EnsureFolder(OutDir);

            MakeSimple("lily_large", "SL_睡莲_大", pad);
            MakeSimple("lily_small", "SL_睡莲_小", pad);
            MakeLotus("lily_large", "flower_purpleC", "SL_荷花", pad, petal, core);

            AssetDatabase.Refresh();
            ok = true;
            Debug.Log($"[MV] 睡莲花卉预制体已生成 → {OutDir}");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[MV] 生成睡莲预制体失败：" + e);
        }
        finally
        {
            if (ok && File.Exists(FlagPath)) File.Delete(FlagPath);
        }
    }

    static void MakeSimple(string fbx, string prefabName, Material mat)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{FbxDir}/{fbx}.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = prefabName;
        Paint(go, mat);
        PrefabUtility.SaveAsPrefabAsset(go, $"{OutDir}/{prefabName}.prefab");
        Object.DestroyImmediate(go);
    }

    static void MakeLotus(string padFbx, string bloomFbx, string prefabName,
                          Material pad, Material petal, Material core)
    {
        var root = new GameObject(prefabName);

        var padGo = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>($"{FbxDir}/{padFbx}.fbx"));
        padGo.name = "叶";
        padGo.transform.SetParent(root.transform, false);
        Paint(padGo, pad);

        var bloomGo = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>($"{FbxDir}/{bloomFbx}.fbx"));
        bloomGo.name = "花";
        bloomGo.transform.SetParent(root.transform, false);
        PaintLayered(bloomGo, new[] { petal, core, petal });

        // 花开到叶宽的三分之一，并坐在叶面上
        var pb = Bounds(padGo);
        var bb = Bounds(bloomGo);
        if (bb.size.x > 0.0001f)
        {
            float k = pb.size.x * 0.34f / bb.size.x;
            bloomGo.transform.localScale *= k;
        }
        bb = Bounds(bloomGo);
        bloomGo.transform.position += new Vector3(
            pb.center.x - bb.center.x,
            pb.max.y - bb.min.y,
            pb.center.z - bb.center.z);

        PrefabUtility.SaveAsPrefabAsset(root, $"{OutDir}/{prefabName}.prefab");
        Object.DestroyImmediate(root);
    }

    static void Paint(GameObject go, Material mat)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats.Length == 0) mats = new Material[1];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
    }

    static void PaintLayered(GameObject go, Material[] bySlot)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats.Length == 0) mats = new Material[1];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = bySlot[Mathf.Min(i, bySlot.Length - 1)];
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static Material Mat(string name, Color c)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                             Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.08f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}