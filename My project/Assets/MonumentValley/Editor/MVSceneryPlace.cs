using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 重建 Scenery：
///   1) 整块地面 → 淡黄沙地（底色）
///   2) 一批压扁圆柱拼出不规则草地岛（黄绿）
///   3) 岛中一块不规则湖（6 个圆盘并集，不透明水）
///   4) 湖岸石头、湖心一块石头、石上斜插一把剑
///   5) 岸边树 / 灌木 / 水草 / 睡莲
///
/// 一切按屏幕坐标定位：屏幕是玩家唯一能看到的画面，
/// 世界坐标好看没用，投影到 Game 视图里才是最终效果。
/// </summary>
public static class MVSceneryPlace
{
    const string MenuRoot = "Monument Valley/";
    const string QuatDir = "Assets/MonumentValley/Prefabs/Quaternius";
    const string PrefabDir = "Assets/MonumentValley/Prefabs";
    const string MatDir = "Assets/MonumentValley/Materials";

    const float GroundY = -11.13f;
    const float DiscH = 0.40f;
    const float SafeTopScreen = 292f;     // 关卡几何的最低屏幕线，景物不许越过
    static float Top => GroundY + DiscH;  // 草盘顶 = -10.73

    // 湖心在屏幕上的位置（画面左中，草地里，避开右侧建筑）
    static readonly Vector2 LakeScreen = new Vector2(300f, 172f);

    // 湖的圆盘：x=相对 dx，y=相对 dz，z=半径（米）
    static readonly Vector3[] LakeCircles =
    {
        new Vector3( 0.00f,  0.00f, 3.00f),
        new Vector3( 2.05f,  1.10f, 2.35f),
        new Vector3(-2.10f, -1.05f, 2.15f),
        new Vector3( 0.90f, -2.35f, 1.80f),
        new Vector3(-1.60f,  2.25f, 1.70f),
        new Vector3( 2.85f, -1.45f, 1.55f),
    };

    [MenuItem(MenuRoot + "7. 重建地面与湖景（圆片草地 + 不规则湖 + 石上剑）", false, 17)]
    public static void Build()
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[MV] 没有主相机"); return; }

        var lvl = GameObject.Find("Lvl_01");
        var old = GameObject.Find("Scenery");
        if (old != null) Object.DestroyImmediate(old);

        MakeMats();       // 材质必须先建，否则后面 LoadAssetAtPath 拿到 null
        PaintGround();

        var root = new GameObject("Scenery");
        if (lvl != null) root.transform.SetParent(lvl.transform, false);

        var matGrass = LoadMat("03_黄绿_草地");
        var matSand = LoadMat("03_沙地_淡黄");
        var matWater = LoadMat("04_湖蓝_水面_满");

        Vector3 lakeC = FromScreen(LakeScreen.x, LakeScreen.y, GroundY, cam);
        lakeC.y = GroundY;

        var rnd = new System.Random(7717);

        // ---- 1. 湖底这一块大草盘（直径 16m，把湖整块托住）
        Disc(root, lakeC, 8.0f, matGrass, "湖心草盘");

        // ---- 2. 撒草盘：屏幕网格 + 抖动，湖面留空
        int made = 0;
        for (float sy = 14f; sy <= 340f; sy += 72f)
        {
            for (float sx = 16f; sx <= 1200f; sx += 104f)
            {
                float jx = (float)rnd.NextDouble() * 54f - 27f;
                float jy = (float)rnd.NextDouble() * 40f - 20f;
                Vector3 w = FromScreen(sx + jx, sy + jy, GroundY, cam);
                w.y = GroundY;

                if (Vector2.Distance(new Vector2(w.x, w.z), new Vector2(lakeC.x, lakeC.z)) < 5.2f)
                    continue;

                float r = 3.0f + (float)rnd.NextDouble() * 2.2f;
                Disc(root, w, r, matGrass, "草盘");
                made++;
            }
        }

