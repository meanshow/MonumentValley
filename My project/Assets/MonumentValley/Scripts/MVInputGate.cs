using UnityEngine;

/// <summary>
/// 一次点击只能有一个消费者。
/// 点把手转机关时，这一下不应该同时被"走路"和"转整塔"吃掉，
/// 否则一次点击会触发两件事。
///
/// 另外它记录屏幕上一块"界面区域"（左下角的旋转按钮），
/// 落在那里面的点击一律不当成场景点击——否则按一下按钮，角色也会往那个方向走。
/// </summary>
public static class MVInputGate
{
    static bool blocked;
    static Rect uiArea;

    public static bool Blocked => blocked;

    public static void Block() => blocked = true;

    public static void Unblock() => blocked = false;

    /// <summary>界面区域，坐标按 IMGUI 习惯（y 从屏幕顶往下）。</summary>
    public static void SetUIArea(Rect rect) => uiArea = rect;

    /// <summary>传入 Input.mousePosition（y 从屏幕底往上），内部翻转后判断。</summary>
    public static bool InUI(Vector2 mousePosition)
    {
        if (uiArea.width <= 0f || uiArea.height <= 0f) return false;
        var p = new Vector2(mousePosition.x, Screen.height - mousePosition.y);
        return uiArea.Contains(p);
    }
}
