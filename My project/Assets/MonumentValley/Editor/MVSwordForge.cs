using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 生成一把低多边形长剑预制体。根节点位于剑尖，剑刃朝 +Y。
[InitializeOnLoad]
public static class MVSwordForge
{
    const string FlagName = "mv_sword.flag";
    const string Dir = "Assets/MonumentValley/Prefabs/Props";
    const string MatDir = "Assets/MonumentValley/Materials/Props";
    const string MeshDir = "Assets/MonumentValley/Meshes";
    static double next;

    static MVSwordForge()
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
        catch (Exception e) { Debug.LogError("[MV] 长剑生成失败: " + e); }
        try { File.Delete(flag); } catch { }
    }

    [MenuItem("Monument Valley/93. 生成长剑预制体")]
    static void MenuRun()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[MV] 长剑生成失败: " + e); }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Material Mat(string name, Color color, float metallic, float smoothness)
    {
        string path = MatDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Mesh CreateBladeMesh()
    {
        // 菱形截面：左右为剑刃，前后为隆起剑脊。
        Vector3 tip = new Vector3(0f, 0f, 0f);
        Vector3[] low =
        {
            new Vector3(-0.045f, 0.22f, 0f),
            new Vector3(0f, 0.22f, 0.012f),
            new Vector3(0.045f, 0.22f, 0f),
            new Vector3(0f, 0.22f, -0.012f)
        };
        Vector3[] high =
        {
            new Vector3(-0.060f, 0.85f, 0f),
            new Vector3(0f, 0.85f, 0.014f),
            new Vector3(0.060f, 0.85f, 0f),
            new Vector3(0f, 0.85f, -0.014f)
        };

        var triangles = new List<Vector3[]>();
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            triangles.Add(new[] { tip, low[j], low[i] });
            triangles.Add(new[] { low[i], low[j], high[j] });
            triangles.Add(new[] { low[i], high[j], high[i] });
            triangles.Add(new[] { new Vector3(0f, 0.85f, 0f), high[i], high[j] });
        }

        // 每个三角面独立顶点，保留清晰块面。
        var verts = new List<Vector3>();
        var tris = new List<int>();
        foreach (var tri in triangles)
        {
            int index = verts.Count;
            verts.AddRange(tri);
            tris.Add(index);
            tris.Add(index + 1);
            tris.Add(index + 2);
        }
        var mesh = new Mesh { name = "长剑_菱形剑刃" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh SaveBladeMesh()
    {
        EnsureFolder(MeshDir);
        string path = MeshDir + "/Sword_Blade.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var fresh = CreateBladeMesh();
        if (saved == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }
        EditorUtility.CopySerialized(fresh, saved);
        UnityEngine.Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(saved);
        return saved;
    }

    static void Run()
    {
        EnsureFolder(Dir);
        EnsureFolder(MatDir);
        Mesh bladeMesh = SaveBladeMesh();
        string path = Dir + "/Sword_长剑.prefab";

        // 已存在时只修复剑刃，不覆盖用户对位置、缩放和其他零件的修改。
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
        {
            var oldRoot = PrefabUtility.LoadPrefabContents(path);
            var oldBlade = oldRoot.transform.Find("剑刃");
            if (oldBlade == null)
            {
                var created = new GameObject("剑刃");
                created.transform.SetParent(oldRoot.transform, false);
                created.AddComponent<MeshRenderer>().sharedMaterial = Mat("剑_银白", new Color(0.82f, 0.87f, 0.90f), 0.72f, 0.68f);
                oldBlade = created.transform;
            }
            var filter = oldBlade.GetComponent<MeshFilter>();
            if (filter == null) filter = oldBlade.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = bladeMesh;
            PrefabUtility.SaveAsPrefabAsset(oldRoot, path);
            PrefabUtility.UnloadPrefabContents(oldRoot);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            EditorGUIUtility.PingObject(Selection.activeObject);
            Debug.Log("[MV] 长剑剑刃已修复并保存：" + bladeMesh.vertexCount + " 个顶点，网格资源 " + MeshDir + "/Sword_Blade.asset");
            return;
        }

        var bladeMat = Mat("剑_银白", new Color(0.82f, 0.87f, 0.90f), 0.72f, 0.68f);
        var goldMat = Mat("剑_淡金", new Color(0.88f, 0.67f, 0.30f), 0.60f, 0.48f);
        var gripMat = Mat("剑_深棕柄", new Color(0.25f, 0.17f, 0.14f), 0.05f, 0.20f);
        var gemMat = Mat("剑_红宝石", new Color(0.68f, 0.16f, 0.20f), 0.25f, 0.62f);

        var root = new GameObject("Sword_长剑");

        var blade = new GameObject("剑刃");
        blade.transform.SetParent(root.transform, false);
        blade.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
        blade.AddComponent<MeshRenderer>().sharedMaterial = bladeMat;

        Primitive(PrimitiveType.Cube, "护手", root.transform, new Vector3(0f, 0.88f, 0f), new Vector3(0.30f, 0.045f, 0.075f), goldMat);
        Primitive(PrimitiveType.Cube, "护手中心", root.transform, new Vector3(0f, 0.88f, 0f), new Vector3(0.105f, 0.075f, 0.095f), goldMat);
        Primitive(PrimitiveType.Cylinder, "剑柄", root.transform, new Vector3(0f, 1.015f, 0f), new Vector3(0.064f, 0.11f, 0.064f), gripMat);
        Primitive(PrimitiveType.Cylinder, "柄环_下", root.transform, new Vector3(0f, 0.925f, 0f), new Vector3(0.074f, 0.009f, 0.074f), goldMat);
        Primitive(PrimitiveType.Cylinder, "柄环_上", root.transform, new Vector3(0f, 1.105f, 0f), new Vector3(0.074f, 0.009f, 0.074f), goldMat);
        Primitive(PrimitiveType.Sphere, "剑首", root.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.09f, 0.09f, 0.09f), goldMat);
        Primitive(PrimitiveType.Sphere, "红宝石", root.transform, new Vector3(0f, 1.15f, 0.043f), new Vector3(0.038f, 0.038f, 0.020f), gemMat);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EditorGUIUtility.PingObject(Selection.activeObject);
        Debug.Log("[MV] 长剑预制体已生成：" + path + "；总高约 1.2 米，根节点在剑尖，剑刃朝 +Y。");
    }
}
