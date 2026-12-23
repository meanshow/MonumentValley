using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 三种连接的手工工具。只做一件事：把 Hierarchy 里选中的两个 MVNode 接起来。
///
/// 三种边对应三种几何关系，用错了不会报错，只会让角色从空气上走过去：
///   硬连接   —— 同一块刚体，永远分不开
///   接缝     —— 两块刚体，但断口在正交画面里重合（视错觉）
///   条件连接 —— 两块刚体，转到指定角度时才开口（真实行走）
/// </summary>
public static class MVLinkTools
{
    const string Root = "Monument Valley/";

    // =================================================================
    //  0. 新建节点
    // =================================================================
    [MenuItem(Root + "0. 新建节点（放在选中物体处）", false, 9)]
    static void CreateNode()
    {
        var sel = Selection.activeTransform;
        var go = new GameObject("N_新节点");
        if (sel != null)
        {
            go.transform.position = sel.position;
            go.transform.SetParent(sel.parent, true);
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            go.transform.position = SceneView.lastActiveSceneView.pivot;
        }

        go.AddComponent<MVNode>();
        Undo.RegisterCreatedObjectUndo(go, "Create Node");
        Selection.activeGameObject = go;
        Debug.Log("[MV] 新建节点 " + go.name + "（选中父物体后再点一次，节点会落在它身上）");
    }

    // =================================================================
    //  1. 硬连接
    // =================================================================
    [MenuItem(Root + "1. 硬连接（同一块刚体）", false, 10)]
    static void MakeHardLink()
    {
        if (!TryGetTwo(out var a, out var b)) return;

        if (!SameRigid(a, b))
        {
            Debug.LogError($"[MV] {a.name} 和 {b.name} 分属不同的刚体。硬连接感知不到旋转，" +
                           "机关一转它们就断开了，但图上还连着——角色会从空气上走过去。改用 2 或 3。");
            return;
        }

        Undo.RecordObject(a, "Hard Link");
        Undo.RecordObject(b, "Hard Link");
        if (!a.next.Contains(b)) a.next.Add(b);
        if (!b.next.Contains(a)) b.next.Add(a);
        EditorUtility.SetDirty(a);
        EditorUtility.SetDirty(b);

        Save(a, $"[MV] 硬连接 {a.name} ↔ {b.name}（永远通行）");
    }

    // =================================================================
    //  2. 接缝
    // =================================================================
    [MenuItem(Root + "2. 接缝（屏幕重合）", false, 11)]
    static void MakeSeam()
    {
        if (!TryGetTwo(out var a, out var b)) return;

        var go = new GameObject($"Seam_{a.name}_{b.name}");
        var host = CommonRoot(a, b);
        if (host != null) go.transform.SetParent(host, false);

        var s = go.AddComponent<MVSeam>();
        s.a = a;
        s.b = b;

        Undo.RegisterCreatedObjectUndo(go, "Create Seam");
        Selection.activeGameObject = go;

        // 建完立刻体检，不要让用户自己猜通没通
        float gap = ScreenGap(a, b);
        float d3 = Vector3.Distance(a.transform.position, b.transform.position);
        string verdict = gap <= s.tolerancePixels ? "会接通" : "现在是断的";

        Save(a, $"[MV] 接缝 {a.name} ↔ {b.name}：屏幕差 {gap:F1} px（容差 {s.tolerancePixels:F0}）" +
                 $"，三维距离 {d3:F2} m → {verdict}");

        if (gap > s.tolerancePixels)
            Debug.LogWarning("[MV] 说明两点不在同一条视线上。修法二选一：" +
                             "把平台沿屏幕方向平移；或者把节点沿视线方向挪（沿视线挪不改变屏幕位置，只改深度）。");
        else if (d3 < 0.5f)
            Debug.LogWarning($"[MV] 两点只隔 {d3:F2} 米，这不是接缝，是同一个地方，用 1（硬连接）更合适。");
    }

