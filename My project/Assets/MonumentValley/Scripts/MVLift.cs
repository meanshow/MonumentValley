using UnityEngine;

/// <summary>
/// 升降机关：让一个物体沿本地某个轴在几档停靠点之间移动。
///
/// 能成立的全部原因是"节点挂在移动件下面"：MVNode 跑了，接缝（MVSeam）
/// 每帧重新量屏幕像素，平台一升到位的瞬间路自动就通了，降下去又自动断开。
/// 不需要任何额外的开关逻辑。
/// </summary>
[DisallowMultipleComponent]
public class MVLift : MonoBehaviour
{
    [Header("行程")]
    [Tooltip("移动方向，按本地方向算。父物体转过 90° 也不影响")]
    public Vector3 axis = Vector3.up;

    [Tooltip("第一档到最后一档的总距离（米）")]
    public float travel = 4f;

    [Tooltip("停靠档数，2 = 只有底部和顶部")]
    public int steps = 2;

    [Tooltip("走一档用多少秒")]
    public float duration = 1.2f;

    [Header("触发")]
    [Tooltip("角色踏上本升降台的节点，自动升一档")]
    public bool rideToMove = true;

    [Tooltip("角色离开后等多少秒自动降一档；填 0 表示不自动降")]
    public float returnDelay = 1.5f;

    Vector3 home;
    int index;
    int fromIndex;
    int targetIndex;
    float t = 1f;

    MVWalker walker;
    MVNode riddenLast;
    float emptyTimer;

    public bool IsMoving => t < 1f;
    public int CurrentIndex => index;

    void Awake()
    {
        home = transform.localPosition;
        fromIndex = targetIndex = 0;
        index = 0;
    }

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        walker = Object.FindFirstObjectByType<MVWalker>();
#else
        walker = Object.FindObjectOfType<MVWalker>();
#endif
    }

    /// <summary>第 i 档的本地位置</summary>
    Vector3 PosAt(int i)
    {
        float k = steps <= 1 ? 0f : (float)i / (steps - 1);
        return home + axis.normalized * travel * k;
    }

    public void StepBy(int dir) => StepTo(index + dir);

    public void StepTo(int i)
    {
        if (IsMoving) return;
        i = Mathf.Clamp(i, 0, Mathf.Max(0, steps - 1));
        if (i == index) return;
        fromIndex = index;
        targetIndex = i;
        t = 0f;
    }

    void Update()
    {
        // 位移：用 smoothstep 做缓起缓停，比线性好看得多
        if (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.02f, duration));
            float e = t * t * (3f - 2f * t);
            transform.localPosition = Vector3.Lerp(PosAt(fromIndex), PosAt(targetIndex), e);
            if (t >= 1f) index = targetIndex;
        }

        // 键盘永远按"屏幕上看着的上/下"来，不按 index 加减来。
        // axis 填 (0,-1,0) 时 index+1 其实是往下，这里翻一下，否则 T/G 的方向是反的。
        int upDir = axis.y < 0f ? -1 : 1;
        if (KeyDown(Key.Rise)) StepTo(index + upDir);
        if (KeyDown(Key.Fall)) StepTo(index - upDir);

        HandleRide();
    }

    /// <summary>角色踩上来就升，走开后回到原位</summary>
    void HandleRide()
    {
        if (walker == null) return;

        MVNode n = walker.Current;
        bool onMe = n != null && n.transform.IsChildOf(transform);

        if (onMe)
        {
            emptyTimer = 0f;
            // 只在"刚踏上来的那一下"推一档，否则站着不动会被一直往上送
            if (rideToMove && n != riddenLast && !IsMoving && index < steps - 1)
            {
                Debug.Log($"[MV] 站上 {name}，升到第 {index + 2} 档");
                StepTo(index + 1);
            }
            riddenLast = n;
        }
        else
        {
            riddenLast = null;
            if (returnDelay > 0f && index > 0 && !IsMoving)
            {
                emptyTimer += Time.deltaTime;
                if (emptyTimer >= returnDelay)
                {
                    emptyTimer = 0f;
                    StepTo(index - 1);
                }
            }
        }
    }

    enum Key { Rise, Fall }

    static bool KeyDown(Key k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        return k == Key.Rise ? kb.tKey.wasPressedThisFrame : kb.gKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return k == Key.Rise ? Input.GetKeyDown(KeyCode.T) : Input.GetKeyDown(KeyCode.G);
#else
        return false;
#endif
    }
}
