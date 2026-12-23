using UnityEngine;

/// <summary>
/// 视觉接缝：两个节点在三维里可能隔着好几米，但在正交画面里重合，
/// 于是它们之间"存在"一条路。每帧检查一次——一旦镜头角度或旋转让它们错开，
/// 这条连接就自动断开，不需要你手动维护。
/// </summary>
[DisallowMultipleComponent]
public class MVSeam : MonoBehaviour
{
    public MVNode a;
    public MVNode b;

    [Tooltip("两个断点在屏幕上相差多少像素以内算连通。必须 ≤ MVWalker 的接缝瞬移阈值，否则会出现「路断着、角色却飘过去」")]
    public float tolerancePixels = 4f;

    bool linked;

    void Awake()
    {
        // 场景里这条连接可能已经被写死在节点上（生成器、或者手动拖的）。
        // 先用实际状态初始化，否则第一帧会因为"状态没变"而跳过移除，
        // 结果接缝明明断着，角色却能凭空走过去。
        linked = a != null && b != null && a.next.Contains(b);
    }

    void Update()
    {
        if (a == null || b == null) return;
        var cam = Camera.main;
        if (cam == null) return;

        // 直接量两个断点在屏幕上的像素距离，而不是先算世界空间再换算。
        // 原因：用世界单位判断会变成"容差 0.35 米 ≈ 十几个像素"，
        // 于是屏幕上明明看得见一条缝，路却是通的——角色会踩着空气走过去。
        // 唯一可靠的标准是：眼睛看见它们贴着，才算通。
        Vector3 sa = cam.WorldToScreenPoint(a.transform.position);
        Vector3 sb = cam.WorldToScreenPoint(b.transform.position);
        if (sa.z <= 0f || sb.z <= 0f) return;

        float gap = Vector2.Distance(sa, sb);
        bool should = gap <= tolerancePixels;

        if (should == linked) return;
        linked = should;

        if (should)
        {
            if (!a.next.Contains(b)) a.next.Add(b);
            if (!b.next.Contains(a)) b.next.Add(a);
            Debug.Log($"[MV] 接缝 {a.name} ↔ {b.name} 接通，屏幕错位 {gap:F1} px");
        }
        else
        {
            a.next.Remove(b);
            b.next.Remove(a);
            Debug.Log($"[MV] 接缝 {a.name} ↔ {b.name} 断开，屏幕错位 {gap:F1} px（容差 {tolerancePixels} px）");
        }
    }
}
