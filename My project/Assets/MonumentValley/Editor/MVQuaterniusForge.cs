using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 Quaternius Stylized Nature MegaKit 统一到本工程的纯色调色板。
///
/// 两个动作：
///   1) 材质名重映射：FBX 里那 12 个贴图材质（Leaves / Bark / Grass / Rocks…）
///      全部指向调色板材质，模型一导入就是纯色，不需要逐个手改。
///   2) 生成 Prefab：按"目标高度"自动缩放到关卡尺度、底部贴地、删碰撞、关阴影。
///
/// 缩放到关卡的尺度是必须的：这些树原始高 7~19 米，直接拖进来会比你的角色高十几倍。
/// </summary>
public static class MVQuaterniusForge
{
    const string MenuRoot = "Monument Valley/";
    const string SrcDir = "Assets/MonumentValley/ThirdParty/QuaterniusNature/FBX";
    const string DstDir = "Assets/MonumentValley/Prefabs/Quaternius";
    const string MatDir = "Assets/MonumentValley/Materials";

    // 12 个原始材质名 → 调色板
    static readonly Dictionary<string, string> Map = new Dictionary<string, string>
    {
        { "Leaves_NormalTree",  "Q_树叶" },
        { "Leaves",             "Q_树叶" },
        { "Leaves_TwistedTree", "Q_树叶_深" },
        { "Leaves_Pine",        "Q_针叶" },
        { "Bark_NormalTree",    "Q_树干" },
        { "Bark_TwistedTree",   "Q_树干" },
        { "Bark_DeadTree",      "Q_树干_枯" },
        { "Grass",              "Q_草" },
        { "Flowers",            "Q_花" },
        { "Mushrooms",          "Q_蘑菇" },
        { "Rocks",              "Q_石头" },
        { "PathRocks",          "Q_石头_路" },
    };

    [MenuItem(MenuRoot + "6. 统一 Quaternius 材质并生成装饰 Prefab", false, 16)]
    public static void BuildAll()
    {
        EnsureFolder(DstDir);
        MakePalette();
        RemapMaterials();
        BuildPrefabs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MV] Quaternius 已统一：12 种贴图材质 → 纯色调色板，并生成 68 个装饰 Prefab");
    }

    // ---------------------------------------------------------- 调色板材质

    static Material Mat(string name, Color c, float smooth)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.SetTexture("_BaseMap", null);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        // 纯色不需要任何贴图槽
        m.SetTexture("_BumpMap", null);
        m.SetTexture("_EmissionMap", null);
        m.SetTexture("_OcclusionMap", null);
        m.SetTexture("_MetallicGlossMap", null);
        m.DisableKeyword("_NORMALMAP");
        m.DisableKeyword("_EMISSION");
        m.DisableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakePalette()
    {
        var mint = new Color(0.663f, 0.839f, 0.776f);     // 03 薄荷
        var brick = new Color(0.816f, 0.416f, 0.314f);    // 05 砖红
        var pink = new Color(0.906f, 0.765f, 0.737f);     // 02 雾粉
        var warm = new Color(0.910f, 0.765f, 0.416f);     // 07 暖黄
        var ivory = new Color(0.953f, 0.929f, 0.890f);    // 01 米白

        Mat("Q_树叶",     mint * 0.95f, 0.10f);
        Mat("Q_树叶_深",  mint * 0.72f, 0.10f);
        Mat("Q_针叶",     mint * 0.58f, 0.10f);
        Mat("Q_树干",     brick * 0.72f, 0.12f);
        Mat("Q_树干_枯",  brick * 0.52f, 0.12f);
        Mat("Q_草",       mint * 1.02f, 0.08f);
        Mat("Q_花",       warm, 0.15f);
        Mat("Q_蘑菇",     pink * 0.92f, 0.12f);
        Mat("Q_石头",     ivory * 0.96f, 0.20f);
        Mat("Q_石头_路",  ivory * 0.88f, 0.20f);
    }

    // ---------------------------------------------------------- 材质重映射

    static void RemapMaterials()
    {
        var guids = AssetDatabase.FindAssets("t:Model", new[] { SrcDir });
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;

                // ModelImporter 没有公开的清空接口；AddRemap 对同一材质名是覆盖，
                // 所以重复执行也不会叠加。
                foreach (var kv in Map)
                {
                    var target = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{kv.Value}.mat");
                    if (target == null) continue;
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), target);
                }
                imp.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log($"[MV] 已重映射 {guids.Length} 个模型的材质");
    }

    // ---------------------------------------------------------- 生成 Prefab

    /// <summary>按名字给目标高度；返回 -1 表示保持原始尺寸（石头、铺路石板就该是原大小）。</summary>
    static float TargetHeight(string n)
    {
        if (n.StartsWith("CommonTree") || n.StartsWith("Pine")) return 4.5f;
        if (n.StartsWith("TwistedTree") || n.StartsWith("DeadTree")) return 5.0f;
        if (n.StartsWith("Bush")) return 1.4f;
        if (n.StartsWith("Fern")) return 1.2f;
        if (n.StartsWith("Clover")) return 0.9f;
        if (n.StartsWith("Flower")) return 1.0f;
        if (n.StartsWith("Grass")) return 0.8f;
        if (n.StartsWith("Mushroom")) return 0.5f;
        if (n == "Plant_1_Big") return 2.2f;
        if (n.StartsWith("Plant_1")) return 0.9f;
        if (n.StartsWith("Plant_7")) return 0.3f;
        if (n.StartsWith("Petal")) return 0.3f;
        return -1f;
    }

    static void BuildPrefabs()
    {
        var guids = AssetDatabase.FindAssets("t:Model", new[] { SrcDir });
        int built = 0;
        foreach (var g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) continue;

            string name = Path.GetFileNameWithoutExtension(path);
            var root = new GameObject("Q_" + name);

            var inst = (GameObject)Object.Instantiate(model);
            inst.name = name;
            inst.transform.SetParent(root.transform, false);

            // 造型已经靠几何，不用投影：和场景里的假光照保持一致
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                // 保底：万一 remap 没生效，按材质名再换一次
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string mn = mats[i].name;
                    if (Map.TryGetValue(mn, out string repl))
                    {
                        var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{repl}.mat");
                        if (m != null) mats[i] = m;
                    }
                }
                r.sharedMaterials = mats;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);

            // 缩放到关卡尺度
            float desired = TargetHeight(name);
            Bounds b = WorldBounds(inst);
            if (desired > 0f && b.size.y > 0.01f)
            {
                float s = desired / b.size.y;
                root.transform.localScale = Vector3.one * s;
                b = WorldBounds(inst);
            }

            // 底部贴地：轴心落到模型最低点，这样拖进来就站在地上
            float minY = b.min.y / root.transform.localScale.y;
            inst.transform.localPosition -= new Vector3(0f, minY, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, $"{DstDir}/Q_{name}.prefab");
            Object.DestroyImmediate(root);
            built++;
        }
        Debug.Log($"[MV] 生成 {built} 个 Quaternius 装饰 Prefab → {DstDir}");
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return b;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
