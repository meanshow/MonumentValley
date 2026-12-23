using UnityEngine;

/// <summary>
/// 条件连接：只有当某个机关停在指定角度时，这条边才存在。
///
/// 和 MVSeam 的分工：
/// - MVSeam 判"屏幕上贴不贴"，用来表达视觉错觉接出来的路；
/// - MVLinkGate 判"机关在不在这个角度"，用来表达"这两块板本来物理相邻，
///   但只要机关一转，它们就分离了"。
///
/// 典型场景：一块会转的路板，旁边挨着一段不动的落点。0° 时两块板是连着的，
/// 转开之后就不再相邻——这条连接必须随角度消失，否则角色会顺着一条
/// 屏幕上根本不存在的边飘过去。
/// </summary>
[DisallowMultipleComponent]
public class MVLinkGate : MonoBehaviour
{
    public MVNode a;
    public MVNode b;

    [Tooltip("受哪个机关控制")]
    public MVRotator gate;

    [Tooltip("机关转到这个角度（0~360）时这条边才成立")]
    public float activeYaw = 0f;

    [Tooltip("角度容差，单位度")]
    public float angularTolerance = 3f;

    bool linked;

    void Awake()
    {
        linked = a != null && b != null && a.next.Contains(b);
    }

    void Update()
    {
        if (a == null || b == null || gate == null) return;

        float delta = Mathf.Abs(Mathf.DeltaAngle(gate.Yaw, activeYaw));
        bool should = delta <= angularTolerance;

        if (should == linked) return;
        linked = should;

        if (should)
        {
            if (!a.next.Contains(b)) a.next.Add(b);
            if (!b.next.Contains(a)) b.next.Add(a);
            Debug.Log($"[MV] 条件连接 {a.name} ↔ {b.name} 成立（{gate.name} 回到 {activeYaw:F0}°）");
        }
        else
        {
            a.next.Remove(b);
            b.next.Remove(a);
            Debug.Log($"[MV] 条件连接 {a.name} ↔ {b.name} 断开（{gate.name} 现在 {gate.Yaw:F0}°，只认 {activeYaw:F0}°）");
        }
    }
}