    // =================================================================
    //  3. 条件连接
    // =================================================================
    [MenuItem(Root + "3. 条件连接（按机关角度）", false, 12)]
    static void MakeGate()
    {
        if (!TryGetTwo(out var a, out var b)) return;

        var ra = FindRotatorOf(a);
        var rb = FindRotatorOf(b);

        if (ra != null && rb != null)
        {
            Debug.LogError("[MV] 两个节点在同一个机关下面，它们本来就是一块刚体，永远分不开。用 1（硬连接）。");
            return;
        }
        if (ra == null && rb == null)
        {
            Debug.LogError("[MV] 两个节点都不在任何机关下面，它们永远不分离。用 1（硬连接）。");
            return;
        }

        var rot = ra ?? rb;
        float yaw = Mathf.Repeat(rot.Yaw, 360f);

        var go = new GameObject($"Gate_{a.name}_{b.name}");
        var host = CommonRoot(a, b);
        if (host != null) go.transform.SetParent(host, false);

        var g = go.AddComponent<MVLinkGate>();
        g.a = a;
        g.b = b;
        g.gate = rot;
        g.activeYaw = yaw;      // 就按此刻这个角度认

        Undo.RegisterCreatedObjectUndo(go, "Create Gate");
        Selection.activeGameObject = go;

        Save(a, $"[MV] 条件连接 {a.name} ↔ {b.name}：只在 {rot.name} 处于 {yaw:F0}° 时成立" +
                 $"（当前就是 {yaw:F0}°，所以现在通的）");
    }

    // =================================================================
    //  4. 接缝锚点
    // =================================================================
    [MenuItem(Root + "4. 把选中的节点标为接缝锚点（不许停留）", false, 13)]
    static void MarkSeamAnchor()
    {
        var nodes = new List<MVNode>();
        foreach (var go in Selection.gameObjects)
        {
            var n = go.GetComponent<MVNode>();
            if (n != null && !nodes.Contains(n)) nodes.Add(n);
        }
        if (nodes.Count == 0)
        {
            Debug.LogError("[MV] 先在 Hierarchy 里选中要标记的节点");
            return;
        }

        foreach (var n in nodes)
        {
            Undo.RecordObject(n, "Mark Seam Anchor");
            n.seamAnchor = true;
            EditorUtility.SetDirty(n);
        }

        Save(nodes[0], $"[MV] 已标记 {nodes.Count} 个接缝锚点：{string.Join("、", nodes.ConvertAll(n => n.name))}（不许停在那里）");
    }

    [MenuItem(Root + "4. 把选中的节点标为接缝锚点（不许停留）", true)]
    static bool ValidateAnchor() => CountSelectedNodes() >= 1;

    // =================================================================

    [MenuItem(Root + "1. 硬连接（同一块刚体）", true)]
    [MenuItem(Root + "2. 接缝（屏幕重合）", true)]
    [MenuItem(Root + "3. 条件连接（按机关角度）", true)]
    static bool Validate() => CountSelectedNodes() == 2;

    static int CountSelectedNodes()
    {
        int n = 0;
        foreach (var go in Selection.gameObjects)
            if (go.GetComponent<MVNode>() != null) n++;
        return n;
    }

    static bool TryGetTwo(out MVNode a, out MVNode b)
    {
        a = b = null;
        var found = new List<MVNode>();
        foreach (var go in Selection.gameObjects)
        {
            var n = go.GetComponent<MVNode>();
            if (n != null && !found.Contains(n)) found.Add(n);
        }

        if (found.Count != 2)
        {
            Debug.LogError($"[MV] 需要正好选中两个带 MVNode 的物体（Ctrl + 点第二个），现在选了 {found.Count} 个");
            return false;
        }

        a = found[0];
        b = found[1];
        return true;
    }

    /// <summary>两个节点是不是受同一个机关控制，也就是同一块刚体。</summary>
    static bool SameRigid(MVNode a, MVNode b) => FindRotatorOf(a) == FindRotatorOf(b);

    static MVRotator FindRotatorOf(MVNode n)
    {
        if (n == null) return null;
        foreach (var r in Object.FindObjectsByType<MVRotator>(FindObjectsSortMode.None))
            if (r.pivot != null && n.transform.IsChildOf(r.pivot))
                return r;
        return null;
    }

    static Transform CommonRoot(MVNode a, MVNode b)
    {
        Transform t = a.transform;
        while (t != null && !b.transform.IsChildOf(t)) t = t.parent;
        return t;
    }

    static Camera FindCamera()
    {
        var cam = Camera.main;
        if (cam != null) return cam;
        var all = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        return all.Length > 0 ? all[0] : null;
    }

    static float ScreenGap(MVNode a, MVNode b)
    {
        var cam = FindCamera();
        if (cam == null) return float.NaN;
        return Vector2.Distance(
            cam.WorldToScreenPoint(a.transform.position),
            cam.WorldToScreenPoint(b.transform.position));
    }

    static void Save(MVNode node, string message)
    {
        var sc = node.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        Debug.Log(message + "（场景已保存）");
    }
}
