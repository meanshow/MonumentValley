using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：把整个地面换成草地材质。
///
/// 关键在 Tiling：这块地面是 142×112 米的大平板，如果 UV 是 0~1，
/// 直接把纹理贴上去会被拉成一片糊。所以要按"每 4 米一个纹理周期"反算 Tiling。
/// 材质单独建一个，不动 03_薄荷_草地——那个还被草簇、灌木用着。
/// </summary>
[InitializeOnLoad]
public static class MVGrassGroundOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_grass_ground.flag";
    static double nextCheck;

    static MVGrassGroundOnce()
    {
        nextCheck = EditorApplication.timeSinceStartup + 3.0;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1.0;
        Run();
    }

    static void Run()
    {
        var g = GameObject.Find("地面");
        if (g == null) { Debug.LogError("[MV] 场景里找不到 地面"); File.Delete(FlagPath); return; }

        var mr = g.GetComponent<MeshRenderer>();
        var mf = g.GetComponent<MeshFilter>();
        if (mr == null || mf == null || mf.sharedMesh == null)
        { Debug.LogError("[MV] 地面 没有 MeshRenderer / MeshFilter"); File.Delete(FlagPath); return; }

        var b = mr.bounds;
        var uv = mf.sharedMesh.uv;
        float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
        foreach (var t in uv)
        {
            uMin = Mathf.Min(uMin, t.x); uMax = Mathf.Max(uMax, t.x);
            vMin = Mathf.Min(vMin, t.y); vMax = Mathf.Max(vMax, t.y);
        }
        float spanU = Mathf.Max(0.001f, uMax - uMin);
        float spanV = Mathf.Max(0.001f, vMax - vMin);

        // 每 4 米一个纹理周期
        float period = 4f;
        Vector2 tiling = new Vector2(b.size.x / period / spanU, b.size.z / period / spanV);

        string path = "Assets/MonumentValley/Materials/03_薄荷_草地_地面.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                               Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MonumentValley/Textures/Tex_草地.png");
        mat.SetTexture("_BaseMap", tex);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetColor("_BaseColor", new Color(0.596f, 0.776f, 0.702f));  // 薄荷压暗一点，大面积才不刺眼
        mat.SetFloat("_Smoothness", 0.10f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_ZWrite", 1f);
        EditorUtility.SetDirty(mat);

        mr.sharedMaterial = mat;
        EditorUtility.SetDirty(mr);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        var scene = g.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.Delete(FlagPath);
        EditorApplication.update -= Tick;

        Debug.Log($"[MV] 地面已铺草：尺寸 {b.size.x:F1}×{b.size.z:F1} 米，UV 跨度 {spanU:F2}×{spanV:F2}，" +
                  $"Tiling {tiling.x:F1}×{tiling.y:F1}（每 {period} 米一个周期）");
    }
}
