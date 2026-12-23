using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 沿相机视线方向把可视模型朝相机推近若干米。
///
/// 原理：正交投影下，沿视线方向的位移在屏幕上的投影为零——
/// 所以这样推不会让角色偏离原来的位置，一毫米都不会。
/// 但深度值变了，角色因此不会被"共面的接缝几何"切掉半个身子。
///
/// 纪念碑谷里角色永远可见，靠的就是这种分层渲染的思路。
/// </summary>
[DefaultExecutionOrder(100)]
public class MVDepthBias : MonoBehaviour
{
    [Tooltip("要偏移的渲染物体（通常是一个子物体）")]
    public Transform visual;

    [Tooltip("朝相机方向推近的米数。要大于场景里最深的接缝偏移量，角色才会始终在最前")]
    public float bias = 12f;

    [Tooltip("视觉模型相对逻辑位置的局部偏移，用来把模型落到地面上")]
    public Vector3 localOffset = new Vector3(0f, -0.15f, 0f);

    [Tooltip("关掉可视体的投影与受影。影子是按真实三维坐标投的，会直接出卖视错觉")]
    public bool killShadows = true;

    [Header("走路起伏")]
    [Tooltip("移动时上下起伏的幅度（米）。纯平移会被眼睛读成滑行/漂浮，加一点起伏就像在走路了")]
    public float bobAmplitude = 0.06f;
    public float bobSpeed = 13f;

    bool prepared;
    Vector3 lastPos;
    float moving;

    /// <summary>
    /// 影子是"按真实三维位置"算出来的，而可视体被推到了相机前 12 米，
    /// 于是影子会落在离角色很远的地方——一句话就把把戏拆穿了。
    /// 所以这类角色一律不参与阴影计算，由材质和色块去交代体块。
    /// </summary>
    void Prepare()
    {
        if (prepared || visual == null) return;
        prepared = true;
        if (!killShadows) return;

        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    void LateUpdate()
    {
        Prepare();
        if (visual == null) return;
        var cam = Camera.main;
        if (cam == null) return;

        // 平滑判断"在不在动"，用来给走路加一点上下起伏。
        // 没有起伏的匀速平移，眼睛会读成"滑过去"，而不是"走过去"。
        float d = (transform.position - lastPos).magnitude;
        lastPos = transform.position;
        moving = Mathf.MoveTowards(moving, d > 0.0004f ? 1f : 0f, Time.deltaTime * 8f);

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude * moving;

        visual.position = transform.TransformPoint(localOffset)
                          + Vector3.up * bob
                          - cam.transform.forward * bias;
    }
}
