using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public class SetupBanknoteBundle
{
    private const string MeshPath = "Assets/BanknoteBundleMesh.asset";
    private const string ShibusawaAtlasPath = "Assets/Textures/10000yen_bundle.png";
    private const string YukichiAtlasPath = "Assets/Textures/10000yen_yukichi_bundle.png";
    private const string PrefabPath = "Assets/Money.prefab";
    private const string MaterialPath = "Assets/Money.mat";
    private const string YukichiMaterialPath = "Assets/Money_Yukichi.mat";

    static SetupBanknoteBundle()
    {
        EditorApplication.delayCall += ExecuteOnce;
    }

    private static void ExecuteOnce()
    {
        // 既にセットアップ完了しているか確認（多重実行防止）
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null)
        {
            MeshFilter mf = prefab.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "BanknoteBundleMesh")
            {
                // すでに適用済み
                return;
            }
        }

        Execute();
    }

    [MenuItem("NISA/Setup Banknote Bundle")]
    public static void Execute()
    {
        Debug.Log("[BanknoteBundle] Starting setup of Banknote Bundle mesh and materials...");

        // 1. テクスチャのインポート設定を確認
        EnsureTextureSettings(ShibusawaAtlasPath);
        EnsureTextureSettings(YukichiAtlasPath);

        // 2. メッシュの生成または取得
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            mesh = CreateBundleMesh();
            AssetDatabase.CreateAsset(mesh, MeshPath);
            Debug.Log("[BanknoteBundle] Created new Mesh asset: " + MeshPath);
        }
        else
        {
            UpdateBundleMesh(mesh);
            EditorUtility.SetDirty(mesh);
        }

        // 3. マテリアルのテクスチャ割り当て更新
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Texture2D shibusawaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ShibusawaAtlasPath);
        if (mat != null && shibusawaTex != null)
        {
            mat.SetTexture("_BaseMap", shibusawaTex);
            mat.SetTexture("_MainTex", shibusawaTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(mat);
        }

        Material yukichiMat = AssetDatabase.LoadAssetAtPath<Material>(YukichiMaterialPath);
        Texture2D yukichiTex = AssetDatabase.LoadAssetAtPath<Texture2D>(YukichiAtlasPath);
        if (yukichiMat != null && yukichiTex != null)
        {
            yukichiMat.SetTexture("_BaseMap", yukichiTex);
            yukichiMat.SetTexture("_MainTex", yukichiTex);
            yukichiMat.SetColor("_BaseColor", Color.white);
            yukichiMat.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(yukichiMat);
        }

        // 4. Money.prefab への適用
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null)
        {
            MeshFilter mf = prefab.GetComponent<MeshFilter>();
            if (mf != null)
            {
                mf.sharedMesh = mesh;
            }

            MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            prefab.transform.localScale = new Vector3(0.16f, 0.01f, 0.08f);
            EditorUtility.SetDirty(prefab);
            PrefabUtility.RecordPrefabInstancePropertyModifications(prefab);
            Debug.Log("[BanknoteBundle] Applied mesh and material to Money.prefab successfully!");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BanknoteBundle] Setup completed!");
    }

    private static void EnsureTextureSettings(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            bool modified = false;
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                modified = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                modified = true;
            }
            if (modified)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
    }

    private static Mesh CreateBundleMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "BanknoteBundleMesh";
        UpdateBundleMesh(mesh);
        return mesh;
    }

    private static void UpdateBundleMesh(Mesh mesh)
    {
        // 24頂点（各面4頂点）
        Vector3[] vertices = new Vector3[24]
        {
            // Top (+Y)
            new Vector3(-0.5f,  0.5f,  0.5f), // 0: 奥左
            new Vector3( 0.5f,  0.5f,  0.5f), // 1: 奥右
            new Vector3( 0.5f,  0.5f, -0.5f), // 2: 手前右
            new Vector3(-0.5f,  0.5f, -0.5f), // 3: 手前左

            // Bottom (-Y)
            new Vector3(-0.5f, -0.5f, -0.5f), // 4: 手前左
            new Vector3( 0.5f, -0.5f, -0.5f), // 5: 手前右
            new Vector3( 0.5f, -0.5f,  0.5f), // 6: 奥右
            new Vector3(-0.5f, -0.5f,  0.5f), // 7: 奥左

            // Front (-Z)
            new Vector3(-0.5f, -0.5f, -0.5f), // 8: 左下
            new Vector3( 0.5f, -0.5f, -0.5f), // 9: 右下
            new Vector3( 0.5f,  0.5f, -0.5f), // 10: 右上
            new Vector3(-0.5f,  0.5f, -0.5f), // 11: 左上

            // Back (+Z)
            new Vector3( 0.5f, -0.5f,  0.5f), // 12: 右下
            new Vector3(-0.5f, -0.5f,  0.5f), // 13: 左下
            new Vector3(-0.5f,  0.5f,  0.5f), // 14: 左上
            new Vector3( 0.5f,  0.5f,  0.5f), // 15: 右上

            // Left (-X)
            new Vector3(-0.5f, -0.5f,  0.5f), // 16: 奥下
            new Vector3(-0.5f, -0.5f, -0.5f), // 17: 手前下
            new Vector3(-0.5f,  0.5f, -0.5f), // 18: 手前上
            new Vector3(-0.5f,  0.5f,  0.5f), // 19: 奥上

            // Right (+X)
            new Vector3( 0.5f, -0.5f, -0.5f), // 20: 手前下
            new Vector3( 0.5f, -0.5f,  0.5f), // 21: 奥下
            new Vector3( 0.5f,  0.5f,  0.5f), // 22: 奥上
            new Vector3( 0.5f,  0.5f, -0.5f)  // 23: 手前上
        };

        // UV座標（アトラス対応）
        // 上部: 表面 (V: 0.527 ~ 0.998)
        // 中部: 裏面 (V: 0.052 ~ 0.523)
        // 下部: 側面（紙積層）(V: 0.002 ~ 0.048)
        Vector2[] uvs = new Vector2[24]
        {
            // Top (+Y)
            new Vector2(0.0f, 0.998f),
            new Vector2(1.0f, 0.998f),
            new Vector2(1.0f, 0.527f),
            new Vector2(0.0f, 0.527f),

            // Bottom (-Y)
            new Vector2(0.0f, 0.523f),
            new Vector2(1.0f, 0.523f),
            new Vector2(1.0f, 0.052f),
            new Vector2(0.0f, 0.052f),

            // Front (-Z)
            new Vector2(0.0f, 0.002f),
            new Vector2(1.0f, 0.002f),
            new Vector2(1.0f, 0.048f),
            new Vector2(0.0f, 0.048f),

            // Back (+Z)
            new Vector2(0.0f, 0.002f),
            new Vector2(1.0f, 0.002f),
            new Vector2(1.0f, 0.048f),
            new Vector2(0.0f, 0.048f),

            // Left (-X)
            new Vector2(0.0f, 0.002f),
            new Vector2(0.5f, 0.002f),
            new Vector2(0.5f, 0.048f),
            new Vector2(0.0f, 0.048f),

            // Right (+X)
            new Vector2(0.0f, 0.002f),
            new Vector2(0.5f, 0.002f),
            new Vector2(0.5f, 0.048f),
            new Vector2(0.0f, 0.048f)
        };

        // 法線
        Vector3[] normals = new Vector3[24]
        {
            Vector3.up, Vector3.up, Vector3.up, Vector3.up,
            Vector3.down, Vector3.down, Vector3.down, Vector3.down,
            Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            Vector3.left, Vector3.left, Vector3.left, Vector3.left,
            Vector3.right, Vector3.right, Vector3.right, Vector3.right
        };

        // 三角形インデックス (各面2三角形、時計回り)
        int[] triangles = new int[36]
        {
            // Top (+Y)
            0, 1, 2,  0, 2, 3,

            // Bottom (-Y)
            4, 5, 6,  4, 6, 7,

            // Front (-Z)
            11, 10, 9,  11, 9, 8,

            // Back (+Z)
            15, 14, 13,  15, 13, 12,

            // Left (-X)
            19, 18, 17,  19, 17, 16,

            // Right (+X)
            23, 22, 21,  23, 21, 20
        };

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }
}
