using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一次性：为第二关做准备。
///   1. 把 Kenney Fantasy Town Kit 的 167 个 FBX 变成可直接拖的预制体（FT_ 前缀）
///   2. 把 Lvl_01 里的小人存成 MV_小人.prefab，以后任何场景都能直接拖进来
///   3. 新建 Assets/Scenes/Lvl_02.unity：相机、灯光、地面、起始平台、两个节点、小人
/// 触发：工程根出现 mv_lvl2.flag（也可以走菜单 Monument Valley/10）
/// </summary>
[InitializeOnLoad]
public static class MVLevel2Builder
{
    const string FlagPath = @"D:\unity_study\My project\mv_lvl2.flag";
    const string FbxDir = "Assets/MonumentValley/ThirdParty/KenneyFantasyTown/FBX";
    const string TexPath = "Assets/MonumentValley/ThirdParty/KenneyFantasyTown/Textures/FT_调色板.png";
    const string MatPath = "Assets/MonumentValley/Materials/FT_小镇.mat";
    const string PrefabDir = "Assets/MonumentValley/Prefabs/FantasyTown";
    const string DumpPath = @"D:\unity_study\_downloads\ft_bounds.txt";
    const string ScenePath = "Assets/Scenes/Lvl_02.unity";
    const string WalkerPrefabPath = "Assets/MonumentValley/Prefabs/MV/MV_小人.prefab";

    static MVLevel2Builder()
    {
        // 编辑器刚启动时正在导入 167 个 FBX，这时候碰 AssetDatabase 很危险，
        // 所以用轮询等到"没有在编译、也没有在导入"再动手
        EditorApplication.update += Tick;
    }

    static double nextCheck;

    static void Tick()
    {
        if (!File.Exists(FlagPath)) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 3.0;
        EditorApplication.update -= Tick;
        Run();
    }

    [MenuItem("Monument Valley/10. 生成小镇素材 + 新建第二关", false, 30)]
    static void MenuRun() => Run();

    static void Run()
    {
        try
        {
            EditorSceneManager.SaveOpenScenes();
            int n = ForgeTown();
            BuildWalkerPrefab();
            BuildScene();
            Debug.Log($"[MV] 第二关就绪：小镇预制体 {n} 个，场景 {ScenePath}");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[MV] 第二关生成失败：" + e);
        }
        finally
        {
            if (File.Exists(FlagPath)) File.Delete(FlagPath);
            Debug.Log("[MV] lvl2 done");
        }
    }

