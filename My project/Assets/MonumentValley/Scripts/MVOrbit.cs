using System;
using UnityEngine;

/// <summary>
/// 整塔旋转：相机永远不动，转的是整个世界（World 的原点就是轴心）。
///
/// 为什么要有它：纪念碑谷的核心操作之一是"把整个建筑转一个朝向"，
/// 换一个朝向之后，原本对不上的断口可能在屏幕上对齐，路就通了。
/// 它和单块机关（MVRotator）是两套东西：机关只转一块板，这里转全部。
///
/// 四种操作方式：
///   1. 右下角按钮     ← 逆时针 / 顺时针 →（每下转一格）
///   2. 键盘 Q / E    逆时针 / 顺时针一格
///   3. 键盘 R        顺时针一格（沿用旧习惯）
///   4. 鼠标右键左右拖动，松手吸附到最近的停靠位
///
/// 停靠位由 steps 决定：4 格 = 每 90°，也就是 0° / 90° / 180° / 270° 四个朝向。
/// </summary>
[DefaultExecutionOrder(-50)]
public class MVOrbit : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("被旋转的整体。它的原点就是旋转轴心，所以要把原点放在你希望绕转的位置")]
    public Transform world;
    [Tooltip("旋转期间暂停行走的角色")]
    public MVWalker walker;

    [Header("停靠")]
    [Tooltip("整塔分成几个停靠位。4 = 每 90° 一格，也就是四个朝向")]
    public int steps = 4;

    [Header("范围限制")]
    [Tooltip("勾上后只有 minStop ~ maxStop 之间的朝向能停，0 是初始朝向，-1 是逆时针一格")]
    public bool limitStops = false;
    public int minStop = -1;
    public int maxStop = 0;

    [Header("旋转条件")]
    [Tooltip("留空则不限制；指定后，角色必须进入该物体的渲染范围附近才能旋转世界")]
    public Transform rotationArea;
    [Tooltip("允许角色超出该区域边缘多少米；垂直方向额外放宽，避免桥面高度造成误判")]
    public float rotationAreaPadding = 0.8f;

    [Header("手感")]
    [Tooltip("横向拖过整个屏幕宽度对应的旋转角度")]
    public float dragDegrees = 160f;
    public float snapDuration = 0.4f;
    [Tooltip("超过这个像素距离才开始算拖动，否则视为点击")]
    public float dragThresholdPixels = 12f;

    [Header("界面")]
    public bool showButtons = true;

    public event Action RotationStarted;
    public event Action RotationFinished;

    float yaw;
    float dragStartYaw, dragStartX;
    bool pointerDown, dragging;
    float snapFrom, snapTo, snapT = 1f;
    Rect uiRect;

    public bool IsRotating => snapT < 1f;

    /// <summary>一格多少度。</summary>
    public float StepAngle => 360f / Mathf.Max(1, steps);

    /// <summary>当前停在第几格（0 起）。四个朝向就是 0 / 1 / 2 / 3。</summary>
    public int Stop
    {
        get
        {
            int s = Mathf.RoundToInt(yaw / StepAngle) % Mathf.Max(1, steps);
            return s < 0 ? s + steps : s;
        }
    }

    /// <summary>当前朝向的角度（0~360）。</summary>
    public float CurrentYaw => Mathf.Repeat(yaw, 360f);

    void Start()
    {
        if (world == null) world = transform;
        yaw = Mathf.Repeat(world.localEulerAngles.y, 360f);
        Apply(yaw);
    }

    void Update()
    {
        ReadPointer(out bool down, out bool held, out bool up, out float pointerX);

        if (!IsRotating)
        {
            if (down && !MVInputGate.Blocked && CanRotate)
            {
                pointerDown = true;
                dragging = false;
                dragStartX = pointerX;
                dragStartYaw = yaw;
            }

            if (pointerDown && held)
            {
                float dx = pointerX - dragStartX;
                if (!dragging && Mathf.Abs(dx) > dragThresholdPixels)
                {
                    dragging = true;
                    SetWalkerActive(false);
                    RotationStarted?.Invoke();
                }
                if (dragging)
                {
                    yaw = dragStartYaw - dx / Mathf.Max(1f, Screen.width) * dragDegrees;
                    if (limitStops)
                        yaw = Mathf.Clamp(yaw, minStop * StepAngle, maxStop * StepAngle);
                    Apply(yaw);
                }
            }

            if (pointerDown && up)
            {
                pointerDown = false;
                if (dragging)
                {
                    dragging = false;
                    SnapToNearest();
                }
            }

            if (!pointerDown && !dragging && !MVInputGate.Blocked && CanRotate)
            {
                if (KeyDown(Key.StepCW)) StepBy(1);
                else if (KeyDown(Key.StepCCW)) StepBy(-1);
            }
        }

        if (snapT < 1f)
        {
            snapT = Mathf.Clamp01(snapT + Time.deltaTime / Mathf.Max(0.01f, snapDuration));
            yaw = Mathf.Lerp(snapFrom, snapTo, Mathf.SmoothStep(0f, 1f, snapT));
            Apply(yaw);

            if (snapT >= 1f)
            {
                yaw = snapTo;
                SetWalkerActive(true);
                RotationFinished?.Invoke();
            }
        }
    }

    /// <summary>当前停在第几格（0 起，可负）。</summary>
    public int RawStop => Mathf.RoundToInt(yaw / StepAngle);

    /// <summary>某个停靠位是否允许停。</summary>
    public bool Allowed(int stopIndex) =>
        !limitStops || (stopIndex >= minStop && stopIndex <= maxStop);

    /// <summary>当前是否满足旋转位置条件。</summary>
    public bool CanRotate
    {
        get
        {
            if (rotationArea == null) return true;
            if (walker == null) return false;

            var renderers = rotationArea.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return Vector3.Distance(walker.transform.position, rotationArea.position) <= Mathf.Max(0.5f, rotationAreaPadding);

            bool hasBounds = false;
            Bounds area = new Bounds();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!hasBounds) { area = r.bounds; hasBounds = true; }
                else area.Encapsulate(r.bounds);
            }
            if (!hasBounds) return false;
            float pad = Mathf.Max(0f, rotationAreaPadding);
            area.Expand(new Vector3(pad * 2f, Mathf.Max(2f, pad * 2f), pad * 2f));
            return area.Contains(walker.transform.position);
        }
    }

    /// <summary>顺时针（dir=+1）或逆时针（dir=-1）转一格。按钮和键盘都走这里。</summary>
    public void StepBy(int dir)
    {
        if (IsRotating || !CanRotate) return;
        int s = Mathf.RoundToInt(yaw / StepAngle);
        int t = s + dir;
        if (!Allowed(t)) return;
        StartSnap(t * StepAngle);
    }

    /// <summary>转回第 index 格（0 起）。要直接指定朝向时用这个。</summary>
    public void StepTo(int index)
    {
        if (IsRotating || !CanRotate) return;
        if (!Allowed(index)) return;
        int cur = Mathf.RoundToInt(yaw / StepAngle);
        int curStop = ((cur % steps) + steps) % steps;
        int diff = index - curStop;
        StartSnap((cur + diff) * StepAngle);
    }

    void SnapToNearest()
    {
        int s = Mathf.RoundToInt(yaw / StepAngle);
        if (limitStops) s = Mathf.Clamp(s, minStop, maxStop);
        StartSnap(s * StepAngle);
    }

    void StartSnap(float target)
    {
        snapFrom = yaw;
        snapTo = target;
        snapT = 0f;
        SetWalkerActive(false);
        RotationStarted?.Invoke();
    }

    void Apply(float yawDegrees) => world.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);

    void SetWalkerActive(bool active)
    {
        // 注意：这里不能用 walker.enabled = active。
        // 禁用它会让"跟随脚下节点"一起停，角色就留在原地、不跟着整塔转，
        // 恢复的那一帧还会因为坐标差一次性瞬移。改成"暂停"它。
        if (walker != null) walker.SetPaused(!active);
    }

    void OnGUI()
    {
        if (!showButtons)
        {
            uiRect = default;
            MVInputGate.SetUIArea(uiRect);
            return;
        }

        // 左下角面板。IMGUI 的 y 从屏幕顶往下算，鼠标坐标从底往上算，
        // 所以这里存的是 IMGUI 坐标，MVInputGate.InUI 会自己翻转 y 再判断。
        uiRect = new Rect(12f, Screen.height - 58f, 340f, 46f);
        MVInputGate.SetUIArea(uiRect);

        GUILayout.BeginArea(uiRect, GUI.skin.box);
        GUILayout.BeginHorizontal();
        bool canRotate = CanRotate;

        GUI.enabled = canRotate && !IsRotating && Allowed(RawStop - 1);
        if (GUILayout.Button("◀ 逆时针", GUILayout.Width(96f), GUILayout.Height(30f))) StepBy(-1);

        GUILayout.FlexibleSpace();
        GUI.enabled = !IsRotating;
        GUILayout.Label(!canRotate
            ? "走到 K_bridge-draw"
            : (limitStops
                ? $"({CurrentYaw:F0}°)"
                : $"第 {Stop + 1} / {steps} 格  ({CurrentYaw:F0}°)"));
        GUILayout.FlexibleSpace();

        GUI.enabled = canRotate && !IsRotating && Allowed(RawStop + 1);
        if (GUILayout.Button("顺时针 ▶", GUILayout.Width(96f), GUILayout.Height(30f))) StepBy(1);
        GUI.enabled = true;

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    /// <summary>
    /// 计算在「当前旋转角度」下，把目标层沿视线方向推开多远，才能在屏幕上与源点重合。
    /// 关卡设计时用它来摆接缝，不用自己算三角函数。
    /// </summary>
    public Vector3 SeamOffset(Camera cam, float depth)
    {
        if (cam == null || world == null) return Vector3.zero;
        Vector3 local = world.InverseTransformDirection(-cam.transform.forward);
        return local.normalized * depth;
    }

    void ReadPointer(out bool down, out bool held, out bool up, out float x)
    {
        // 用右键：左键留给"点地面走路"和"点把手转机关"。
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) { down = held = up = false; x = 0f; return; }
        down = mouse.rightButton.wasPressedThisFrame;
        held = mouse.rightButton.isPressed;
        up = mouse.rightButton.wasReleasedThisFrame;
        x = mouse.position.ReadValue().x;
#elif ENABLE_LEGACY_INPUT_MANAGER
        down = Input.GetMouseButtonDown(1);
        held = Input.GetMouseButton(1);
        up = Input.GetMouseButtonUp(1);
        x = Input.mousePosition.x;
#else
        down = held = up = false; x = 0f;
#endif
    }

    enum Key { StepCW, StepCCW }

    static bool KeyDown(Key k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        return k == Key.StepCW
            ? (kb.eKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame)
            : kb.qKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return k == Key.StepCW
            ? (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.R))
            : Input.GetKeyDown(KeyCode.Q);
#else
        return false;
#endif
    }
}
