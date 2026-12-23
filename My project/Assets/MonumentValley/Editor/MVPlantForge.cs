using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 一次性工具：把 Kenney Nature Kit 里的植物/石头生成预制体
// 触发：工程根目录放 mv_plants.flag   菜单：Monument Valley/91. 生成植物预制体库
[InitializeOnLoad]
public static class MVPlantForge
{
    const string FlagName = "mv_plants.flag";
    const string SrcDir = @"D:\unity_study\_downloads\kenney_nature\Models\FBX format";
    const string DstFbxDir = "Assets/MonumentValley/ThirdParty/KenneyNature/FBX";
    const string MatDir = "Assets/MonumentValley/Materials/Nature";
    const string PrefabDir = "Assets/MonumentValley/Prefabs/Nature";

    static double next;

    static MVPlantForge()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static string FlagPath { get { return Path.Combine(Directory.GetCurrentDirectory(), FlagName); } }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 0.5;
        if (!File.Exists(FlagPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 植物预制体生成失败: " + e); }
        try { File.Delete(FlagPath); } catch { }
    }

    // 材质名 → 颜色（Kenney 原色微调成纪念碑谷系）
    static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
    {
        { "_defaultMat",   new Color(0.95f, 0.92f, 0.86f) },
        { "colorWhite",    new Color(0.96f, 0.94f, 0.90f) },
        { "colorRed",      new Color(0.86f, 0.33f, 0.32f) },
        { "colorTan",      new Color(0.95f, 0.72f, 0.48f) },
        { "colorYellow",   new Color(0.96f, 0.78f, 0.40f) },
        { "dirt",          new Color(0.80f, 0.56f, 0.38f) },
        { "grass",         new Color(0.47f, 0.72f, 0.40f) },
        { "leafsGreen",    new Color(0.42f, 0.68f, 0.45f) },
        { "leafsDark",     new Color(0.31f, 0.56f, 0.40f) },
        { "woodBark",      new Color(0.72f, 0.50f, 0.36f) },
        { "woodBarkDark",  new Color(0.62f, 0.42f, 0.32f) },
        { "woodInner",     new Color(0.93f, 0.84f, 0.72f) },
    };

    // fbx 名 → 预制体中文名
    static readonly string[,] Models =
    {
        { "tree_default",      "PL_树_圆冠" },
        { "tree_detailed",     "PL_树_细节" },
        { "tree_oak",          "PL_树_橡树" },
        { "tree_fat",          "PL_树_胖" },
        { "tree_thin",         "PL_树_细高" },
        { "tree_tall",         "PL_树_高" },
        { "tree_pineRoundA",   "PL_松_圆A" },
        { "tree_pineTallA",    "PL_松_高A" },
        { "tree_simple",       "PL_树_简约" },
        { "tree_small",        "PL_树_小" },
        { "plant_bush",        "PL_灌木" },
        { "plant_bushDetailed","PL_灌木_细节" },
        { "plant_bushLarge",   "PL_灌木_大" },
        { "plant_flatTall",    "PL_草_扁高" },
        { "grass",             "PL_草_小" },
        { "grass_large",       "PL_草_大" },
        { "grass_leafsLarge",  "PL_草_叶大" },
        { "flower_yellowC",    "PL_花_黄C" },
        { "mushroom_red",      "PL_蘑菇_红" },
        { "mushroom_tan",      "PL_蘑菇_褐" },
        { "mushroom_redGroup", "PL_蘑菇_红簇" },
        { "cactus_short",      "PL_仙人掌_短" },
        { "cactus_tall",       "PL_仙人掌_高" },
        { "rock_largeA",       "PL_石_大A" },
        { "rock_smallA",       "PL_石_小A" },
        { "stump_round",       "PL_树桩" },
        { "log",               "PL_倒木" },
    };

    [MenuItem("Monument Valley/91. 生成植物预制体库")]
    static void MenuRun()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 植物预制体生成失败: " + e); }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static Shader PickShader()
    {
        return Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
            ?? Shader.Find("Standard");
    }

    static Material MakeMaterial(string name, Color c, Shader sh)
    {
        string path = MatDir + "/N_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh);
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.SetColor("_BaseColor", c);
            m.color = c;
            EditorUtility.SetDirty(m);
        }
        return m;
    }

    static void Run()
    {
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(DstFbxDir);
        var sh = PickShader();
        Debug.Log("[MV] 植物材质用着色器: " + (sh == null ? "null!" : sh.name));

        var mats = new Dictionary<string, Material>();
        foreach (var kv in Palette) mats[kv.Key] = MakeMaterial(kv.Key, kv.Value, sh);
        AssetDatabase.SaveAssets();

        int ok = 0, fail = 0;
        var report = new List<string>();

        for (int i = 0; i < Models.GetLength(0); i++)
        {
            string fbx = Models[i, 0];
            string cn = Models[i, 1];
            string src = Path.Combine(SrcDir, fbx + ".fbx");
            string dstAsset = DstFbxDir + "/" + fbx + ".fbx";
            string dstAbs = Path.Combine(Directory.GetCurrentDirectory(), dstAsset);

            if (!File.Exists(src)) { Debug.LogWarning("[MV] 缺文件: " + src); fail++; continue; }
            try
            {
            if (!File.Exists(dstAbs)) File.Copy(src, dstAbs, true);
            AssetDatabase.ImportAsset(dstAsset, ImportAssetOptions.ForceSynchronousImport);

            var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(dstAsset);
            if (srcGo == null) { Debug.LogWarning("[MV] 读不到模型: " + dstAsset); fail++; continue; }

            var go = UnityEngine.Object.Instantiate(srcGo);
            go.name = cn;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                var list = r.sharedMaterials;
                for (int k = 0; k < list.Length; k++)
                {
                    string n = list[k] != null ? list[k].name.Replace(" (Instance)", "").Trim() : "";
                    Material target;
                    if (!mats.TryGetValue(n, out target)) target = mats["_defaultMat"];
                    list[k] = target;
                }
                r.sharedMaterials = list;
            }

            var b = Vector3.zero;
            try
            {
                bool first = true;
                var minP = Vector3.zero;
                var maxP = Vector3.zero;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    var s = mf.transform.lossyScale;
                    var size = Vector3.Scale(mb.size, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
                    var center = mf.transform.TransformPoint(mb.center);
                    var lo = center - size * 0.5f;
                    var hi = center + size * 0.5f;
                    if (first) { minP = lo; maxP = hi; first = false; }
                    else { minP = Vector3.Min(minP, lo); maxP = Vector3.Max(maxP, hi); }
                }
                if (!first) b = maxP - minP;
            }
            catch (Exception be) { Debug.LogWarning("[MV] 尺寸计算跳过 " + cn + ": " + be.Message); }

            string prefabPath = PrefabDir + "/" + cn + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
            report.Add(cn + "  尺寸 " + b.x.ToString("F2") + " x " + b.y.ToString("F2") + " x " + b.z.ToString("F2"));
            ok++;
            }
            catch (Exception me)
            {
                Debug.LogWarning("[MV] 跳过 " + cn + ": " + me.Message);
                fail++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var logPath = Path.Combine(Directory.GetCurrentDirectory(), @"..\_downloads\plant_lib.txt");
        try { File.WriteAllLines(logPath, report); } catch { }
        foreach (var line in report) Debug.Log("[MV] " + line);
        Debug.Log("[MV] 植物预制体库完成 成功 " + ok + " 失败 " + fail + " → " + PrefabDir + "，尺寸清单写到 " + logPath);
    }
}