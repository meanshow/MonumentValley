using UnityEngine;

/// <summary>
/// 单个「机关块」的旋转。挂在模块的轴心上，绕自己的 local Y 走 90° 一格。
///
/// 用法：把一整个模块（路板 + 它自己的节点 + 装饰）都挂在同一个父物体下，
/// 父物体的 local 原点放在你想要的旋转轴上，然后把这个脚本挂到父物体上。
/// 节点是父物体的子物体，会跟着一起转；接缝由 MVSeam 每帧用屏幕投影重新判定，
/// 所以"转到某个角度路才通"不需要写任何额外的连线逻辑——转到位，路自己就接上了。
///
/// 点击轴上那个把手（需要有 Collider）触发一次 90°。旋转期间角色暂停，
/// 如果它正站在这块上面，会跟着一起转过去。
/// </summary>
[DefaultExecutionOrder(-60)]
public class MVRotator : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("真正被旋转的物体，默认就是自己。它的 local 原点就是轴心")]
    public Transform pivot;
    public MVWalker walker;
    public Camera cam;
    [Tooltip("点击这个物体触发旋转，需要带 Collider，一般就是轴上的那个小方块")]
    public Transform handle;

    [Header("手感")]
    public float stepDegrees = 90f;
    public float duration = 0.5f;

    [Header("操作条件")]
    [Tooltip("勾上后，角色必须先走到把手（黄色方块）附近，才能按动它；离开就按不动")]
    public bool needWalkNear = true;
    [Tooltip("靠近判定半径（米）。按 3D 距离算，所以站在正下方的平台也不算近")]
    public float nearRadius = 2.4f;
    [Tooltip("够得着时把手的颜色")]
    public Color nearTint = new Color(0.91f, 0.76f, 0.42f);
    [Tooltip("够不着时把手的颜色（变灰，给玩家提示）")]
    public Color farTint = new Color(0.62f, 0.60f, 0.64f);

    float fromYaw, toYaw, t = 1f;
    bool rotating;
    bool pressBlocked;
    Transform walkerHome;
    Renderer handleRenderer;
    MaterialPropertyBlock mpb;
    bool nearNow;

    public bool IsRotating => rotating;

    /// <summary>当前朝向（0~360）。条件连接拿它来判断"机关在不在某个格子"。</summary>
    public float Yaw => pivot != null ? Mathf.Repeat(pivot.localEulerAngles.y, 360f) : 0f;

    /// <summary>角色现在够不够得着这个把手。</summary>
    public bool WalkerInReach => !needWalkNear || Near();

    void Awake()
    {
        if (pivot == null) pivot = transform;
        if (cam == null) cam = Camera.main;
        if (handle != null) handleRenderer = handle.GetComponentInChildren<Renderer>();
    }

    void Update()
    {
        if (rotating) Advance();

        nearNow = WalkerInReach;
        UpdateHandleTint();

        if (ReadDown())
        {
            pressBlocked = false;
            if (!rotating && nearNow && HitHandle())
            {
                pressBlocked = true;
                MVInputGate.Block();     // 这一下点击归我，别再让走路和转整塔响应
                Step();
            }
            // 够不着时故意不 Block：这一下点击按"走路指令"处理，
        // 角色会往那边走；走到位了再点才能转。
        }

        if (pressBlocked && !ReadHeld())
        {
            // 用"鼠标还按着吗"来解闸，而不是等 released 事件：
            // 手指在窗口外松开时事件可能收不到，闸就会永久卡死，之后怎么点都不动了。
            pressBlocked = false;
            MVInputGate.Unblock();
        }
    }

    /// <summary>角色与把手的 3D 距离是否在 nearRadius 内。</summary>
    bool Near()
    {
        if (walker == null) walker = FindFirstObjectByType<MVWalker>();
        if (walker == null) return false;

        Transform target = handle != null ? handle : transform;
        if (target == null) return false;

        return Vector3.Distance(walker.transform.position, target.position) <= nearRadius;
    }

    /// <summary>把手颜色：够得着亮黄，够不着变灰。用属性块改，不动共享材质。</summary>
    void UpdateHandleTint()
    {
        if (handleRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        handleRenderer.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", nearNow ? nearTint : farTint);
        handleRenderer.SetPropertyBlock(mpb);
    }

    void Step()
    {
        fromYaw = pivot.localEulerAngles.y;
        toYaw = fromYaw + stepDegrees;
        t = 0f;
        rotating = true;

        AttachWalker();
        if (walker != null) walker.enabled = false;
    }

    void Advance()
    {
        t = Mathf.Clamp01(t + Time.deltaTime / Mathf.Max(0.01f, duration));
        float yaw = Mathf.LerpAngle(fromYaw, toYaw, Mathf.SmoothStep(0f, 1f, t));

        Vector3 e = pivot.localEulerAngles;
        pivot.localRotation = Quaternion.Euler(e.x, yaw, e.z);

        if (t >= 1f)
        {
            rotating = false;
            pivot.localRotation = Quaternion.Euler(pivot.localEulerAngles.x, toYaw, pivot.localEulerAngles.z);
            DetachWalker();
            if (walker != null) walker.enabled = true;
        }
    }

    /// <summary>角色正站在这一块上时，把它暂时挂到 pivot 下面，转的时候才会被带着走。</summary>
    void AttachWalker()
    {
        if (walker == null || walker.Current == null) return;
        if (!walker.Current.transform.IsChildOf(pivot)) return;

        walkerHome = walker.transform.parent;
        walker.transform.SetParent(pivot, true);   // 保持世界位置
    }

    void DetachWalker()
    {
        if (walkerHome == null) return;
        walker.transform.SetParent(walkerHome, true);
        walkerHome = null;
    }

    /// <summary>场景卸载或组件被关掉时，别把角色留在"暂停"状态里。</summary>
    void OnDisable()
    {
        pressBlocked = false;
        MVInputGate.Unblock();
        DetachWalker();
        if (walker != null) walker.enabled = true;
    }

    bool HitHandle()
    {
        if (handle == null || cam == null) return false;
        Ray ray = cam.ScreenPointToRay(PointerPosition());
        if (!Physics.Raycast(ray, out RaycastHit hit, 500f)) return false;
        return hit.transform == handle || hit.transform.IsChildOf(handle);
    }

    static bool ReadDown()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    static bool ReadHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }

    static bool ReadUp()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.leftButton.wasReleasedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonUp(0);
#else
        return false;
#endif
    }

    static Vector2 PointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null ? m.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }

    void Reset()
    {
        pivot = transform;
        cam = Camera.main;
    }
}
