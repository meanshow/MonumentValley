using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 环境装饰生成器：4 张可平铺灰度纹理 + 草地/水面材质 + 6 种低多边形装饰件。
///
/// 纹理只负责"明暗起伏"，全部落在 0.88~1.0 这个很窄的灰度区间，
/// 乘到纯色上以后颜色不变、只多一点点材质感。这是保住纪念碑谷风格的关键：
/// 一旦让贴图带颜色或带明显花纹，画面就立刻变成"低模写实"，风格就散了。
/// </summary>
public static class MVSceneryForge
{
    const string MenuRoot = "Monument Valley/";
    const string TexDir = "Assets/MonumentValley/Textures";
    const string MatDir = "Assets/MonumentValley/Materials";
    const string PrefabDir = "Assets/MonumentValley/Prefabs";

    [MenuItem(MenuRoot + "5. 生成环境装饰（纹理 + 草地水材质 + 6 种草树石）", false, 15)]
    public static void BuildAll()
    {
        EnsureFolder(TexDir);
        EnsureFolder(PrefabDir);

        var paper = GenTexture("Tex_纸纹", 512, t => N(t) * 0.5f);
        var grass = GenTexture("Tex_草地", 512, t => Stripe(t, 24f, 40f, 0.55f));
        var water = GenTexture("Tex_水波", 512, t => Wave(t));
        var stone = GenTexture("Tex_石纹", 512, t => N(t * 0.35f) * 0.7f);

        var matGrass = MakeOpaque("03_薄荷_草地", new Color(0.5608f, 0.7647f, 0.6902f), grass, 0.12f);
        var matWater = MakeWater("04_湖蓝_水面", new Color(0.3725f, 0.6588f, 0.7373f), 0.62f, water, 0.9f);
        var matStone = MakeOpaque("01_米白_石", new Color(0.9529f, 0.9294f, 0.8902f), stone, 0.28f);
        var matPaper = MakeOpaque("01_米白_纸", new Color(0.9529f, 0.9294f, 0.8902f), paper, 0.2f);
        var matFlower = MakeOpaque("07_暖黄_花", new Color(0.9098f, 0.7647f, 0.4157f), paper, 0.2f);

        BuildGrass(matGrass);
        BuildTree(matGrass);
        BuildBush(matGrass);
        BuildRock(matStone);
        BuildReed(matGrass);
        BuildLily(matGrass, matFlower);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MV] 环境装饰已生成：4 张纹理、4 个材质、6 个装饰 Prefab（都在 Assets/MonumentValley 下）");
    }

    // ============================================================ 纹理

    const float TAU = Mathf.PI * 2f;

    /// <summary>可平铺的柔和斑块：全部用整数频率的正弦叠加，所以左右上下接得上。</summary>
    static float N(Vector2 t)
    {
        float u = t.x, v = t.y;
        return 0.5f + 0.5f * (
            0.45f * Mathf.Sin(TAU * (3f * u + 2f * v) + 1.7f) +
            0.28f * Mathf.Sin(TAU * (7f * u - 5f * v) + 0.9f) +
            0.18f * Mathf.Sin(TAU * (13f * u + 11f * v) + 2.4f) +
            0.09f * Mathf.Sin(TAU * (31f * u - 23f * v) + 0.3f));
    }

    /// <summary>斜向细条纹：草地的"草丝"感，很淡。</summary>
    static float Stripe(Vector2 t, float fu, float fv, float amount)
    {
        float s = 0.5f + 0.5f * Mathf.Sin(TAU * (fu * t.x + fv * t.y));
        float mix = Mathf.Lerp(0.5f, s, amount);
        return Mathf.Lerp(mix, N(t), 0.35f);
    }

    /// <summary>水面：低频横波 + 一点竖向调制。</summary>
    static float Wave(Vector2 t)
    {
        float a = Mathf.Sin(TAU * 3f * t.x + 1.1f * Mathf.Sin(TAU * 2f * t.y));
        float b = Mathf.Sin(TAU * 5f * t.y + 0.7f * Mathf.Sin(TAU * 3f * t.x));
        return 0.5f + 0.28f * a + 0.18f * b + 0.04f;
    }

    static Texture2D GenTexture(string name, int size, System.Func<Vector2, float> f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float v = f(new Vector2(x / (float)size, y / (float)size));
                // 压到 0.88~1.0：只做极轻的明暗，绝不改变颜色
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(0.88f, 1f, v) * 255f), 0, 255);
                px[y * size + x] = new Color32(g, g, g, 255);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        string rel = $"{TexDir}/{name}.png";
        File.WriteAllBytes(rel, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(rel);
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 512;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(rel);
    }

    // ============================================================ 材质

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Shader LitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    static Material MakeOpaque(string name, Color color, Texture2D tex, float smooth)
    {
        var m = LoadOrCreate(name, LitShader());
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = -1;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MakeWater(string name, Color color, float alpha, Texture2D tex, float smooth)
    {
        var m = LoadOrCreate(name, LitShader());
        var c = color; c.a = alpha;
        m.SetColor("_BaseColor", c);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Surface", 1f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ============================================================ 装饰件

    static GameObject NewRoot(string name)
    {
        var go = new GameObject(name);
        return go;
    }

    static void Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
    {
        var p = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(p.GetComponent<Collider>());   // 全部删碰撞，别挡 MVRotator 的射线
        p.transform.SetParent(parent.transform, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localEulerAngles = euler;
        var r = p.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;  // 假光照，不投影
        r.receiveShadows = false;
    }

    static void Save(GameObject root, string name)
    {
        string path = $"{PrefabDir}/{name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log($"[MV] 生成装饰件 {name}");
    }

    /// <summary>草簇：5 片扁草叶，高低错开。</summary>
    static void BuildGrass(Material mat)
    {
        var root = NewRoot("Grass_草簇");
        // 手写 5 片，位置/高度/倾角都错开才自然
        var data = new (float x, float z, float h, float tilt)[]
        {
            (-0.16f,  0.02f, 0.62f, 14f),
            ( 0.00f, -0.10f, 0.78f, -6f),
            ( 0.14f,  0.08f, 0.55f, 18f),
            ( 0.06f,  0.16f, 0.70f, -12f),
            (-0.08f, -0.14f, 0.48f, 8f),
        };
        foreach (var d in data)
            Part(root, PrimitiveType.Cube,
                 new Vector3(d.x, d.h * 0.5f, d.z),
                 new Vector3(0.05f, d.h, 0.02f),
                 new Vector3(d.tilt, 0f, d.tilt * 0.4f), mat);
        Save(root, "Grass_草簇");
    }

    /// <summary>小树：圆柱干 + 两层扁球冠。</summary>
    static void BuildTree(Material mat)
    {
        var root = NewRoot("Tree_小树");
        Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.20f, 0.5f, 0.20f), Vector3.zero, mat);
        Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.15f, 0f), new Vector3(1.00f, 0.70f, 1.00f), Vector3.zero, mat);
        Part(root, PrimitiveType.Sphere, new Vector3(0.12f, 1.48f, 0.04f), new Vector3(0.70f, 0.55f, 0.70f), new Vector3(0f, 24f, 0f), mat);
        Save(root, "Tree_小树");
    }

    /// <summary>灌木：三颗球叠在一起。</summary>
    static void BuildBush(Material mat)
    {
        var root = NewRoot("Bush_灌木");
        Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.26f, 0f), new Vector3(0.72f, 0.52f, 0.72f), Vector3.zero, mat);
        Part(root, PrimitiveType.Sphere, new Vector3(0.22f, 0.20f, 0.10f), new Vector3(0.50f, 0.40f, 0.50f), Vector3.zero, mat);
        Part(root, PrimitiveType.Sphere, new Vector3(-0.20f, 0.18f, -0.08f), new Vector3(0.46f, 0.36f, 0.46f), Vector3.zero, mat);
        Save(root, "Bush_灌木");
    }

    /// <summary>石头：三块压扁的方块，随机倾斜。</summary>
    static void BuildRock(Material mat)
    {
        var root = NewRoot("Rock_石头");
        Part(root, PrimitiveType.Cube, new Vector3(0f, 0.16f, 0f), new Vector3(1.00f, 0.34f, 0.80f), new Vector3(0f, 18f, 4f), mat);
        Part(root, PrimitiveType.Cube, new Vector3(0.30f, 0.30f, -0.14f), new Vector3(0.62f, 0.44f, 0.56f), new Vector3(6f, 42f, -8f), mat);
        Part(root, PrimitiveType.Cube, new Vector3(-0.30f, 0.24f, 0.16f), new Vector3(0.46f, 0.32f, 0.44f), new Vector3(-4f, 30f, 10f), mat);
        Save(root, "Rock_石头");
    }

    /// <summary>芦苇：四根细杆，顶端小球。</summary>
    static void BuildReed(Material mat)
    {
        var root = NewRoot("Reed_芦苇");
        var data = new (float x, float z, float h)[]
        {
            (-0.10f, 0.06f, 0.90f),
            ( 0.04f, -0.08f, 1.10f),
            ( 0.12f, 0.10f, 0.72f),
            (-0.02f, 0.14f, 0.60f),
        };
        foreach (var d in data)
        {
            Part(root, PrimitiveType.Cylinder, new Vector3(d.x, d.h * 0.5f, d.z),
                 new Vector3(0.035f, d.h * 0.5f, 0.035f), Vector3.zero, mat);
            Part(root, PrimitiveType.Sphere, new Vector3(d.x, d.h, d.z),
                 new Vector3(0.10f, 0.16f, 0.10f), Vector3.zero, mat);
        }
        Save(root, "Reed_芦苇");
    }

    /// <summary>睡莲：扁圆叶 + 中心花。</summary>
    static void BuildLily(Material leaf, Material flower)
    {
        var root = NewRoot("Lily_睡莲");
        Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.60f, 0.02f, 0.60f), Vector3.zero, leaf);
        Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.10f, 0f), new Vector3(0.16f, 0.12f, 0.16f), Vector3.zero, flower);
        Save(root, "Lily_睡莲");
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}

