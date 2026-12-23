using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性只读：把 Game 视图栅格化，输出一张 ASCII 占用图。
/// '#' = 有几何（会遮挡），'o' = MVNode，'.' = 空。
/// 用来给湖和树挑一块真正不挡路的屏幕区域。
/// </summary>
[InitializeOnLoad]
public static class MVScreenMapOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_scr_map.flag";
    static double nextCheck;

    static MVScreenMapOnce()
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

    const int Cols = 78;
    const int Rows = 34;

    static void Run()
    {
        var cam = Camera.main;
        int w = cam.pixelWidth, h = cam.pixelHeight;

        var cells = new char[Rows, Cols];
        for (int r = 0; r < Rows; r++) for (int c = 0; c < Cols; c++) cells[r, c] = '.';

        // 几何：只算网格渲染器，且跳过地面这种超大底板
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (mr == null) continue;
            if (mr.name.Contains("地面")) continue;
            var b = mr.bounds;
            if (b.size.x > 60f || b.size.z > 60f) continue;   // 跳过铺底大件

            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 sp = cam.WorldToScreenPoint(corner);
                x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x);
                y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y);
            }
            if (x1 < 0 || y1 < 0 || x0 > w || y0 > h) continue;

            int c0 = Mathf.Clamp((int)(x0 / w * Cols), 0, Cols - 1);
            int c1 = Mathf.Clamp((int)(x1 / w * Cols), 0, Cols - 1);
            int r0 = Mathf.Clamp(Rows - 1 - (int)(y1 / h * Rows), 0, Rows - 1);
            int r1 = Mathf.Clamp(Rows - 1 - (int)(y0 / h * Rows), 0, Rows - 1);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    cells[r, c] = '#';
        }

        foreach (var n in Object.FindObjectsByType<MVNode>(FindObjectsSortMode.None))
        {
            Vector3 sp = cam.WorldToScreenPoint(n.transform.position);
            int c = Mathf.Clamp((int)(sp.x / w * Cols), 0, Cols - 1);
            int r = Mathf.Clamp(Rows - 1 - (int)(sp.y / h * Rows), 0, Rows - 1);
            cells[r, c] = 'o';
        }

        var sb = new StringBuilder();
        sb.AppendLine($"[MV图] 视口 {w}x{h}，每格约 {w / Cols}px 宽 / {h / Rows}px 高");
        sb.AppendLine($"[MV图] 列头(x 像素)：0..{w}");
        for (int r = 0; r < Rows; r++)
        {
            float yPix = h - (r + 0.5f) / Rows * h;
            sb.Append($"y≈{yPix,4:F0} ");
            for (int c = 0; c < Cols; c++) sb.Append(cells[r, c]);
            sb.AppendLine();
        }

        // 顺便把主要物体的屏幕矩形也列出来，方便人工核对
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.parent != null && t.parent.parent != null && t.parent.parent.parent != null) continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            var b = r.bounds;
            if (b.size.x > 60f) continue;
            var s0 = cam.WorldToScreenPoint(b.min);
            var s1 = cam.WorldToScreenPoint(b.max);
            sb.AppendLine($"[MV图] {t.name}  屏幕x[{Mathf.Min(s0.x, s1.x):F0},{Mathf.Max(s0.x, s1.x):F0}] " +
                          $"y[{Mathf.Min(s0.y, s1.y):F0},{Mathf.Max(s0.y, s1.y):F0}]");
        }

        File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        File.WriteAllText(@"D:\unity_study\_downloads\scr_map.txt", sb.ToString(), Encoding.UTF8);
        Debug.Log("[MV图] 已写入 scr_map.txt");
    }
}
