using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 在节点图上行走：点屏幕任意位置，走到离点击处最近的节点。
/// 移动完全靠节点位置插值，不依赖碰撞体、刚体或 NavMesh。
/// 跨越接缝时两个端点相隔数米，但因为正交投影是线性映射，
/// 两点之间的线性插值投影到屏幕上依然是一条直线——所以看起来是平着走过去的。
/// </summary>
public class MVWalker : MonoBehaviour
{
    [Header("移动")]
    public float speed = 3f;
    [Tooltip("点击距离节点多少像素以内算点到它")]
    public float clickRadiusPixels = 220f;
    [Tooltip("按下到抬起移动超过这个像素就当拖动，不算点击")]
    public float clickTolerancePixels = 10f;
    [Tooltip("两个节点在屏幕上距离小于这个像素、而三维距离又很远时，视为接缝边，直接瞬移")]
    public float seamScreenPixels = 6f;

    [Header("自动演示")]
    [Tooltip("填了目标节点，Play 之后会自动走过去一次，方便直接看效果")]
    public MVNode autoTarget;
    public float autoDelay = 1.5f;

    readonly List<MVNode> path = new List<MVNode>();
    int index;
    MVNode current;
    Vector2 pressPos;
    bool pressed;
    bool pressBlocked;
    float autoTimer;
    bool autoDone;
    Vector3 stepFrom;
    Vector3 lastNodePos;
    bool paused;

    public MVNode Current => current;

    /// <summary>
    /// 暂停：不响应点击、不走路，但仍然跟着脚下的节点走。
    /// 整塔旋转时必须走这里，而不是 enabled = false——
    /// 组件被禁用后 FollowNode 也停了，脚下的节点已经跟着塔转走，角色的坐标还停在原处，
    /// 恢复启用的第一帧按"节点位移"一算，就会整体瞬移过去，看起来就是闪到别的地方。
    /// </summary>
    public void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        if (!paused) return;

