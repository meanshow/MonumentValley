using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>一次性只读：核对 Scenery 里每件东西的屏幕位置，确认没压到任何节点。</summary>
[InitializeOnLoad]
public static class MVSceneryCheckOnce
{
    const string FlagPath = @"D:\unity_study\My project\mv_sc_check.flag";
    static double nextCheck;

    static MVSceneryCheckOnce()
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
        var sc = GameObject.Find("Scenery");
        var sb = new StringBuilder();
        if (sc == null) { Debug.LogError("[MV核对] 场景里没有 Scenery"); File.Delete(FlagPath); return; }

        var nodes = Object.FindObjectsByType<MVNode>(FindObjectsSortMode.None);
        int bad = 0;

        foreach (Transform child in sc.transform)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            bool any = false;
            foreach (var r in child.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 sp = cam.WorldToScreenPoint(c);
                    x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x);
                    y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y);
                    any = true;
                }
            }
            if (!any) continue;

            int hits = 0;
            foreach (var n in nodes)
            {
                Vector3 sp = cam.WorldToScreenPoint(n.transform.position);
                if (sp.x >= x0 && sp.x <= x1 && sp.y >= y0 && sp.y <= y1) hits++;
            }
            bool offscreen = x1 < 0 || y1 < 0 || x0 > cam.pixelWidth || y0 > cam.pixelHeight;

            sb.AppendLine($"[MV核对] {child.name}  屏幕x[{x0:F0},{x1:F0}] y[{y0:F0},{y1:F0}]  " +
                          $"压到节点 {hits} 个" + (offscreen ? "  （在画面外）" : ""));
            if (hits > 0) bad++;
        }

        sb.AppendLine($"[MV核对] 合计 {sc.transform.childCount} 件，压到节点的 {bad} 件");
        File.Delete(FlagPath);
        EditorApplication.update -= Tick;
        File.WriteAllText(@"D:\unity_study\_downloads\sc_check.txt", sb.ToString(), Encoding.UTF8);
        Debug.Log("[MV核对] 已写入 sc_check.txt：" + bad + " 件压到节点");
    }
}
