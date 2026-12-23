using UnityEngine;

/// <summary>
/// 等距（正交）相机支架：固定俯角、只允许缩放和 90° 翻转。
/// 纪念碑谷的视错觉成立的前提是正交投影 + 相机角度恒定，所以这里不给自由旋转。
/// </summary>
[RequireComponent(typeof(Camera))]
public class IsometricCameraRig : MonoBehaviour
{
    [Header("视角")]
    [Tooltip("环绕中心，留空则看向世界原点")]
    public Transform pivot;
    [Range(10f, 60f)] public float pitch = 30f;
    public float yaw = 45f;
    public float distance = 30f;

    [Header("正交尺寸")]
    public float orthoSize = 11.5f;
    public float minSize = 7f;
    public float maxSize = 22f;
    public bool allowZoom = true;
    [Tooltip("滚轮每格改变多少正交尺寸")]
    public float zoomSpeed = 0.6f;

    Camera cam;
    float targetYaw;
    float targetSize;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        // 旧场景里存的是 0.02（滚一格只改 0.02，等于没反应），这里自动纠正
        if (zoomSpeed < 0.1f) zoomSpeed = 0.6f;
        targetYaw = yaw;
        targetSize = orthoSize;
        Apply();
    }

    void Update()
    {
        if (allowZoom)
        {
            float scroll = ReadScroll() * zoomSpeed;
            if (Mathf.Abs(scroll) > 0.0001f)
                targetSize = Mathf.Clamp(targetSize - scroll, minSize, maxSize);
        }

        yaw = Mathf.Lerp(yaw, targetYaw, 1f - Mathf.Exp(-8f * Time.deltaTime));
        orthoSize = Mathf.Lerp(orthoSize, targetSize, 1f - Mathf.Exp(-10f * Time.deltaTime));
        Apply();
    }

    /// <summary>机关触发：整机绕 Y 轴翻转 90°。dir = 1 顺时针，-1 逆时针。</summary>
    public void SnapRotate(int dir = 1) => targetYaw += 90f * dir;

    public void SetPivot(Transform t) => pivot = t;

    void Apply()
    {
        if (cam == null) cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;

        Vector3 p = pivot != null ? pivot.position : Vector3.zero;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(p - rot * Vector3.forward * distance, rot);
    }

    float ReadScroll()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return 0f;
        float v = mouse.scroll.ReadValue().y;
        // 新输入系统每格约 120，旧输入每格 1，这里统一换算成"格"
        return Mathf.Abs(v) > 10f ? v / 120f : v;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.mouseScrollDelta.y;
#else
        return 0f;
#endif
    }
}