        // 暂停的同时立刻停在脚下节点上，避免在半路上悬着
        path.Clear();
        if (current != null)
        {
            transform.position = current.transform.position;
            stepFrom = transform.position;
            lastNodePos = transform.position;
        }
    }

    void Start()
    {
        current = Nearest(transform.position);
        if (current != null) transform.position = current.transform.position;
        stepFrom = transform.position;
        lastNodePos = transform.position;
        autoTimer = autoDelay;
    }

    void Update()
    {
        // 旋转期间：只跟脚下节点，别的一概不处理
        if (paused)
        {
            FollowNode();
            return;
        }

        // 自动演示：只跑一次，之后交回手动点击
        if (!autoDone && autoTarget != null)
        {
            autoTimer -= Time.deltaTime;
            if (autoTimer <= 0f)
            {
                autoDone = true;
                GoTo(autoTarget);
            }
        }

        HandleClick();

        if (path.Count == 0) { FollowNode(); return; }

        TrimPath();
        if (path.Count == 0) { FollowNode(); return; }

        MVNode node = path[index];
        if (node == null) { path.Clear(); return; }

        Vector3 targetPos = node.transform.position;

        // 接缝边：三维距离很远、屏幕距离几乎为零。
        // 这种边如果按距离插值，角色会在屏幕上原地不动好几秒（沿视线的位移投影为零），
        // 看起来就是"卡在接缝处"。所以直接瞬移——跳过去在屏幕上同样看不出任何变化。
        if (IsSeamEdge(stepFrom, targetPos))
        {
            transform.position = targetPos;
            stepFrom = targetPos;
            lastNodePos = targetPos;
            current = node;
            index++;
            if (index >= path.Count) path.Clear();
            return;
        }

        Vector3 delta = targetPos - transform.position;
        float step = speed * Time.deltaTime;

        if (delta.magnitude <= step)
        {
            transform.position = targetPos;
            stepFrom = targetPos;
            lastNodePos = targetPos;
            current = node;
            index++;
            if (index >= path.Count) path.Clear();
            return;
        }

        transform.position += delta.normalized * step;

        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        if (flat.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

    /// <summary>
    /// 站在会动的平台上时，脚底要跟着走。
    /// 注意这里是"直接对齐节点的世界坐标"，不是按位移增量平移：
    /// 角色本身就挂在 World 下面，整塔一转，层级已经把角色一起带走了；
    /// 再按节点位移加一次就是双倍位移，表现就是旋转时人闪到别处。
    /// </summary>
    void FollowNode()
    {
        if (current == null) return;
        Vector3 np = current.transform.position;
        transform.position = np;
        stepFrom = np;
        lastNodePos = np;
    }

    /// <summary>
    /// 接缝锚点不许当落脚点。点了它，就改成走同一块几何上最近的那个普通点。
    /// 只改"终点"——路径中间路过的接缝点照旧，因为接缝边本来就是瞬移，一帧就跨过去了，
    /// 不会在缝上停留。
    /// </summary>
    MVNode ResolveStop(MVNode dest)
    {
        if (dest == null || !dest.seamAnchor) return dest;

        MVNode best = null;
        float bestD = float.MaxValue;
        foreach (var nb in dest.next)
        {
            if (nb == null || nb.seamAnchor) continue;
            // 接缝另一侧的点在三维里隔着好几米，不算"同一块几何"的落脚点
            if (IsSeamEdge(dest.transform.position, nb.transform.position)) continue;

            float d = Vector3.Distance(dest.transform.position, nb.transform.position);
            if (d < bestD) { bestD = d; best = nb; }
        }

        if (best == null)
        {
            Debug.LogWarning($"[MV] {dest.name} 是接缝锚点、不许停留，可它这块几何上找不到别的落脚点。" +
                             "在它旁边放一个普通 MVNode（不勾 Seam Anchor）就好了。");
            return null;
        }

        Debug.Log($"[MV] {dest.name} 是接缝锚点，改去同一块几何上的 {best.name}");
        return best;
    }

    /// <summary>
    /// 用 Dijkstra 找路。注意不要用"三维直线距离"做 A* 的启发函数：
    /// 接缝边在三维里很长、逻辑上却很短，启发函数会算错，导致角色绕远路。
    /// </summary>
    public void GoTo(MVNode dest)
    {
        if (dest == null) return;
        dest = ResolveStop(dest);
        if (dest == null) return;
        if (current == null) current = Nearest(transform.position);
        if (current == null) return;
        if (current == dest) { path.Clear(); return; }

        var dist = new Dictionary<MVNode, float> { [current] = 0f };
        var prev = new Dictionary<MVNode, MVNode>();
        var open = new List<MVNode> { current };

        while (open.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < open.Count; i++)
                if (dist[open[i]] < dist[open[best]]) best = i;

            MVNode n = open[best];
            open.RemoveAt(best);
            if (n == dest) break;

            foreach (var nb in n.next)
            {
                if (nb == null) continue;
                float w = Mathf.Min(Vector3.Distance(n.transform.position, nb.transform.position), 1.5f);
                float nd = dist[n] + w;
                if (!dist.TryGetValue(nb, out float old) || nd < old)
                {
                    dist[nb] = nd;
                    prev[nb] = n;
                    if (!open.Contains(nb)) open.Add(nb);
                }
            }
        }

        if (!dist.ContainsKey(dest))
        {
            // 走不到的时候一定要说清楚，否则表现就是"点了没反应"，极难排查
            Debug.LogWarning($"[MV] 走不到 {dest.name}：从 {current.name} 出发这条路的图是断的。" +
                             $"可达 {CountReachable(current)}/{FindNodes().Length} 个节点——多半是接缝断开着（机关不在对的格子上），" +
                             $"也可能是两块几何根本没有连通。");
            return;
        }

        path.Clear();
        MVNode c = dest;
        while (c != current && prev.ContainsKey(c))
        {
            path.Add(c);
            c = prev[c];
        }
        path.Reverse();
        index = 0;
        stepFrom = transform.position;
    }

    /// <summary>
    /// 每帧校验剩下的路还成不成立。
    ///
    /// 路径是点击那一刻算好的，算完就固定了。但机关一转，接缝会当场断开，
    /// 图变了、路径没变——不校验的话角色会顺着旧路线从空气上走过去，
    /// 这就是"走断路"。所以每帧从头核对剩下的边，一旦某条边不在了，
    /// 就在这条边之前截断，走到最后一个还连着的节点为止。
    /// </summary>
    void TrimPath()
    {
        if (path.Count == 0 || current == null) return;

        MVNode from = current;
        int keep = 0;
        for (int i = index; i < path.Count; i++)
        {
            var n = path[i];
            if (n == null || !from.next.Contains(n)) break;
            keep++;
            from = n;
        }

        int remaining = path.Count - index;
        if (keep == remaining) return;   // 整条路都还成立

        if (keep == 0)
        {
            // 连第一步都不成立：退回当前节点，不要停在半空
            path.Clear();
            transform.position = current.transform.position;
            stepFrom = transform.position;
            lastNodePos = transform.position;
            Debug.Log($"[MV] {current.name} 往外的边断开了（机关转了？），停在原地");
            return;
        }

        string stop = path[index + keep - 1].name;
        path.RemoveRange(index + keep, remaining - keep);
        Debug.Log($"[MV] 路在 {stop} 之后断了（机关转了？），走到那里为止");
    }

    /// <summary>
    /// 一条边是不是接缝：三维里隔着几米，屏幕上却几乎重合。
    /// 用屏幕距离判断，和 MVSeam 用的是同一个标准，不会随缩放或分辨率变化而误判。
    /// </summary>
    bool IsSeamEdge(Vector3 a, Vector3 b)
    {
        if (Vector3.Distance(a, b) < 0.5f) return false;
        var cam = Camera.main;
        if (cam == null) return false;

        Vector3 sa = cam.WorldToScreenPoint(a);
        Vector3 sb = cam.WorldToScreenPoint(b);
        if (sa.z <= 0f || sb.z <= 0f) return false;

        return Vector2.Distance(sa, sb) <= seamScreenPixels;
    }

    /// <summary>从某个节点出发，沿现有连接能摸到多少个节点。用来快速判断"图是不是断了"。</summary>
    int CountReachable(MVNode from)
    {
        if (from == null) return 0;
        var seen = new HashSet<MVNode> { from };
        var stack = new Stack<MVNode>();
        stack.Push(from);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            foreach (var nb in n.next)
                if (nb != null && seen.Add(nb)) stack.Push(nb);
        }
        return seen.Count;
    }

    MVNode Nearest(Vector3 pos)
    {
        MVNode best = null;
        float bestD = float.MaxValue;
        foreach (var n in FindNodes())
        {
            float d = Vector3.Distance(pos, n.transform.position);
            if (d < bestD) { bestD = d; best = n; }
        }
        return best;
    }

    MVNode PickNode()
    {
        var cam = Camera.main;
        if (cam == null) return null;

        Vector2 m = PointerPosition();
        MVNode best = null;
        float bestD = clickRadiusPixels;

        foreach (var n in FindNodes())
        {
            Vector3 sp = cam.WorldToScreenPoint(n.transform.position);
            if (sp.z <= 0f) continue;
            float d = Vector2.Distance(new Vector2(sp.x, sp.y), m);
            if (d < bestD) { bestD = d; best = n; }
        }
        return best;
    }

    static MVNode[] FindNodes()
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindObjectsByType<MVNode>(FindObjectsSortMode.None);
#else
        return Object.FindObjectsOfType<MVNode>();
