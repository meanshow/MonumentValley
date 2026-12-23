using UnityEngine;

/// <summary>
/// 视角转 90°：相机绕着场景（IsometricCameraRig 的 pivot）顺时针 / 逆时针各转一格，
/// 再按一次就转到下一格，按反方向就转回来。
///
/// 为什么单独一个组件：IsometricCameraRig 本身只负责"摆位"，不给玩家操作入口。
/// 这个组件负责入口——键盘 Q / E，或屏幕左下角两个按钮。
/// 转向靠 rig.SnapRotate()，由 rig 自己插值，所以是平滑转过去而不是瞬切。
///
/// 注意：正交投影下视角转了 90°，屏幕上的接缝会对不上（接缝是按某个视角摆的），
/// 这正是纪念碑谷"换个朝向别处连通"的机制，不是 bug。
/// </summary>
[DefaultExecutionOrder(-40)]
[DisallowMultipleComponent]
public class MVCameraTurn : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("留空则自动找同物体上或场景里的 IsometricCameraRig")]
    public IsometricCameraRig rig;

    [Header("按键")]
    public bool useKeys = true;
    public KeyCode clockwiseKey = KeyCode.E;
    public KeyCode counterClockwiseKey = KeyCode.Q;

    [Header("界面")]
    public bool showButtons = true;

    [Tooltip("如果感觉转反了，勾上这个")]
    public bool invert;

    [Header("范围限制")]
    [Tooltip("勾上后只能在 minSteps ~ maxSteps 之间转，一格 = 90°")]
    public bool limitRange = true;
    [Tooltip("能往逆时针转几格（-1 = 起步后再往逆时针最多一格）")]
    public int minSteps = -1;
    [Tooltip("能往顺时针转几格（0 = 起步时不能再往顺时针转）")]
    public int maxSteps = 0;

    Rect uiRect;
    float lastStepTime;
    float baseYaw;
    int step;

    void Awake()
    {
        if (rig == null) rig = GetComponent<IsometricCameraRig>();
        if (rig == null) rig = FindFirstObjectByType<IsometricCameraRig>();
    }

    void Start()
    {
        // 以进入播放时的朝向为 0 格，后面所有限制都相对它算
        if (rig != null) baseYaw = rig.yaw;
        step = 0;
    }

    /// <summary>当前在第几格（相对初始朝向）。</summary>
    public int Step => step;

    /// <summary>初始朝向的角度，仅用于排查。</summary>
    public float BaseYaw => baseYaw;

    void Update()
    {
        if (rig == null || !useKeys) return;
        if (MVInputGate.Blocked) return;

        // 转一次就别在同一批输入里再触发，避免一帧跳两格
        float now = Time.unscaledTime;
        if (now - lastStepTime < 0.15f) return;

        if (KeyDown(clockwiseKey)) TurnCW();
        else if (KeyDown(counterClockwiseKey)) TurnCCW();
    }

    /// <summary>顺时针 90°。</summary>
    public void TurnCW() => Turn(1);

    /// <summary>逆时针 90°（按一下就把顺时针转回来的那个方向）。</summary>
    public void TurnCCW() => Turn(-1);

    /// <summary>这一格还能不能转（按钮用它变灰）。</summary>
    public bool CanTurn(int sign)
    {
        if (!limitRange) return true;
        int s = invert ? -sign : sign;
        int next = step + s;
        return next >= minSteps && next <= maxSteps;
    }

    void Turn(int sign)
    {
        if (rig == null) return;
        if (!CanTurn(sign)) return;

        lastStepTime = Time.unscaledTime;
        int s = invert ? -sign : sign;
        step += s;
        rig.SnapRotate(s);
    }

    static bool KeyDown(KeyCode k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        switch (k)
        {
            case KeyCode.E: return kb.eKey.wasPressedThisFrame;
            case KeyCode.Q: return kb.qKey.wasPressedThisFrame;
            case KeyCode.R: return kb.rKey.wasPressedThisFrame;
            case KeyCode.LeftArrow: return kb.leftArrowKey.wasPressedThisFrame;
            case KeyCode.RightArrow: return kb.rightArrowKey.wasPressedThisFrame;
            case KeyCode.Z: return kb.zKey.wasPressedThisFrame;
            case KeyCode.X: return kb.xKey.wasPressedThisFrame;
            default: return false;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(k);
#else
        return false;
#endif
    }

    void OnGUI()
    {
        if (!showButtons)
        {
            uiRect = default;
            return;
        }

        // 左下角，和整塔旋转按钮同一个位置（两者不会同时开）
        uiRect = new Rect(12f, Screen.height - 58f, 300f, 46f);
        MVInputGate.SetUIArea(uiRect);

        GUILayout.BeginArea(uiRect, GUI.skin.box);
        GUILayout.BeginHorizontal();

        GUI.enabled = CanTurn(-1);
        if (GUILayout.Button("◀ 逆时针 90°", GUILayout.Width(120f), GUILayout.Height(30f))) TurnCCW();
        GUI.enabled = true;

        GUILayout.FlexibleSpace();
        GUILayout.Label($"{(step > 0 ? "+" : "")}{step * 90}°", GUILayout.Width(60f));
        GUILayout.FlexibleSpace();

        GUI.enabled = CanTurn(1);
        if (GUILayout.Button("顺时针 90° ▶", GUILayout.Width(120f), GUILayout.Height(30f))) TurnCW();
        GUI.enabled = true;

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}