        // ---- 3. 不规则湖：6 个圆盘并集
        var lake = new GameObject("湖");
        lake.transform.SetParent(root.transform, false);
        for (int i = 0; i < LakeCircles.Length; i++)
        {
            var v = LakeCircles[i];
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "水面_" + (i + 1);
            go.transform.SetParent(lake.transform, false);
            go.transform.position = new Vector3(
                lakeC.x + v.x,
                Top + 0.006f + i * 0.0015f,     // 每个圆差 1.5mm，避免共面闪烁
                lakeC.z + v.y);
            go.transform.localScale = new Vector3(v.z * 2f, 0.004f, v.z * 2f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = matWater;
            NoShadow(r);
        }

        // ---- 4. 岸边石头
        string[] bigRocks = { "Q_Rock_Medium_1", "Q_Rock_Medium_2", "Q_Rock_Medium_3" };
        for (int i = 0; i < 9; i++)
        {
            float ang = i / 9f * Mathf.PI * 2f + 0.25f;
            float edge = LakeEdge(ang) + 0.30f + (float)rnd.NextDouble() * 0.45f;
            var pos = new Vector3(lakeC.x + Mathf.Cos(ang) * edge, Top, lakeC.z + Mathf.Sin(ang) * edge);
            var go = Place(bigRocks[i % 3], root.transform, pos,
                (float)rnd.NextDouble() * 360f, 0.40f + (float)rnd.NextDouble() * 0.30f, QuatDir);
            if (go != null) go.name = "岸石_" + (i + 1);
        }

        // 岸边小石子
        for (int i = 0; i < 5; i++)
        {
            float ang = i / 5f * Mathf.PI * 2f + 1.15f;
            float edge = LakeEdge(ang) + 0.10f + (float)rnd.NextDouble() * 0.30f;
            var pos = new Vector3(lakeC.x + Mathf.Cos(ang) * edge, Top, lakeC.z + Mathf.Sin(ang) * edge);
            var go = Place("Q_Pebble_Round_" + (1 + i % 5), root.transform, pos,
                (float)rnd.NextDouble() * 360f, 0.5f + (float)rnd.NextDouble() * 0.25f, QuatDir);
            if (go != null) go.name = "岸边石子_" + (i + 1);
        }

        // ---- 5. 湖心石 + 剑
        var stone = Place("Q_Rock_Medium_1", root.transform,
            new Vector3(lakeC.x, Top - 0.10f, lakeC.z), 26f, 1.15f, QuatDir);
        if (stone != null)
        {
            stone.name = "湖心石";
            var mr = stone.GetComponentInChildren<Renderer>();
            float stoneTop = mr != null ? mr.bounds.max.y : Top + 1.2f;
            BuildSword(root.transform, new Vector3(lakeC.x, stoneTop - 0.10f, lakeC.z), 32f);
        }

        // ---- 6. 树 / 灌木 / 水草 / 睡莲（都贴着湖岸，屏幕内不会越过关卡线）
        var treePlan = new (string prefab, float ang, float r, float scale)[]
        {
            ("Q_TwistedTree_2", 128f, 7.2f, 0.85f),
            ("Q_CommonTree_2",   52f, 7.6f, 0.80f),
            ("Q_Pine_1",        205f, 7.4f, 0.80f),
            ("Q_DeadTree_2",    300f, 7.0f, 0.75f),
        };
        foreach (var t in treePlan)
        {
            float rad = t.ang * Mathf.Deg2Rad;
            var go = Place(t.prefab, root.transform,
                new Vector3(lakeC.x + Mathf.Cos(rad) * t.r, Top, lakeC.z + Mathf.Sin(rad) * t.r),
                t.ang, t.scale, QuatDir);
            if (go != null) { go.name = "树_" + t.prefab; FitTop(go, cam, SafeTopScreen); }
        }

        var bushPlan = new (string prefab, float ang, float r)[]
        {
            ("Q_Bush_Common", 20f, 4.4f), ("Q_Bush_Common_Flowers", 168f, 4.6f),
            ("Q_Bush_Common", 268f, 4.3f),
        };
        foreach (var b in bushPlan)
        {
            float rad = b.ang * Mathf.Deg2Rad;
            var go = Place(b.prefab, root.transform,
                new Vector3(lakeC.x + Mathf.Cos(rad) * b.r, Top, lakeC.z + Mathf.Sin(rad) * b.r),
                b.ang, 1.0f, QuatDir);
            if (go != null) go.name = "灌木";
        }

        var grassPlan = new (string prefab, float ang, float r)[]
        {
            ("Q_Grass_Common_Tall", 0f, 3.2f), ("Q_Grass_Wispy_Tall", 72f, 3.1f),
            ("Q_Grass_Common_Short", 144f, 3.3f), ("Q_Grass_Wispy_Short", 216f, 3.2f),
            ("Q_Grass_Common_Tall", 288f, 3.0f),
        };
        foreach (var g in grassPlan)
        {
            float rad = g.ang * Mathf.Deg2Rad;
            var go = Place(g.prefab, root.transform,
                new Vector3(lakeC.x + Mathf.Cos(rad) * g.r, Top, lakeC.z + Mathf.Sin(rad) * g.r),
                g.ang, 1.0f, QuatDir);
            if (go != null) go.name = "水边草";
        }

        for (int i = 0; i < 3; i++)
        {
            float ang = i * 120f + 30f;
            float rad = ang * Mathf.Deg2Rad;
            var go = Place("Lily_睡莲", root.transform,
                new Vector3(lakeC.x + Mathf.Cos(rad) * 1.3f, Top + 0.03f, lakeC.z + Mathf.Sin(rad) * 1.3f),
                ang, 1.0f, PrefabDir);
            if (go != null) go.name = "睡莲_" + (i + 1);
        }

        var scene = root.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[MV] 重建完成：草盘 {made + 1}、湖 6 圆、岸石 9、小石子 5、湖心石+剑、树 4、灌木 3、水草 5、睡莲 3。" +
              $"地面 [{Top - DiscH:F2}~{Top:F2}]，湖心世界 ({lakeC.x:F2},{lakeC.z:F2})，屏幕 ({LakeScreen.x},{LakeScreen.y})");
    }

    // ------------------------------------------------------------- 材质 / 地面

    static void MakeMats()
    {
        var grass = EnsureMat("03_黄绿_草地");
        grass.SetTexture("_BaseMap", Tex("Tex_草地"));
        grass.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
        grass.SetColor("_BaseColor", new Color(0.760f, 0.820f, 0.440f));
        grass.SetFloat("_Smoothness", 0.10f);
        grass.SetFloat("_Metallic", 0f);
        grass.SetFloat("_Surface", 0f);
        grass.SetFloat("_ZWrite", 1f);
        EditorUtility.SetDirty(grass);

        var sand = EnsureMat("03_沙地_淡黄");
        sand.SetTexture("_BaseMap", Tex("Tex_纸纹"));
        sand.SetTextureScale("_BaseMap", new Vector2(0.6f, 0.5f));
        sand.SetColor("_BaseColor", new Color(0.960f, 0.900f, 0.720f));
        sand.SetFloat("_Smoothness", 0.08f);
        sand.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(sand);

        var water = EnsureMat("04_湖蓝_水面_满");
        water.SetTexture("_BaseMap", Tex("Tex_水波"));
        water.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
        water.SetColor("_BaseColor", new Color(0.372f, 0.658f, 0.737f));
        water.SetFloat("_Smoothness", 0.25f);
        water.SetFloat("_Metallic", 0f);
        water.SetFloat("_Surface", 0f);   // 不透明，多个圆盘重叠不会叠色
        water.SetFloat("_ZWrite", 1f);
        EditorUtility.SetDirty(water);
    }

    static void PaintGround()
    {
        var g = GameObject.Find("地面");
        if (g == null) { Debug.LogWarning("[MV] 找不到 地面"); return; }
        var mr = g.GetComponent<MeshRenderer>();
        var mat = LoadMat("03_沙地_淡黄");
        if (mr != null && mat != null) { mr.sharedMaterial = mat; EditorUtility.SetDirty(mr); }
    }

    static Material EnsureMat(string name)
    {
        var path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                             Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static Material LoadMat(string name)
        => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

    static Texture2D Tex(string name)
        => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/MonumentValley/Textures/{name}.png");

    // ------------------------------------------------------------- 几何

    static void Disc(GameObject root, Vector3 centerXZ, float radius, Material mat, string name)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(centerXZ.x, GroundY + DiscH * 0.5f, centerXZ.z);
        go.transform.localScale = new Vector3(radius * 2f, DiscH * 0.5f, radius * 2f);
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        NoShadow(r);
    }

    /// <summary>沿角度走到 6 个圆形并集边界的距离。</summary>
    static float LakeEdge(float ang)
    {
        float ux = Mathf.Cos(ang), uz = Mathf.Sin(ang), best = 0f;
        foreach (var v in LakeCircles)
        {
            float proj = v.x * ux + v.y * uz;
            float perp2 = v.x * v.x + v.y * v.y - proj * proj;
            float rad2 = v.z * v.z;
            if (perp2 < rad2) best = Mathf.Max(best, proj + Mathf.Sqrt(rad2 - perp2));
        }
        return best;
    }

    // ------------------------------------------------------------- 剑

    static void BuildSword(Transform parent, Vector3 at, float yaw)
    {
        var root = new GameObject("湖心剑");
        root.transform.SetParent(parent, false);
        root.transform.position = at;
        root.transform.rotation = Quaternion.Euler(15f, yaw, 0f);   // 斜插进石头

        var blade = EnsureMat("01_米白_剑");
        blade.SetColor("_BaseColor", new Color(0.90f, 0.92f, 0.94f));
        blade.SetFloat("_Metallic", 0.30f);
        blade.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(blade);

        var gold = LoadMat("07_暖黄");
        var dark = LoadMat("06_深紫");

        Box(root.transform, "剑身", new Vector3(0f, 0.60f, 0f), new Vector3(0.095f, 1.10f, 0.034f), blade);
        Box(root.transform, "剑尖", new Vector3(0f, 0.01f, 0f), new Vector3(0.055f, 0.14f, 0.034f), blade);
        Box(root.transform, "护手", new Vector3(0f, 0.055f, 0f), new Vector3(0.42f, 0.055f, 0.075f), gold);
        Box(root.transform, "剑柄", new Vector3(0f, -0.115f, 0f), new Vector3(0.062f, 0.26f, 0.062f), dark);

        var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(tip.GetComponent<Collider>());
        tip.name = "柄尾";
        tip.transform.SetParent(root.transform, false);
        tip.transform.localPosition = new Vector3(0f, -0.26f, 0f);
        tip.transform.localScale = Vector3.one * 0.085f;
        var tr = tip.GetComponent<Renderer>();
        if (gold != null) tr.sharedMaterial = gold;
        NoShadow(tr);
    }

    static void Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        NoShadow(r);
    }

    // ------------------------------------------------------------- 摆放工具

    static GameObject Place(string prefabName, Transform parent, Vector3 worldPos,
                            float yaw, float scale, string dir)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{prefabName}.prefab");
        if (prefab == null) { Debug.LogWarning($"[MV] 找不到 {dir}/{prefabName}.prefab"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void NoShadow(Renderer r)
    {
        if (r == null) return;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    /// <summary>只处理"超出安全线"的情况：先缩，再沿相机 up 平移。不超线就不动。</summary>
    static void FitTop(GameObject go, Camera cam, float topTarget, float maxPx = 250f)
    {
        for (int i = 0; i < 6; i++)
        {
            float top, bot;
            ScreenV(go, cam, out top, out bot);
            float h = top - bot;
            if (h <= maxPx) break;
            go.transform.localScale *= maxPx / h * 0.97f;
        }

        float t2, b2;
        ScreenV(go, cam, out t2, out b2);
        float over = t2 - topTarget;
        if (over <= 0f) return;                       // 没超线 → 一点都别动

        float worldPerPx = 2f * cam.orthographicSize / cam.pixelHeight;
        go.transform.position -= cam.transform.up * over * worldPerPx;
    }

    static void ScreenV(GameObject go, Camera cam, out float top, out float bottom)
    {
        top = float.MinValue; bottom = float.MaxValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 sp = cam.WorldToScreenPoint(c);
                if (sp.y > top) top = sp.y;
                if (sp.y < bottom) bottom = sp.y;
            }
        }
    }

    /// <summary>屏幕坐标 + 指定高度的水平面 → 世界坐标（正交相机）。</summary>
    static Vector3 FromScreen(float sx, float sy, float worldY, Camera cam)
    {
        Vector3 f = cam.transform.forward, r = cam.transform.right, u = cam.transform.up;
        Vector3 p = cam.transform.position;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float nx = (sx - cam.pixelWidth * 0.5f) / cam.pixelWidth * 2f * halfW;
        float ny = (sy - cam.pixelHeight * 0.5f) / cam.pixelHeight * 2f * halfH;
        float d = (worldY - p.y - u.y * ny - r.y * nx) / f.y;
        return p + f * d + r * nx + u * ny;
    }
}
