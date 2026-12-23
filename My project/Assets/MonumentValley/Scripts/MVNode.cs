using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一个可站立点。连通关系完全由 next 列表决定，和碰撞体、物理、NavMesh 都无关。
/// 这就是「错位平台能走通」的全部秘密：走不走得过去，是你在 Inspector 里说了算。
/// </summary>
[DisallowMultipleComponent]
public class MVNode : MonoBehaviour
{
    [Tooltip("从这个点可以直接走到的其他点。互为邻居要两边都加，或运行时用 MVSeam 自动维护")]
    public List<MVNode> next = new List<MVNode>();

    [Tooltip("接缝锚点：只用来连缝，角色不许停在这里（路径可以经过）。" +
             "点了它会把目标自动换成同一块几何上最近的普通点，避免小人在缝上悬着。")]
    public bool seamAnchor;

    void OnDrawGizmos()
    {
        // 接缝锚点画成黄色，提醒你这不是一个落脚点
        Gizmos.color = seamAnchor
            ? new Color(1f, 0.85f, 0.25f, 0.95f)
            : new Color(0.25f, 0.85f, 1f, 0.9f);
        Gizmos.DrawSphere(transform.position, seamAnchor ? 0.16f : 0.12f);

        if (next == null) return;
        foreach (var n in next)
        {
            if (n == null) continue;
            // 三维距离很近 = 正常相邻；很远 = 视觉接缝
            bool near = Vector3.Distance(transform.position, n.transform.position) < 2f;
            Gizmos.color = near
                ? new Color(0.3f, 1f, 0.45f, 0.85f)
                : new Color(1f, 0.35f, 0.62f, 0.95f);
            Gizmos.DrawLine(transform.position, n.transform.position);
        }
    }
}
