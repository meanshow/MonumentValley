using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性只读：摸清场景可用的空地——地面尺寸、所有可渲染几何的世界包围盒、
/// 每个 MVNode 的屏幕坐标，好给湖挑一块不挡路的位置。
/// </summary>
[InitializeOnLoad]
public static class MVScenerySurveyOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_sc_place.flag";
    static double nextCheck;

    static MVScenerySurveyOnce()
    {
        nextCheck = EditorApplication.timeSinceStartup + 3.0;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        Run();
    }

    static void Run()
    {
        var cam = Camera.main;
        var sb = new StringBuilder();
        sb.AppendLine($"[MV绘图] 相机 pos={cam.transform.position} fwd={cam.transform.forward} " +
                      $"ortho={cam.orthographicSize} view={cam.pixelWidth}x{cam.pixelHeight}");
        sb.AppendLine($"[MV绘图] 半宽={cam.orthographicSize * cam.aspect:F2} 半高={cam.orthographicSize:F2}");

        var ground = GameObject.Find("地面");
        if (ground != null)
        {
            var r = ground.GetComponent<Renderer>();
            sb.AppendLine($"[MV绘图] 地面 pos={ground.transform.position} scale={ground.transform.lossyScale} " +
                          $"(bounds {(r != null ? r.bounds.ToString() : "无渲染器")})");
        }

        // 所有带渲染器的对象：世界包围盒（用来找空地）
        var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var r in all)
        {
            if (r == null || r.GetComponent<MeshRenderer>() == null) continue;
            var b = r.bounds;
            min = Vector3.Min(min, b.min);
            max = Vector3.Max(max, b.max);
        }
        sb.AppendLine($"[MV绘图] 场景几何总包围盒 min={min} max={max}");

        // 节点屏幕位置分布
        var nodes = Object.FindObjectsByType<MVNode>(FindObjectsSortMode.None);
        float sxMin = float.MaxValue, sxMax = float.MinValue, syMin = float.MaxValue, syMax = float.MinValue;
        foreach (var n in nodes)
        {
            Vector3 sp = cam.WorldToScreenPoint(n.transform.position);
            sxMin = Mathf.Min(sxMin, sp.x); sxMax = Mathf.Max(sxMax, sp.x);
            syMin = Mathf.Min(syMin, sp.y); syMax = Mathf.Max(syMax, sp.y);
        }
        sb.AppendLine($"[MV绘图] 节点 {nodes.Length} 个，屏幕 x∈[{sxMin:F0},{sxMax:F0}] y∈[{syMin:F0},{syMax:F0}]");

        // 地面可见区域：给一批屏幕采样点，反算 y=-4 平面上的世界点
        sb.AppendLine("[MV绘图] y=-4 平面上按屏幕位置反算的世界坐标：");
        foreach (var sp in new Vector2[]
        {
            new Vector2(-16f, -8f), new Vector2(-8f, -9f), new Vector2(0f, -9f),
            new Vector2(10f, -8f), new Vector2(18f, -7f),
            new Vector2(-16f, 0f), new Vector2(0f, -2f), new Vector2(16f, 0f), new Vector2(0f, 6f)
        })
        {
            Vector3 w = FromScreen(sp.x, sp.y, -4f, cam);
            sb.AppendLine($"   屏幕({sp.x},{sp.y}) → 世界 {w.x:F1},{w.y:F1},{w.z:F1}");
        }

        // 每个节点的屏幕坐标（前 30 个）
        foreach (var n in nodes)
        {
            Vector3 sp = cam.WorldToScreenPoint(n.transform.position);
            sb.AppendLine($"[MV绘图] 节点 {n.name} 屏幕 {sp.x:F0},{sp.y:F0}");
        }

        File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        File.WriteAllText(@"D:\unity_study\_downloads\sc_place.txt", sb.ToString(), Encoding.UTF8);
        Debug.Log("[MV绘图] 已写入 sc_place.txt");
    }

    /// <summary>给定屏幕坐标和目标世界 y，反算落在该水平面上的世界点（正交相机）。</summary>
    static Vector3 FromScreen(float sx, float sy, float worldY, Camera cam)
    {
        Vector3 f = cam.transform.forward;
        Vector3 r = cam.transform.right;
        Vector3 u = cam.transform.up;
        Vector3 p = cam.transform.position;

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        // 屏幕坐标先转成"相对中心的归一化平面坐标"
        float nx = (sx - cam.pixelWidth * 0.5f) / cam.pixelWidth * 2f * halfW;
        float ny = (sy - cam.pixelHeight * 0.5f) / cam.pixelHeight * 2f * halfH;

        // 沿视线求交：p + f*d + r*nx + u*ny，令 y = worldY
        float d = (worldY - p.y - u.y * ny - r.y * nx) / f.y;
        return p + f * d + r * nx + u * ny;
    }
}