#endif
    }

    // 只在"按下和抬起位置几乎相同"时才当作点击，
    // 否则拖动转塔时角色会被误触发。
    void HandleClick()
    {
        bool down, up;
        Vector2 pos;
        ReadPointerState(out down, out up, out pos);

        if (down)
        {
            pressPos = pos;
            pressed = true;
            // 这一下如果被机关把手吃掉了，就不能再当成"走路"
            pressBlocked = MVInputGate.Blocked;
        }

        if (pressed && up)
        {
            pressed = false;
            if (!pressBlocked && Vector2.Distance(pos, pressPos) < clickTolerancePixels && !MVInputGate.InUI(pos))
            {
                MVNode target = PickNode();
                if (target != null)
                {
                    Debug.Log($"[MV] 点击 → 目标节点 {target.name}");
                    GoTo(target);
                }
                else
                {
                    Debug.LogWarning("[MV] 点击处附近没有节点，靠近路面试试");
                }
            }
        }
    }

    void ReadPointerState(out bool down, out bool up, out Vector2 pos)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) { down = up = false; pos = Vector2.zero; return; }
        down = mouse.leftButton.wasPressedThisFrame;
        up = mouse.leftButton.wasReleasedThisFrame;
        pos = mouse.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
        down = Input.GetMouseButtonDown(0);
        up = Input.GetMouseButtonUp(0);
        pos = Input.mousePosition;
#else
        down = up = false; pos = Vector2.zero;
#endif
    }

    Vector2 PointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }
}
