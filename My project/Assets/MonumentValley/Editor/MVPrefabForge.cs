using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 用纯方块拼出几种可复用的建筑构件，存成 Prefab。
///
/// 为什么全用 Cube 拼、不用 ProBuilder 的 Arch/Stair：
///   1. 和现有关卡风格一致 —— 现在的板子全是 Cube，混进曲面会不统一
///   2. Cube 拼出来的东西每块边长可控，视觉上"硬边"，正是纪念碑谷的观感
///   3. ProBuilder 形状自带 MeshCollider，会挡住 MVRotator 的把手点击射线
///      （HitHandle 用 Physics.Raycast 找"第一个命中的是不是把手"），
///       所以这里所有方块都主动删掉 Collider
///
/// 参数都在下面几个 const 里，想改尺寸就改它们再点一次菜单。
/// </summary>
[InitializeOnLoad]
static class MVPrefabForge
{
    const string FlagName = "mv_prefabs.flag";
    const string PrefabDir = "Assets/MonumentValley/Prefabs";
    const string MatDir = "Assets/MonumentValley/Materials";
    // 注意：MenuItem 的路径里 "/" 是子菜单分隔符，标签里不能再出现斜杠，
    // 否则"楼梯/拱桥/柱子/栏杆"会被拆成四层子菜单。这里用顿号。
    const string MenuPath = "Monument Valley/4. 生成全部构件 Prefab（14 种）";

    // ---- 构件参数（和现有关卡同一个尺度：板厚 1，宽 4）----
    const int StairSteps = 8;
    const float StairRise = 0.5f;    // 每级高
    const float StairTread = 0.8f;   // 每级进深
    const float Width = 4f;          // 走道宽，和板子一致

    const int SpiralSteps = 12;
    const float SpiralTotal = 270f;  // 总共转多少度
    const float SpiralR1 = 1.0f;     // 内半径（中柱）
    const float SpiralR2 = 3.4f;     // 外半径

    const int ArchBlocks = 9;
    const float ArchRadius = 4f;     // 拱的半径 = 跨度的一半
    const float ArchThick = 1f;

    // ---- 第二批：门、塔、坡、台、廊、墙、池 ----
    const float GateOpening = 4f;    // 门洞宽
    const float GatePierH = 5f;      // 柱高（拱脚高度）
    const float GatePierW = 1.2f;
    const float GateDepth = 2f;

    const float TurretR = 1.6f;      // 塔半径
    const float TurretH = 6f;        // 塔身高

    const float RampRun = 4f;        // 斜坡水平投影长度
    const float RampRise = 2f;       // 斜坡抬升高度

    const float PlatSize = 4f;       // 平台边长
    const float PlatThick = 0.4f;

    const int ArcadeBays = 3;        // 连拱廊几跨
    const float ArcadeBay = 3f;      // 每跨宽度

    const float WallW = 4f;
    const float WallH = 6f;
    const float WallT = 0.8f;

    // ---- 城墙 ----
    const float CityLen = 12f;       // 一段墙多长（可首尾相接）
    const float CityH = 5f;
    const float CityT = 1.2f;        // 墙厚
    const float MerlonEvery = 2f;    // 垛口间距

    // ---- 半拱（90° 弧臂，吊机造型）----
    const float HalfArcR = 4f;       // 弧半径 = 臂高 = 臂伸出的长度
    const int HalfArcBlocks = 6;     // 弧上分几块
    const float HalfArcThick = 0.8f; // 弧条厚度
    const float HalfArcDepth = 2f;   // 弧条深度（Z 方向）