    // =================================================================
    //  1. 小镇预制体
    // =================================================================
    static int ForgeTown()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            ti.SaveAndReimport();
        }

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                               Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_ZWrite", 1f);
        EditorUtility.SetDirty(mat);

        EnsureFolder(PrefabDir);

        var files = Directory.GetFiles(FbxDir, "*.fbx");
        var sb = new StringBuilder();
        sb.AppendLine("name\tX\tY\tZ");

        int ok = 0;
        foreach (var full in files)
        {
            string assetPath = FbxDir + "/" + Path.GetFileName(full);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null) { Debug.LogWarning("[MV] 加载失败 " + assetPath); continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = Path.GetFileNameWithoutExtension(full);

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            var b = ComputeBounds(go);
            sb.AppendLine($"{go.name}\t{b.size.x:F2}\t{b.size.y:F2}\t{b.size.z:F2}");

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/FT_{go.name}.prefab");
            Object.DestroyImmediate(go);
            ok++;
        }

        File.WriteAllText(DumpPath, sb.ToString(), Encoding.UTF8);
        AssetDatabase.Refresh();
        Debug.Log($"[MV] 小镇预制体：{ok} 个 → {PrefabDir}");
        return ok;
    }

    // =================================================================
    //  2. 小人预制体
    // =================================================================
    static void BuildWalkerPrefab()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Lvl_01.unity", OpenSceneMode.Single);

        var w = GameObject.Find("Walker");
        if (w == null) throw new System.Exception("Lvl_01 里找不到 Walker");

        var copy = Object.Instantiate(w);
        copy.name = "MV_小人";
        copy.transform.SetParent(null, true);
        copy.transform.position = Vector3.zero;
        copy.transform.rotation = Quaternion.identity;

        // 第二关不该一开局就自动走
        var walker = copy.GetComponent<MVWalker>();
        if (walker != null) walker.autoTarget = null;

        EnsureFolder("Assets/MonumentValley/Prefabs/MV");
        PrefabUtility.SaveAsPrefabAsset(copy, WalkerPrefabPath);
        Object.DestroyImmediate(copy);
        Debug.Log("[MV] 小人预制体已存：" + WalkerPrefabPath);
    }

    // =================================================================
    //  3. 第二关场景
    // =================================================================
    static void BuildScene()
    {
        var scene01 = SceneManager.GetActiveScene();
        var camSrc = Camera.main;
        if (camSrc == null) throw new System.Exception("Lvl_01 里找不到 Main Camera");

        Light dirLight = null;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { dirLight = l; break; }

        // 先把相机和灯光连组件一起复制一份，换场景后再搬进去
        var camClone = Object.Instantiate(camSrc.gameObject);
        camClone.name = "Main Camera";
        GameObject lightClone = null;
        if (dirLight != null)
        {
            lightClone = Object.Instantiate(dirLight.gameObject);
            lightClone.name = "Directional Light";
        }

        // 新建场景（附加），搬完再关掉旧场景
        var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.MoveGameObjectToScene(camClone, sc);
        if (lightClone != null) SceneManager.MoveGameObjectToScene(lightClone, sc);

        var walkerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WalkerPrefabPath);
        GameObject walkerGo = null;
        if (walkerPrefab != null)
        {
            walkerGo = (GameObject)PrefabUtility.InstantiatePrefab(walkerPrefab);
            SceneManager.MoveGameObjectToScene(walkerGo, sc);
        }

        EditorSceneManager.CloseScene(scene01, true);
        SceneManager.SetActiveScene(sc);

        // ---------- 层级 ----------
        var root = new GameObject("Lvl_02");
        SceneManager.MoveGameObjectToScene(root, sc);
        var world = new GameObject("World");
        world.transform.SetParent(root.transform, false);

        var pivot = new GameObject("CamPivot");
        pivot.transform.SetParent(world.transform, false);
        pivot.transform.position = Vector3.zero;

        camClone.transform.SetParent(world.transform, true);
        var rig = camClone.GetComponent<IsometricCameraRig>();
        if (rig != null)
        {
            rig.pivot = pivot.transform;
            rig.pitch = 30f;
            rig.yaw = 45f;
            rig.distance = 30f;
            rig.orthoSize = 11.5f;
        }
        if (lightClone != null) lightClone.transform.SetParent(world.transform, true);

        // ---------- 材质 ----------
        var matSand = AssetDatabase.LoadAssetAtPath<Material>("Assets/MonumentValley/Materials/03_沙地_淡黄.mat");
        var matCream = AssetDatabase.LoadAssetAtPath<Material>("Assets/MonumentValley/Materials/01_米白.mat");

        // ---------- 地面（顶面 y=0）----------
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "地面";
        ground.transform.SetParent(world.transform, false);
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(160f, 1f, 100f);
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        if (matSand != null) ground.GetComponent<Renderer>().sharedMaterial = matSand;

        // ---------- 起始平台 ----------
        var plat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plat.name = "起始平台";
        plat.transform.SetParent(world.transform, false);
        plat.transform.position = new Vector3(0f, 1.2f, 0f);
        plat.transform.localScale = new Vector3(8f, 0.6f, 8f);
        Object.DestroyImmediate(plat.GetComponent<Collider>());
        if (matCream != null) plat.GetComponent<Renderer>().sharedMaterial = matCream;

        // 平台顶面 y = 1.5
        float top = 1.5f;
        var na = MakeNode(world.transform, "N_起点", new Vector3(-2f, top, 0f));
        var nb = MakeNode(world.transform, "N_终点", new Vector3(2f, top, 0f));
        na.next.Add(nb);
        nb.next.Add(na);

        // ---------- 小人 ----------
        if (walkerGo != null)
        {
            walkerGo.name = "Walker";
            walkerGo.transform.SetParent(root.transform, true);
            walkerGo.transform.position = na.transform.position;
        }

        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc, ScenePath);

        // 塞进 Build Settings，方便以后直接打包第二关
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(x => x.path == ScenePath))
        {
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        Debug.Log("[MV] 已新建 " + ScenePath);
    }

    static MVNode MakeNode(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        return go.AddComponent<MVNode>();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Bounds ComputeBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}