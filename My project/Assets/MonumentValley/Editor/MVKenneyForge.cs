using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 Kenney Castle Kit 的 76 个 FBX 变成可直接拖的预制体。
///   · 贴图用 variation-a 调色板色带（纯色块，正是纪念碑谷那种无质感色面）
///   · 每个模型的所有材质槽统一换成 K_城堡（URP Lit + 这张色带）
///   · 关投影、删 Collider、pivot 保持模型原点（Kenney 的模块本来就是 y=0 贴地）
///   · 不改尺寸 —— 模块是按固定网格设计的，缩放会拼不上
/// 触发：工程根出现 mv_kenney.flag
/// </summary>
[InitializeOnLoad]
public static class MVKenneyForge
{
    const string FlagPath = @"D:\unity_study\My project\mv_kenney.flag";
    const string FbxDir = "Assets/MonumentValley/ThirdParty/KenneyCastle/FBX";
    const string TexPath = "Assets/MonumentValley/ThirdParty/KenneyCastle/Textures/K_调色板.png";
    const string MatPath = "Assets/MonumentValley/Materials/K_城堡.mat";
    const string OutDir = "Assets/MonumentValley/Prefabs/Kenney";
    const string DumpPath = @"D:\unity_study\_downloads\kenney_bounds.txt";

    static double nextCheck;

    static MVKenneyForge()
    {
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        Run();
    }

    static void Run()
    {
        if (!File.Exists(FlagPath) && !forceRun) { return; }
        forceRun = false;
        try { Build(); }
        catch (System.Exception e) { Debug.LogError("[MV] Kenney 生成失败：" + e); }
        if (File.Exists(FlagPath)) File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        Debug.Log("[MV] kenney done");
    }

    static bool forceRun;

    [MenuItem("Monument Valley/9. 生成 Kenney 城堡预制体", false, 19)]
    static void MenuRun()
    {
        forceRun = true;
        Run();
    }

    static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

        // 1. 贴图：色块必须点采样 + 不压缩，否则色块边界会糊成渐变
        var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            ti.SaveAndReimport();
        }

        // 2. 材质：URP Lit + 色带
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                               Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_ZWrite", 1f);
        EditorUtility.SetDirty(mat);

        // 3. 逐个 FBX → Prefab
        if (!Directory.Exists(Application.dataPath + "/MonumentValley/Prefabs/Kenney"))
            Directory.CreateDirectory(Application.dataPath + "/MonumentValley/Prefabs/Kenney");

        var names = Directory.GetFiles(Application.dataPath + "/MonumentValley/ThirdParty/KenneyCastle/FBX", "*.fbx");
        var sb = new StringBuilder();
        sb.AppendLine("name\tX\tY\tZ");

        int ok = 0;
        foreach (var full in names)
        {
            string assetPath = "Assets/MonumentValley/ThirdParty/KenneyCastle/FBX/" + Path.GetFileName(full);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null) { Debug.LogWarning("[MV] 加载失败 " + assetPath); continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = Path.GetFileNameWithoutExtension(full);

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            var bounds = ComputeBounds(go);
            sb.AppendLine($"{go.name}\t{bounds.size.x:F2}\t{bounds.size.y:F2}\t{bounds.size.z:F2}");

            PrefabUtility.SaveAsPrefabAsset(go, $"{OutDir}/K_{go.name}.prefab");
            Object.DestroyImmediate(go);
            ok++;
        }

        File.WriteAllText(DumpPath, sb.ToString(), Encoding.UTF8);
        AssetDatabase.Refresh();
        Debug.Log($"[MV] Kenney 完成：{ok} 个预制体 → {OutDir}");
    }

    static Bounds ComputeBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
