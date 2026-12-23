using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 生成 Kenney Nature 的悬崖、桥、瀑布预制体。
// 自动触发：工程根目录放置 mv_nature_extra.flag。
[InitializeOnLoad]
public static class MVNatureExtraForge
{
    const string FlagName = "mv_nature_extra.flag";
    const string SrcDir = @"D:\unity_study\_downloads\kenney_nature\Models\FBX format";
    const string FbxDir = "Assets/MonumentValley/ThirdParty/KenneyNature/FBX";
    const string MatDir = "Assets/MonumentValley/Materials/Nature";
    const string RootDir = "Assets/MonumentValley/Prefabs/Nature";
    static double next;

    static MVNatureExtraForge()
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
        catch (Exception e) { Debug.LogError("[MV] 悬崖/桥/瀑布生成失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    [MenuItem("Monument Valley/92. 生成悬崖、桥、瀑布预制体")]
    static void MenuRun()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 悬崖/桥/瀑布生成失败: " + e); }
    }

    static readonly Dictionary<string, Color> ExtraColors = new Dictionary<string, Color>
    {
        { "stone",     new Color(0.66f, 0.72f, 0.73f) },
        { "stoneDark", new Color(0.50f, 0.58f, 0.60f) },
        { "wood",      new Color(0.78f, 0.53f, 0.36f) },
        { "water",     new Color(0.42f, 0.72f, 0.80f) },
        { "dirtDark",  new Color(0.67f, 0.45f, 0.32f) },
    };

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Material GetOrCreateMaterial(string name, Shader shader)
    {
        string path = MatDir + "/N_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(shader);
        Color color;
        if (!ExtraColors.TryGetValue(name, out color)) color = new Color(0.95f, 0.92f, 0.86f);
        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Smoothness", 0.12f);
        mat.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void Run()
    {
        if (!Directory.Exists(SrcDir)) throw new DirectoryNotFoundException("找不到 Kenney Nature 素材目录: " + SrcDir);
        EnsureFolder(FbxDir);
        EnsureFolder(MatDir);
        EnsureFolder(RootDir);
        EnsureFolder(RootDir + "/Cliff");
        EnsureFolder(RootDir + "/Bridge");
        EnsureFolder(RootDir + "/Waterfall");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new Exception("找不到 URP/Lit 着色器");
        foreach (var item in ExtraColors) GetOrCreateMaterial(item.Key, shader);

        var files = new List<FileInfo>(new DirectoryInfo(SrcDir).GetFiles("*.fbx"));
        var report = new List<string>();
        int cliffCount = 0, bridgeCount = 0, waterfallCount = 0, failed = 0;

        foreach (var file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file.Name);
            string folder, prefix;
            if (name.IndexOf("waterfall", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                folder = "Waterfall";
                prefix = "瀑布_";
            }
            else if (name.StartsWith("cliff_", StringComparison.OrdinalIgnoreCase))
            {
                folder = "Cliff";
                prefix = "悬崖_";
                name = name.Substring(6);
            }
            else if (name.StartsWith("bridge_", StringComparison.OrdinalIgnoreCase))
            {
                folder = "Bridge";
                prefix = "桥_";
                name = name.Substring(7);
            }
            else continue;

            string originalName = Path.GetFileNameWithoutExtension(file.Name);
            string cn = prefix + name;
            try
            {
                string fbxAsset = FbxDir + "/" + originalName + ".fbx";
                string fbxAbs = Path.Combine(Directory.GetCurrentDirectory(), fbxAsset);
                if (!File.Exists(fbxAbs)) File.Copy(file.FullName, fbxAbs, false);
                AssetDatabase.ImportAsset(fbxAsset, ImportAssetOptions.ForceSynchronousImport);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAsset);
                if (source == null) throw new Exception("FBX 导入后仍无法读取");

                var go = UnityEngine.Object.Instantiate(source);
                go.name = cn;
                foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string matName = slots[i] == null ? "_defaultMat" : slots[i].name.Replace(" (Instance)", "").Trim();
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/N_" + matName + ".mat");
                        if (mat == null) mat = GetOrCreateMaterial(matName, shader);
                        slots[i] = mat;
                    }
                    renderer.sharedMaterials = slots;
                }

                Vector3 size = Vector3.zero;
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
                if (!first) size = max - min;

                string prefabPath = RootDir + "/" + folder + "/" + cn + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
                report.Add(cn + "\t" + size.x.ToString("F2") + " x " + size.y.ToString("F2") + " x " + size.z.ToString("F2"));
                if (folder == "Cliff") cliffCount++;
                else if (folder == "Bridge") bridgeCount++;
                else waterfallCount++;
            }
            catch (Exception e)
            {
                failed++;
                Debug.LogWarning("[MV] 跳过 " + cn + ": " + e.Message);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        string logPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), @"..\_downloads\nature_extra.txt"));
        File.WriteAllLines(logPath, report);
        Debug.Log("[MV] 悬崖/桥/瀑布预制体完成：悬崖 " + cliffCount + "、桥 " + bridgeCount + "、瀑布 " + waterfallCount + "，失败 " + failed + "。尺寸清单：" + logPath);
    }
}