    static MVPrefabForge()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying) return;

        var flag = Path.Combine(Path.GetDirectoryName(Application.dataPath), FlagName);
        if (!File.Exists(flag))
        {
            EditorApplication.update -= Tick;
            return;
        }

        Build();
        File.Delete(flag);
    }

    [MenuItem(MenuPath, false, 20)]
    static void Build()
    {
        EnsureFolder();

        Save(MakeStraightStairs(), "Stair_直梯");
        Save(MakeSpiralStairs(), "Stair_旋梯");
        Save(MakeArch(), "Bridge_拱桥");
        Save(MakePost(), "Post_栏杆柱");
        Save(MakeRailing(), "Rail_栏杆");

        Save(MakeGate(), "Arch_拱门");
        Save(MakeTurret(), "Turret_塔楼");
        Save(MakeRamp(), "Ramp_斜坡");
        Save(MakePlatform(), "Platform_平台");
        Save(MakeArcade(), "Arcade_连拱廊");
        Save(MakeWall(), "Wall_开窗墙");
        Save(MakePool(), "Pool_水池");
        Save(MakeCityWall(), "Wall_城墙");
        Save(MakeHalfArch(), "Arc_半拱吊臂");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MV] 14 个构件 Prefab 已生成到 {PrefabDir}：" +
                  "直梯 / 旋梯 / 拱桥 / 栏杆柱 / 栏杆 / 拱门 / 塔楼 / 斜坡 / 平台 / 连拱廊 / 开窗墙 / 水池 / 城墙 / 半拱吊臂");
    }

    // =================================================================
    //  直梯：每级从地面堆到该级高度，形成实心三角体量
    // =================================================================
    static GameObject MakeStraightStairs()
    {
        var root = new GameObject("Stair_直梯");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        for (int i = 0; i < StairSteps; i++)
        {
            float h = (i + 1) * StairRise;
            Box(root.transform, $"Step_{i + 1}",
                new Vector3(i * StairTread + StairTread * 0.5f, h * 0.5f, 0f),
                new Vector3(StairTread, h, Width),
                i % 2 == 0 ? body : body);
        }

        // 侧面压条：一条细长条，交代体块边缘，和关卡里的 Trim 同一种做法
        float run = StairSteps * StairTread;
        float top = StairSteps * StairRise;
        for (int s = -1; s <= 1; s += 2)
        {
            Box(root.transform, "Trim",
                new Vector3(run * 0.5f, top * 0.5f - 0.1f, s * (Width * 0.5f + 0.1f)),
                new Vector3(run, 0.2f, 0.2f),
                trim);
        }

        return root;
    }

    // =================================================================
    //  旋梯：一块块薄板绕中柱排开，中间一根圆柱
    // =================================================================
    static GameObject MakeSpiralStairs()
    {
        var root = new GameObject("Stair_旋梯");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        float mid = (SpiralR1 + SpiralR2) * 0.5f;
        float len = SpiralR2 - SpiralR1;
        float stepDeg = SpiralTotal / SpiralSteps;

        for (int i = 0; i < SpiralSteps; i++)
        {
            float a = i * stepDeg * Mathf.Deg2Rad;
            var pos = new Vector3(Mathf.Cos(a) * mid, i * StairRise + StairRise * 0.5f, Mathf.Sin(a) * mid);

            var t = Box(root.transform, $"Step_{i + 1}", pos,
                new Vector3(len, StairRise, Width * 0.5f), body);
            t.localRotation = Quaternion.Euler(0f, -i * stepDeg, 0f);
        }

        // 中柱
        var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        col.name = "Core";
        Object.DestroyImmediate(col.GetComponent<Collider>());
        col.transform.SetParent(root.transform, false);
        float totalH = SpiralSteps * StairRise;
        col.transform.localPosition = new Vector3(0f, totalH * 0.5f - 0.5f, 0f);
        col.transform.localScale = new Vector3(SpiralR1 * 2f * 0.5f, totalH * 0.5f, SpiralR1 * 2f * 0.5f);
        col.GetComponent<MeshRenderer>().sharedMaterial = trim;

        return root;
    }

    // =================================================================
    //  拱桥：N 块方块沿半圆切线排开，两端落在 y = 0
    // =================================================================
    static GameObject MakeArch()
    {
        var root = new GameObject("Bridge_拱桥");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        float arcLen = Mathf.PI * ArchRadius / ArchBlocks * 1.02f;   // 多 2% 让相邻块互相咬住

        for (int i = 0; i < ArchBlocks; i++)
        {
            float deg = 180f * (i + 0.5f) / ArchBlocks;
            float a = deg * Mathf.Deg2Rad;
            var pos = new Vector3(Mathf.Cos(a) * ArchRadius, Mathf.Sin(a) * ArchRadius, 0f);

            var t = Box(root.transform, $"Block_{i + 1}", pos,
                new Vector3(arcLen, ArchThick, Width), body);
            t.localRotation = Quaternion.Euler(0f, 0f, deg - 90f);
        }

        // 两端落脚
        for (int s = -1; s <= 1; s += 2)
        {
            Box(root.transform, "Foot",
                new Vector3(s * ArchRadius, -0.5f, 0f),
                new Vector3(2f, 1f, Width), trim);
        }

        return root;
    }

    // =================================================================
    //  栏杆柱：底座 + 柱身 + 柱头，4 米高
    // =================================================================
    static GameObject MakePost()
    {
        var root = new GameObject("Post_栏杆柱");
        var shaft = Mat("06_深紫");
        var cap = Mat("07_暖黄");

        Box(root.transform, "Base", new Vector3(0f, 0.15f, 0f), new Vector3(1.2f, 0.3f, 1.2f), cap);
        Box(root.transform, "Shaft", new Vector3(0f, 2.0f, 0f), new Vector3(0.7f, 3.4f, 0.7f), shaft);
        Box(root.transform, "Cap", new Vector3(0f, 3.85f, 0f), new Vector3(1.0f, 0.3f, 1.0f), cap);

        return root;
    }

    // =================================================================
    //  栏杆：8 米长，5 根小柱 + 一道横杆
    // =================================================================
    static GameObject MakeRailing()
    {
        var root = new GameObject("Rail_栏杆");
        var body = Mat("02_雾粉");
        float length = 8f;
        int count = 5;

        for (int i = 0; i < count; i++)
        {
            Box(root.transform, "Post",
                new Vector3(length * i / (count - 1), 0.8f, 0f),
                new Vector3(0.35f, 1.6f, 0.35f), body);
        }

        Box(root.transform, "TopRail", new Vector3(length * 0.5f, 1.65f, 0f),
            new Vector3(length, 0.2f, 0.3f), body);

        return root;
    }

    // =================================================================
    //  拱门：两根立柱 + 半圆拱 + 压顶，中间留 4×5 的门洞
    // =================================================================
    static GameObject MakeGate()
    {
        var root = new GameObject("Arch_拱门");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        float pierX = GateOpening * 0.5f + GatePierW * 0.5f;
        for (int s = -1; s <= 1; s += 2)
            Box(root.transform, "Pier", new Vector3(s * pierX, GatePierH * 0.5f, 0f),
                new Vector3(GatePierW, GatePierH, GateDepth), body);

        // 半圆拱：半径 = 门洞一半，圆心落在柱顶
        float r = GateOpening * 0.5f;
        int blocks = 5;
        float arcLen = Mathf.PI * r / blocks * 1.06f;   // 多 6% 让块之间咬住
        for (int i = 0; i < blocks; i++)
        {
            float deg = 180f * (i + 0.5f) / blocks;
            float a = deg * Mathf.Deg2Rad;
            var t = Box(root.transform, $"Arch_{i + 1}",
                new Vector3(Mathf.Cos(a) * r, GatePierH + Mathf.Sin(a) * r, 0f),
                new Vector3(arcLen, 0.8f, GateDepth), body);
            t.localRotation = Quaternion.Euler(0f, 0f, deg - 90f);
        }

        // 拱顶压梁，把两侧柱子在视觉上连起来
        Box(root.transform, "Lintel",
            new Vector3(0f, GatePierH + r + 0.5f, 0f),
            new Vector3(GateOpening + GatePierW * 2f, 1f, GateDepth), trim);

        return root;
    }

    // =================================================================
    //  塔楼：圆柱塔身 + 底座 + 顶部一圈雉堞
    // =================================================================
    static GameObject MakeTurret()
    {
        var root = new GameObject("Turret_塔楼");
        var body = Mat("01_米白");
        var trim = Mat("07_暖黄");

        Cyl(root.transform, "Base", new Vector3(0f, 0.15f, 0f),
            new Vector3(TurretR * 2f + 0.6f, 0.15f, TurretR * 2f + 0.6f), trim);
        Cyl(root.transform, "Body", new Vector3(0f, 0.3f + TurretH * 0.5f, 0f),
            new Vector3(TurretR * 2f, TurretH * 0.5f, TurretR * 2f), body);

        int n = 8;
        for (int i = 0; i < n; i++)
        {
            float deg = (360f / n) * i;
            float a = deg * Mathf.Deg2Rad;
            var t = Box(root.transform, "Merlon",
                new Vector3(Mathf.Cos(a) * TurretR, 0.3f + TurretH + 0.35f, Mathf.Sin(a) * TurretR),
                new Vector3(0.5f, 0.7f, 0.5f), body);
            t.localRotation = Quaternion.Euler(0f, -deg, 0f);
        }

        return root;
    }

    // =================================================================
    //  斜坡：一块斜板 + 上下两个平整落点
    // =================================================================
    static GameObject MakeRamp()
    {
        var root = new GameObject("Ramp_斜坡");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        float len = Mathf.Sqrt(RampRun * RampRun + RampRise * RampRise);
        float ang = Mathf.Atan2(RampRise, RampRun) * Mathf.Rad2Deg;

        var t = Box(root.transform, "Slope",
            new Vector3(RampRun * 0.5f, RampRise * 0.5f - 0.4f, 0f),
            new Vector3(len, 0.8f, Width), body);
        t.localRotation = Quaternion.Euler(0f, 0f, ang);

        Box(root.transform, "FootBottom", new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(1f, 1f, Width), trim);
        Box(root.transform, "FootTop", new Vector3(RampRun + 1f, RampRise - 0.5f, 0f),
            new Vector3(2f, 1f, Width), trim);

        return root;
    }

    // =================================================================
    //  平台：4×4 薄板 + 三面矮墙（台面正好在 y = 0）
    // =================================================================
    static GameObject MakePlatform()
    {
        var root = new GameObject("Platform_平台");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");
        float half = PlatSize * 0.5f;

        Box(root.transform, "Slab", new Vector3(0f, -PlatThick * 0.5f, 0f),
            new Vector3(PlatSize, PlatThick, PlatSize), body);

        Box(root.transform, "Parapet", new Vector3(0f, 0.4f, half - 0.15f),
            new Vector3(PlatSize, 0.8f, 0.3f), trim);
        for (int s = -1; s <= 1; s += 2)
            Box(root.transform, "Parapet", new Vector3(s * (half - 0.15f), 0.4f, 0f),
                new Vector3(0.3f, 0.8f, PlatSize), trim);

        return root;
    }

    // =================================================================
    //  连拱廊：N 跨柱 + 半圆拱，当长廊或桥用
    // =================================================================
    static GameObject MakeArcade()
    {
        var root = new GameObject("Arcade_连拱廊");
        var body = Mat("01_米白");
        float pierW = 0.8f, pierH = 4f, depth = 2f;
        float r = (ArcadeBay - pierW) * 0.5f;

        for (int i = 0; i <= ArcadeBays; i++)
            Box(root.transform, "Pier", new Vector3(i * ArcadeBay, pierH * 0.5f, 0f),
                new Vector3(pierW, pierH, depth), body);

        int blocks = 5;
        float arcLen = Mathf.PI * r / blocks * 1.08f;
        for (int b = 0; b < ArcadeBays; b++)
        {
            float cx = b * ArcadeBay + ArcadeBay * 0.5f;
            for (int i = 0; i < blocks; i++)
            {
                float deg = 180f * (i + 0.5f) / blocks;
                float a = deg * Mathf.Deg2Rad;
                var t = Box(root.transform, "Arch",
                    new Vector3(cx + Mathf.Cos(a) * r, pierH + Mathf.Sin(a) * r, 0f),
                    new Vector3(arcLen, 0.6f, depth), body);
                t.localRotation = Quaternion.Euler(0f, 0f, deg - 90f);
            }
        }

        return root;
    }

    // =================================================================
    //  开窗墙：4×6 的墙，中间开一块 1.6×2 的方窗（4 块拼出洞）
    // =================================================================
    static GameObject MakeWall()
    {
        var root = new GameObject("Wall_开窗墙");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");

        float openW = 1.6f, openH = 2f, openY0 = 2f;
        float sideW = (WallW - openW) * 0.5f;

        Box(root.transform, "Bottom", new Vector3(0f, openY0 * 0.5f, 0f),
            new Vector3(WallW, openY0, WallT), body);
        Box(root.transform, "Top",
            new Vector3(0f, (openY0 + openH + WallH) * 0.5f, 0f),
            new Vector3(WallW, WallH - openY0 - openH, WallT), body);
        for (int s = -1; s <= 1; s += 2)
            Box(root.transform, "Side",
                new Vector3(s * (openW * 0.5f + sideW * 0.5f), openY0 + openH * 0.5f, 0f),
                new Vector3(sideW, openH, WallT), body);

        // 窗台压条，交代洞口的边缘
        Box(root.transform, "Sill", new Vector3(0f, openY0 - 0.1f, 0f),
            new Vector3(openW + 0.4f, 0.2f, WallT + 0.3f), trim);

        return root;
    }

    // =================================================================
    //  水池：一圈 0.6 米高的边框 + 里面一块水面
    // =================================================================
    static GameObject MakePool()
    {
        var root = new GameObject("Pool_水池");
        var body = Mat("01_米白");
        var water = Mat("04_湖蓝");

        float size = 4f, rim = 0.5f, hgt = 0.6f;
        float half = size * 0.5f;

        for (int s = -1; s <= 1; s += 2)
        {
            Box(root.transform, "Rim", new Vector3(0f, hgt * 0.5f, s * (half - rim * 0.5f)),
                new Vector3(size, hgt, rim), body);
            Box(root.transform, "Rim", new Vector3(s * (half - rim * 0.5f), hgt * 0.5f, 0f),
                new Vector3(rim, hgt, size - rim * 2f), body);
        }

        Box(root.transform, "Water", new Vector3(0f, hgt * 0.7f, 0f),
            new Vector3(size - rim * 2f, 0.1f, size - rim * 2f), water);

        return root;
    }

    // =================================================================
    //  城墙：一段直墙 + 底部压条 + 顶部压顶 + 一排垛口
    //  原点在墙底中心，墙沿 +X 方向延伸，厚度在 Z 上，可以直接首尾相接拼长
    // =================================================================
    static GameObject MakeCityWall()
    {
        var root = new GameObject("Wall_城墙");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");
        var cap = Mat("07_暖黄");

        // 墙身
        Box(root.transform, "Body", new Vector3(CityLen * 0.5f, CityH * 0.5f, 0f),
            new Vector3(CityLen, CityH, CityT), body);

        // 墙根压条：稍微比墙身粗一圈，交代"这堵墙是立在地上的"
        Box(root.transform, "Foot", new Vector3(CityLen * 0.5f, 0.2f, 0f),
            new Vector3(CityLen + 0.3f, 0.4f, CityT + 0.35f), trim);

        // 顶部压顶：垛口坐在它上面
        Box(root.transform, "Cap", new Vector3(CityLen * 0.5f, CityH + 0.15f, 0f),
            new Vector3(CityLen + 0.2f, 0.3f, CityT + 0.25f), cap);

        // 垛口：等距排列，居中在外侧
        int merlons = Mathf.FloorToInt(CityLen / MerlonEvery);
        float start = (CityLen - (merlons - 1) * MerlonEvery) * 0.5f;
        for (int i = 0; i < merlons; i++)
        {
            Box(root.transform, "Merlon",
                new Vector3(start + i * MerlonEvery, CityH + 0.3f + 0.4f, 0f),
                new Vector3(MerlonEvery * 0.6f, 0.8f, CityT * 0.85f), body);
        }

        return root;
    }

    // =================================================================
    //  半拱吊臂：把拱门切一半（90° 弧），从地面竖着起来再弯成水平——
    //  弧的起点切线是竖直、终点切线是水平，所以下面不用接柱子也不会显得断。
    //  圆心在 (R, 0)，弧从 (0,0) 走到 (R,R)；原点在弧底地面
    // =================================================================
    static GameObject MakeHalfArch()
    {
        var root = new GameObject("Arc_半拱吊臂");
        var body = Mat("01_米白");
        var trim = Mat("06_深紫");
        var cap = Mat("07_暖黄");

        float R = HalfArcR;
        float arcLen = Mathf.PI * 0.5f * R / HalfArcBlocks * 1.06f;

        for (int i = 0; i < HalfArcBlocks; i++)
        {
            float deg = 90f * (i + 0.5f) / HalfArcBlocks;
            float a = deg * Mathf.Deg2Rad;
            // 圆心 (R,0)，点 = 圆心 + R*(-cos, sin)
            var pos = new Vector3(R - Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f);
            var t = Box(root.transform, $"Arc_{i + 1}", pos,
                new Vector3(arcLen, HalfArcThick, HalfArcDepth), body);
            // 切线角 = 90° - deg：起点竖直、终点水平
            t.localRotation = Quaternion.Euler(0f, 0f, 90f - deg);
        }

        // 弧脚基座
        Box(root.transform, "Pedestal", new Vector3(-0.35f, 0.45f, 0f),
            new Vector3(1.5f, 0.9f, HalfArcDepth + 0.6f), trim);

        // 顶端水平挑梁
        Box(root.transform, "Tip", new Vector3(R + 0.7f, R, 0f),
            new Vector3(1.4f, 0.6f, HalfArcDepth * 0.8f), cap);

        // 吊索 + 吊物
        Box(root.transform, "Rope", new Vector3(R + 1.2f, R - 1.3f, 0f),
            new Vector3(0.15f, 2.6f, 0.15f), trim);
        Box(root.transform, "Load", new Vector3(R + 1.2f, R - 2.85f, 0f),
            new Vector3(0.7f, 0.5f, 0.7f), body);

        return root;
    }

    // =================================================================

    static Transform Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;   // 圆柱原始高度 2、直径 1，所以 y 填"高度的一半"
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());   // 见文件头的说明：Collider 会抢把手点击
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Material Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
        if (m == null) Debug.LogWarning($"[MV] 找不到材质 {name}，这个构件会显示成默认灰");
        return m;
    }

    static void Save(GameObject root, string prefabName)
    {
        string path = $"{PrefabDir}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);   // 临时物体一定要删，别污染当前场景
        Debug.Log($"[MV] {path}");
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(PrefabDir))
        {
            string parent = Path.GetDirectoryName(PrefabDir).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, "Prefabs");
        }
    }
}
