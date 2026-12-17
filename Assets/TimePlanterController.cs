using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// 新NISAの経過時間と資産の成長を可視化する「四季を巡るタイムクロック＆かわいいローポリ樹木（Time Tree Planter）」
/// - 常に机の上の正面中央（左右のお札ブロックの間）にかわいいテラコッタ鉢植えと木を表示
/// - モデルは Assets/Resources/Models/ 内の CC0 ローポリ 3Dモデル (CuteFlowerPot.obj / CuteStylizedTree.obj) を使用しつつ、
///   ランタイムでも確実にフラットシェーディング（ポリゴンの面がパキッと可愛く見えるスタイル）でメッシュを構築
/// - URPでのシェーダー黒化・透明化バグを防ぐため、シーンで実績のある Money.mat (Moneyプレハブのマテリアル) をベースにクリーンな単色マテリアルを生成
/// - 全体約27秒（1年＝約0.9秒）のゆったりしたペースで、1年ごとに「春🌸 → 夏🌿 → 秋🍁 → 冬❄️」と四季を巡る
/// - 1年目からすぐに葉のついたかわいい木を表示し、手動スライダー操作でもタイムラプスでも木の成長と色変化がハッキリ見える
/// </summary>
public class TimePlanterController : MonoBehaviour
{
    [Header("3D Model Assets (Optional Inspector Override)")]
    public GameObject customPotModelPrefab;  // Assets/Resources/Models/CuteFlowerPot.obj
    public GameObject customTreeModelPrefab; // Assets/Resources/Models/CuteStylizedTree.obj

    [Header("Positioning")]
    public Vector3 deskOffset = new Vector3(0.56f, 0f, 0.14f); // 机の右サイド（中央のお札の山や操作パネルと一切被らない位置）
    public float potRadius = 0.082f;   // 鉢の半径 (約8.2cm)
    public float potHeight = 0.086f;   // 鉢の高さ (約8.6cm)

    [Header("Growth Animation")]
    public float animationDuration = 0.90f;

    [Header("Four Seasons Foliage Colors (かわいいパステル＆ビビッドな四季カラー)")]
    public Color colorSprout = new Color(0.42f, 0.88f, 0.32f, 1.0f); // 0年目: 若草色
    public Color colorSpring = new Color(1.00f, 0.56f, 0.76f, 1.0f); // 春: 華やかな桜ピンク
    public Color colorSummer = new Color(0.14f, 0.78f, 0.32f, 1.0f); // 夏: 爽やかな新緑エメラルドグリーン
    public Color colorAutumn = new Color(0.96f, 0.36f, 0.08f, 1.0f); // 秋: 鮮やかな紅葉メープルオレンジ
    public Color colorWinter = new Color(0.92f, 0.96f, 1.00f, 1.0f); // 冬: 積雪スノーホワイト
    public Color colorGoldenFruit = new Color(1.0f, 0.84f, 0.12f, 1.0f); // 20年目以降の黄金の果実

    [Header("Trunk & Cute Terracotta Pot Colors")]
    public Color barkColor      = new Color(0.46f, 0.29f, 0.16f, 1.0f); // 温かみのある木肌ブラウン
    public Color potColor       = new Color(0.84f, 0.45f, 0.28f, 1.0f); // かわいいテラコッタ鉢カラー（素焼きオレンジブラウン）
    public Color potSaucerColor = new Color(0.74f, 0.38f, 0.22f, 1.0f); // 受け皿のテラコッタカラー
    public Color soilColor      = new Color(0.26f, 0.17f, 0.11f, 1.0f); // ふかふかの黒土

    // 内部参照
    private GameObject planterRoot;
    private GameObject sproutGroup;        // 0年目の双葉
    private GameObject trunkContainer;     // 幹・枝・葉コンテナ（1年目からしっかり表示）
    private GameObject branchGroup;        // 側枝
    private GameObject canopyContainer;    // ローポリ樹冠クラスタコンテナ
    private GameObject goldenFruitsGroup;  // 20年目以降に実る黄金の果実
    private GameObject milestoneRingObj;   // 10/20/30年目の控えめな光の波紋リング
    private LineRenderer milestoneRingLine;

    private Transform clockHandTransform;  // 年数針（30年で1周）
    private Transform seasonHandTransform; // 四季針（1年で1周）
    private GameObject billboardGroup;
    private Text yearHeaderText;
    private Text yearMainText;
    private Text stageSubText;

    private List<Renderer> foliageRenderers = new List<Renderer>();
    private List<Transform> goldenFruitTransforms = new List<Transform>();

    private Material foliageMaterial;
    private Material sproutMaterial;
    private Material barkMaterial;
    private Material potMaterial;
    private Material potSaucerMaterial;
    private Material soilMaterial;
    private Material clockMaterial;
    private Material clockHandMaterial;
    private Material seasonHandMaterial;
    private Material goldenFruitMaterial;
    private Material milestoneRingMaterial;

    private int currentDisplayedYears = 0;
    private bool isVisible = true;

    private Coroutine yearCycleRoutine;
    private Coroutine milestoneRingRoutine;
    private Coroutine showPopupRoutine;

    void Awake()
    {
        EnsureMaterials();
        EnsurePlanterBuilt();
        // 起動時から常にかわいい鉢植えを机の中央に表示しておく！
        SetPlanterVisible(true, false);
        UpdateTimePlanter(currentDisplayedYears, 2026, 20, true);
    }

    void LateUpdate()
    {
        if (!isVisible || planterRoot == null || !planterRoot.activeSelf) return;

        // プレイヤーのヘッドセット（カメラ）を常に向くビルボード処理
        if (billboardGroup != null)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 lookDir = cam.transform.position - billboardGroup.transform.position;
                lookDir.y = 0;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    billboardGroup.transform.rotation = Quaternion.LookRotation(-lookDir.normalized);
                }
            }
        }
    }

    /// <summary>
    /// プランターの表示・非表示切り替え（基本は常時表示）
    /// </summary>
    public void SetPlanterVisible(bool visible, bool animatePopup = false)
    {
        EnsurePlanterBuilt();
        isVisible = visible;

        if (planterRoot != null)
        {
            if (visible)
            {
                if (!planterRoot.activeSelf)
                {
                    planterRoot.SetActive(true);
                }
                if (animatePopup)
                {
                    if (showPopupRoutine != null) StopCoroutine(showPopupRoutine);
                    showPopupRoutine = StartCoroutine(AnimatePlanterAppear());
                }
                else
                {
                    planterRoot.transform.localScale = Vector3.one;
                }
            }
            else
            {
                if (yearCycleRoutine != null) { StopCoroutine(yearCycleRoutine); yearCycleRoutine = null; }
                if (milestoneRingRoutine != null) { StopCoroutine(milestoneRingRoutine); milestoneRingRoutine = null; }
                if (showPopupRoutine != null) { StopCoroutine(showPopupRoutine); showPopupRoutine = null; }
                if (milestoneRingObj != null) milestoneRingObj.SetActive(false);
                planterRoot.SetActive(false);
            }
        }
    }

    public void SetParticlesActive(bool active)
    {
        // 浮遊パーティクルは廃止し、木と地面カバーの変化でクリーンに表現
    }

    IEnumerator AnimatePlanterAppear()
    {
        float dur = 0.25f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, t / dur);
            float scale = Mathf.Lerp(0.75f, 1.0f, p);
            planterRoot.transform.localScale = new Vector3(scale, scale, scale);
            yield return null;
        }
        planterRoot.transform.localScale = Vector3.one;
        showPopupRoutine = null;
    }

    /// <summary>
    /// シーンで確実に動作している Money プレハブの URP Lit マテリアルをベースに、
    /// テクスチャを剥がしたクリーンな単色マテリアルを生成（シェーダー欠落による非表示や黒化を100%防止）
    /// </summary>
    void EnsureMaterials()
    {
        if (foliageMaterial != null) return;

        Material baseMat = null;

        // 1. MoneySpawner または Resources/Money から確実に描画される URP マテリアルを取得
        var spawner = FindFirstObjectByType<MoneySpawner>();
        if (spawner != null && spawner.moneyPrefab != null)
        {
            var r = spawner.moneyPrefab.GetComponentInChildren<Renderer>();
            if (r != null) baseMat = r.sharedMaterial;
        }
        if (baseMat == null)
        {
            GameObject moneyPref = Resources.Load<GameObject>("Money");
            if (moneyPref != null)
            {
                var r = moneyPref.GetComponentInChildren<Renderer>();
                if (r != null) baseMat = r.sharedMaterial;
            }
        }
        if (baseMat == null)
        {
            GameObject tempPrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseMat = tempPrim.GetComponent<Renderer>().sharedMaterial;
            Destroy(tempPrim);
        }

        Shader litShader = (baseMat != null && baseMat.shader != null)
            ? baseMat.shader
            : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

        Shader spriteShader = Shader.Find("Sprites/Default") ?? litShader;

        foliageMaterial     = CreateCleanMaterial(baseMat, litShader, "Mat_TreeFoliage", colorSpring, 0.15f);
        sproutMaterial      = CreateCleanMaterial(baseMat, litShader, "Mat_SproutLeaf",  colorSprout, 0.20f);
        barkMaterial        = CreateCleanMaterial(baseMat, litShader, "Mat_TreeBark",    barkColor,   0.10f);
        potMaterial         = CreateCleanMaterial(baseMat, litShader, "Mat_TerracottaPot", potColor,  0.22f);
        potSaucerMaterial   = CreateCleanMaterial(baseMat, litShader, "Mat_PotSaucer",   potSaucerColor, 0.22f);
        soilMaterial        = CreateCleanMaterial(baseMat, litShader, "Mat_PotSoil",     soilColor,   0.05f);
        clockMaterial       = CreateCleanMaterial(baseMat, litShader, "Mat_ClockDial",   new Color(0.96f, 0.97f, 0.99f, 1f), 0.3f);
        clockHandMaterial   = CreateCleanMaterial(baseMat, litShader, "Mat_ClockHand",   new Color(0.92f, 0.68f, 0.10f, 1f), 0.4f);
        seasonHandMaterial  = CreateCleanMaterial(baseMat, litShader, "Mat_SeasonHand",  new Color(0.15f, 0.68f, 0.95f, 1f), 0.4f);

        goldenFruitMaterial = CreateCleanMaterial(baseMat, litShader, "Mat_GoldenFruit", colorGoldenFruit, 0.85f);
        if (goldenFruitMaterial.HasProperty("_Metallic")) goldenFruitMaterial.SetFloat("_Metallic", 0.55f);

        milestoneRingMaterial = new Material(spriteShader) { name = "Mat_MilestoneRing" };
        SetMatColor(milestoneRingMaterial, new Color(1.0f, 0.88f, 0.35f, 0.22f));
    }

    Material CreateCleanMaterial(Material templateMat, Shader fallbackShader, string matName, Color col, float smoothness)
    {
        Material m = (templateMat != null) ? new Material(templateMat) : new Material(fallbackShader);
        m.name = matName;
        // ベースマテリアル（お札）のテクスチャを確実に解除して綺麗な単色にする
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
        m.DisableKeyword("_EMISSION");
        SetMatColor(m, col);
        return m;
    }

    void SetMatColor(Material mat, Color col)
    {
        if (mat == null) return;
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
    }

    /// <summary>
    /// 机の上への自動配置＆かわいいテラコッタ鉢・ローポリ樹木・季節の地面カバー・時計の生成
    /// </summary>
    public void EnsurePlanterBuilt()
    {
        if (planterRoot != null) return;

        EnsureMaterials();

        Vector3 basePos = new Vector3(0.56f, 0.70f, 0.89f);
        if (RealWorldDeskManager.Instance != null)
        {
            basePos = RealWorldDeskManager.Instance.deskSurfacePosition + deskOffset;
        }

        // 1. ルート（TimePlanterController自身のTransformの子にせず独立ルートに配置しつつ、位置を同期）
        planterRoot = new GameObject("TimeTreePlanterRoot");
        planterRoot.transform.position = basePos;
        planterRoot.transform.rotation = Quaternion.identity;

        // 2. かわいいテラコッタ植木鉢（リム縁・受け皿付きのフラットシェード・ローポリメッシュ）
        BuildCuteTerracottaPot(planterRoot);

        // 3. ふかふかの黒土（季節で色や高さを変えず常に黒土のまま固定し、木の成長・色変化を際立たせる）
        GameObject soil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        soil.name = "Soil";
        soil.transform.SetParent(planterRoot.transform, false);
        soil.transform.localPosition = new Vector3(0f, potHeight - 0.004f, 0f);
        soil.transform.localScale = new Vector3(potRadius * 1.68f, 0.005f, potRadius * 1.68f);
        soil.GetComponent<Renderer>().sharedMaterial = soilMaterial;
        Destroy(soil.GetComponent<Collider>());

        // 4. かわいいローポリ樹木構造（1年目から葉のついた木がしっかり見える）
        BuildCuteStylizedTree(planterRoot);

        // 6. 10年・20年・30年の節目で控えめに広がる薄い光の波紋リング
        BuildMilestoneRing(planterRoot);

        // 7. 時計＆デジタルタイムビルボード（鉢の手前に配置）
        CreateClockAndDisplay(planterRoot);
    }

    /// <summary>
    /// かわいいローポリ・テラコッタ植木鉢（受け皿＋テーパー鉢本体＋厚い折り返しリム縁）を構築
    /// Resources/Models/CuteFlowerPot があれば読み込み、なければ同形状のフラットシェードメッシュを生成
    /// </summary>
    void BuildCuteTerracottaPot(GameObject root)
    {
        GameObject potHolder = new GameObject("CuteTerracottaPot");
        potHolder.transform.SetParent(root.transform, false);
        potHolder.transform.localPosition = Vector3.zero;

        // 受け皿 (Saucer)
        GameObject saucer = CreateFlatLatheObject(
            "PotSaucer",
            potHolder.transform,
            new float[] { 0.000f, 0.060f, 0.068f, 0.068f, 0.056f, 0.000f },
            new float[] { 0.000f, 0.000f, 0.011f, 0.014f, 0.014f, 0.006f },
            14,
            potSaucerMaterial
        );

        // 植木鉢本体（下から上へ広がるテーパー＋ぷっくりしたリム縁）
        GameObject potBody = CreateFlatLatheObject(
            "PotBodyAndRim",
            potHolder.transform,
            new float[] { 0.000f, 0.052f, 0.072f, 0.083f, 0.085f, 0.068f, 0.064f, 0.000f },
            new float[] { 0.004f, 0.004f, 0.062f, 0.065f, 0.086f, 0.086f, 0.076f, 0.076f },
            14,
            potMaterial
        );
    }

    /// <summary>
    /// 回転体（Lathe）をフラットシェーディング（各ポリゴン面がキラッと際立つ可愛いローポリ風）で生成するヘルパー
    /// </summary>
    GameObject CreateFlatLatheObject(string name, Transform parent, float[] radii, float[] heights, int segments, Material mat)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();

        int rings = radii.Length;
        for (int r = 0; r < rings - 1; r++)
        {
            float r0 = radii[r];
            float y0 = heights[r];
            float r1 = radii[r + 1];
            float y1 = heights[r + 1];

            for (int s = 0; s < segments; s++)
            {
                float a0 = (s / (float)segments) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;

                Vector3 p00 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                Vector3 p10 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                Vector3 p01 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                Vector3 p11 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);

                // Unityは時計回り(CW)が表面。外向き法線になるよう頂点を追加
                int baseIdx = verts.Count;
                verts.Add(p00);
                verts.Add(p01);
                verts.Add(p11);
                verts.Add(p10);

                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 2);

                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 3);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = name + "_LowPolyMesh";
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        return go;
    }

    /// <summary>
    /// かわいいローポリ20面体（Icosahedron）ベースのモコモコ樹冠メッシュを生成（フラットシェーディング）
    /// </summary>
    Mesh CreateCuteLowPolyCloudMesh(Vector3 radiusXYZ, int seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;

        Vector3[] baseVerts = new Vector3[]
        {
            new Vector3(-1,  t,  0).normalized,
            new Vector3( 1,  t,  0).normalized,
            new Vector3(-1, -t,  0).normalized,
            new Vector3( 1, -t,  0).normalized,
            new Vector3( 0, -1,  t).normalized,
            new Vector3( 0,  1,  t).normalized,
            new Vector3( 0, -1, -t).normalized,
            new Vector3( 0,  1, -t).normalized,
            new Vector3( t,  0, -1).normalized,
            new Vector3( t,  0,  1).normalized,
            new Vector3(-t,  0, -1).normalized,
            new Vector3(-t,  0,  1).normalized
        };

        int[] baseTris = new int[]
        {
            0, 11, 5,   0, 5, 1,    0, 1, 7,    0, 7, 10,   0, 10, 11,
            1, 5, 9,    5, 11, 4,   11, 10, 2,  10, 7, 6,   7, 1, 8,
            3, 9, 4,    3, 4, 2,    3, 2, 6,    3, 6, 8,    3, 8, 9,
            4, 9, 5,    2, 4, 11,   6, 2, 10,   8, 6, 7,    9, 8, 1
        };

        // 1回サブディビジョンして丸みがありつつローポリ面が可愛い80面体にする
        List<Vector3> subVerts = new List<Vector3>(baseVerts);
        List<int> subTris = new List<int>();
        Dictionary<long, int> midCache = new Dictionary<long, int>();

        int GetMidPoint(int i1, int i2)
        {
            long smaller = Mathf.Min(i1, i2);
            long greater = Mathf.Max(i1, i2);
            long key = (smaller << 32) + greater;
            if (midCache.TryGetValue(key, out int ret)) return ret;

            Vector3 mid = ((subVerts[i1] + subVerts[i2]) * 0.5f).normalized;
            int idx = subVerts.Count;
            subVerts.Add(mid);
            midCache[key] = idx;
            return idx;
        }

        for (int i = 0; i < baseTris.Length; i += 3)
        {
            int v1 = baseTris[i];
            int v2 = baseTris[i + 1];
            int v3 = baseTris[i + 2];

            int a = GetMidPoint(v1, v2);
            int b = GetMidPoint(v2, v3);
            int c = GetMidPoint(v3, v1);

            subTris.AddRange(new int[] { v1, a, c,  v2, b, a,  v3, c, b,  a, b, c });
        }

        // 頂点ごとに少しだけ有機的な凹凸をつけ、楕円半径を掛ける
        for (int i = 0; i < subVerts.Count; i++)
        {
            Vector3 v = subVerts[i];
            float noise = 1.0f + 0.07f * Mathf.Sin((v.x * 5.3f + seed) * 3.1f) * Mathf.Cos((v.z * 4.7f + seed) * 2.9f);
            // 下側を少し平らにしてモコモコした雲・樹冠らしくする
            float yMod = (v.y < 0f) ? 0.82f : 1.0f;
            subVerts[i] = new Vector3(v.x * radiusXYZ.x * noise, v.y * radiusXYZ.y * noise * yMod, v.z * radiusXYZ.z * noise);
        }

        // フラットシェーディング用に各三角形の頂点を分離（ローポリ特有のパキッとした陰影を出す）
        List<Vector3> flatVerts = new List<Vector3>(subTris.Count);
        List<int> flatTris = new List<int>(subTris.Count);
        for (int i = 0; i < subTris.Count; i++)
        {
            flatVerts.Add(subVerts[subTris[i]]);
            flatTris.Add(i);
        }

        Mesh m = new Mesh();
        m.name = "CuteLowPolyCloud";
        m.SetVertices(flatVerts);
        m.SetTriangles(flatTris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>
    /// 先細りするローポリ角柱の幹・枝セグメントを生成
    /// </summary>
    GameObject CreateLowPolyTaperedTrunk(GameObject parent, string name, Vector3 pos, Quaternion rot, float bottomR, float topR, float length, int sides = 7)
    {
        GameObject go = CreateFlatLatheObject(
            name,
            parent.transform,
            new float[] { bottomR, Mathf.Lerp(bottomR, topR, 0.5f), topR, 0f },
            new float[] { 0f, length * 0.5f, length, length + 0.004f },
            sides,
            barkMaterial
        );
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        return go;
    }

    void BuildCuteStylizedTree(GameObject root)
    {
        foliageRenderers.Clear();
        goldenFruitTransforms.Clear();

        // --- 0年目スタート時のぷっくり可愛い双葉 (🌱) ---
        sproutGroup = new GameObject("Stage0_SproutGroup");
        sproutGroup.transform.SetParent(root.transform, false);
        sproutGroup.transform.localPosition = new Vector3(0f, potHeight, 0f);

        GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stem.name = "SproutStem";
        stem.transform.SetParent(sproutGroup.transform, false);
        stem.transform.localPosition = new Vector3(0f, 0.022f, 0f);
        stem.transform.localScale = new Vector3(0.007f, 0.022f, 0.007f);
        stem.GetComponent<Renderer>().sharedMaterial = sproutMaterial;
        Destroy(stem.GetComponent<Collider>());

        GameObject leafL = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        leafL.name = "Cotyledon_L";
        leafL.transform.SetParent(sproutGroup.transform, false);
        leafL.transform.localPosition = new Vector3(-0.015f, 0.042f, 0f);
        leafL.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
        leafL.transform.localScale = new Vector3(0.032f, 0.009f, 0.020f);
        leafL.GetComponent<Renderer>().sharedMaterial = sproutMaterial;
        Destroy(leafL.GetComponent<Collider>());

        GameObject leafR = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        leafR.name = "Cotyledon_R";
        leafR.transform.SetParent(sproutGroup.transform, false);
        leafR.transform.localPosition = new Vector3(0.015f, 0.042f, 0f);
        leafR.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
        leafR.transform.localScale = new Vector3(0.032f, 0.009f, 0.020f);
        leafR.GetComponent<Renderer>().sharedMaterial = sproutMaterial;
        Destroy(leafR.GetComponent<Collider>());

        // --- 1年目〜30年目: かわいいローポリ樹木コンテナ ---
        trunkContainer = new GameObject("TreeTrunkAndCanopy");
        trunkContainer.transform.SetParent(root.transform, false);
        trunkContainer.transform.localPosition = new Vector3(0f, potHeight, 0f);

        // 有機的に少しカーブしながら先細りする可愛いローポリ幹
        CreateLowPolyTaperedTrunk(trunkContainer, "Trunk_Lower", new Vector3(0f, 0f, 0f),          Quaternion.Euler(0f, 0f, -4f), 0.022f, 0.016f, 0.075f, 7);
        CreateLowPolyTaperedTrunk(trunkContainer, "Trunk_Mid",   new Vector3(0.005f, 0.068f, 0f),  Quaternion.Euler(0f, 0f, 5f),  0.016f, 0.012f, 0.070f, 7);
        CreateLowPolyTaperedTrunk(trunkContainer, "Trunk_Upper", new Vector3(-0.001f, 0.130f, 0f), Quaternion.Euler(0f, 0f, -3f), 0.012f, 0.007f, 0.065f, 7);

        // 広がる側枝グループ
        branchGroup = new GameObject("ExpandingBranches");
        branchGroup.transform.SetParent(trunkContainer.transform, false);
        branchGroup.transform.localPosition = new Vector3(0f, 0.105f, 0f);

        CreateLowPolyTaperedTrunk(branchGroup, "Branch_Left",  new Vector3(-0.004f, 0f, 0f),     Quaternion.Euler(10f, 0f, 44f),   0.010f, 0.005f, 0.072f, 6);
        CreateLowPolyTaperedTrunk(branchGroup, "Branch_Right", new Vector3(0.006f,  0.008f, 0f), Quaternion.Euler(-10f, 0f, -42f), 0.010f, 0.005f, 0.072f, 6);
        CreateLowPolyTaperedTrunk(branchGroup, "Branch_Front", new Vector3(0f, 0.012f, -0.004f), Quaternion.Euler(-40f, 0f, 0f),   0.009f, 0.004f, 0.060f, 6);
        CreateLowPolyTaperedTrunk(branchGroup, "Branch_Back",  new Vector3(0f, 0.015f, 0.004f),  Quaternion.Euler(40f, 0f, 0f),    0.009f, 0.004f, 0.060f, 6);

        // ローポリ樹冠クラスタコンテナ（モコモコ可愛い7つのローポリ雲クラスタ）
        canopyContainer = new GameObject("CanopyClusters");
        canopyContainer.transform.SetParent(trunkContainer.transform, false);
        canopyContainer.transform.localPosition = new Vector3(0f, 0.195f, 0f);

        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Center", new Vector3(0.000f,  0.022f,  0.000f), new Vector3(0.062f, 0.052f, 0.062f), 1);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Top",    new Vector3(0.006f,  0.056f, -0.004f), new Vector3(0.046f, 0.040f, 0.046f), 2);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Left",   new Vector3(-0.056f, -0.012f, -0.010f), new Vector3(0.048f, 0.040f, 0.046f), 3);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Right",  new Vector3(0.058f, -0.008f,  0.010f), new Vector3(0.048f, 0.040f, 0.046f), 4);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Front",  new Vector3(-0.004f, -0.010f, -0.048f), new Vector3(0.045f, 0.038f, 0.044f), 5);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_Back",   new Vector3(0.004f, -0.006f,  0.048f), new Vector3(0.045f, 0.038f, 0.044f), 6);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_UpperL", new Vector3(-0.032f,  0.030f,  0.022f), new Vector3(0.040f, 0.035f, 0.040f), 7);
        CreateCuteFoliagePuff(canopyContainer, "CrownPuff_UpperR", new Vector3(0.034f,  0.028f, -0.022f), new Vector3(0.040f, 0.035f, 0.040f), 8);

        // --- 20年目以降に実る「黄金の果実（Golden Fruits）」 ---
        goldenFruitsGroup = new GameObject("GoldenFruitsGroup");
        goldenFruitsGroup.transform.SetParent(canopyContainer.transform, false);

        Vector3[] fruitPositions = new Vector3[]
        {
            new Vector3(-0.042f, -0.032f, -0.052f),
            new Vector3( 0.045f, -0.028f, -0.048f),
            new Vector3( 0.000f,  0.010f, -0.062f),
            new Vector3(-0.075f, -0.020f,  0.005f),
            new Vector3( 0.078f, -0.015f,  0.008f),
            new Vector3(-0.032f,  0.048f, -0.030f),
            new Vector3( 0.036f,  0.046f,  0.028f),
            new Vector3( 0.005f, -0.020f,  0.062f),
            new Vector3(-0.050f,  0.002f,  0.050f),
            new Vector3( 0.054f,  0.005f, -0.020f)
        };

        for (int i = 0; i < fruitPositions.Length; i++)
        {
            GameObject fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fruit.name = $"GoldenFruit_{i}";
            fruit.transform.SetParent(goldenFruitsGroup.transform, false);
            fruit.transform.localPosition = fruitPositions[i];
            fruit.transform.localScale = Vector3.zero;
            fruit.GetComponent<Renderer>().sharedMaterial = goldenFruitMaterial;
            Destroy(fruit.GetComponent<Collider>());
            goldenFruitTransforms.Add(fruit.transform);
        }
    }

    void CreateCuteFoliagePuff(GameObject parent, string name, Vector3 pos, Vector3 radiusXYZ, int seed)
    {
        GameObject puff = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        puff.transform.SetParent(parent.transform, false);
        puff.transform.localPosition = pos;
        puff.transform.localRotation = Quaternion.Euler(0f, seed * 47f, 0f);

        MeshFilter mf = puff.GetComponent<MeshFilter>();
        mf.sharedMesh = CreateCuteLowPolyCloudMesh(radiusXYZ, seed);

        MeshRenderer mr = puff.GetComponent<MeshRenderer>();
        mr.sharedMaterial = foliageMaterial;
        foliageRenderers.Add(mr);
    }

    /// <summary>
    /// 10年目・20年目・30年目の節目に木の根元から控えめに広がる、薄く繊細な光の波紋リング
    /// </summary>
    void BuildMilestoneRing(GameObject root)
    {
        milestoneRingObj = new GameObject("MilestoneWaveRing");
        milestoneRingObj.transform.SetParent(root.transform, false);
        milestoneRingObj.transform.localPosition = new Vector3(0f, 0.004f, 0f);

        milestoneRingLine = milestoneRingObj.AddComponent<LineRenderer>();
        milestoneRingLine.useWorldSpace = false;
        milestoneRingLine.loop = true;
        milestoneRingLine.positionCount = 48;
        milestoneRingLine.startWidth = 0.0025f;
        milestoneRingLine.endWidth = 0.0025f;
        milestoneRingLine.material = milestoneRingMaterial;
        milestoneRingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        milestoneRingLine.receiveShadows = false;

        milestoneRingObj.SetActive(false);
    }

    public void TriggerMilestoneWave(int years)
    {
        if (milestoneRingObj == null || !gameObject.activeInHierarchy) return;
        if (milestoneRingRoutine != null) StopCoroutine(milestoneRingRoutine);
        milestoneRingRoutine = StartCoroutine(AnimateMilestoneWave(years));
    }

    IEnumerator AnimateMilestoneWave(int years)
    {
        milestoneRingObj.SetActive(true);
        Color baseCol = (years >= 30)
            ? new Color(1.0f, 0.88f, 0.35f, 1f)
            : (years >= 20 ? new Color(0.40f, 0.95f, 0.72f, 1f) : new Color(0.50f, 0.85f, 1.0f, 1f));

        float dur = 0.60f;
        float elapsed = 0f;
        float startRadius = potRadius * 0.9f;
        float maxRadius = (years >= 30) ? 0.15f : 0.12f;

        int segments = 48;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / dur);
            float radius = Mathf.Lerp(startRadius, maxRadius, Mathf.Sin(p * Mathf.PI * 0.5f));

            // 透明度を最大18%に抑え、ごく控えめにスッと消える波紋にする
            float alpha = Mathf.Sin(p * Mathf.PI) * 0.18f;
            Color c = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
            SetMatColor(milestoneRingMaterial, c);
            if (milestoneRingLine != null)
            {
                milestoneRingLine.startColor = c;
                milestoneRingLine.endColor = c;
                float width = Mathf.Lerp(0.003f, 0.0008f, p);
                milestoneRingLine.startWidth = width;
                milestoneRingLine.endWidth = width;

                for (int i = 0; i < segments; i++)
                {
                    float ang = (i / (float)segments) * Mathf.PI * 2f;
                    milestoneRingLine.SetPosition(i, new Vector3(Mathf.Cos(ang) * radius, 0.01f, Mathf.Sin(ang) * radius));
                }
            }
            yield return null;
        }

        milestoneRingObj.SetActive(false);
        milestoneRingRoutine = null;
    }

    void CreateClockAndDisplay(GameObject root)
    {
        billboardGroup = new GameObject("ClockBillboardGroup");
        billboardGroup.transform.SetParent(root.transform, false);
        // 鉢植えの足元・少し外側寄りにコンパクト配置し、お札や操作パネルと重ならないようにする
        billboardGroup.transform.localPosition = new Vector3(0.03f, potHeight * 0.42f, -potRadius - 0.038f);
        billboardGroup.transform.localScale = Vector3.one * 0.85f;

        // --- A. アナログ時計盤 (左側に配置・明るいアイボリーホワイト文字盤) ---
        GameObject clockDial = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        clockDial.name = "AnalogClockDial";
        clockDial.transform.SetParent(billboardGroup.transform, false);
        clockDial.transform.localPosition = new Vector3(-0.072f, 0f, -0.005f);
        clockDial.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        clockDial.transform.localScale = new Vector3(0.074f, 0.004f, 0.074f);
        clockDial.GetComponent<Renderer>().sharedMaterial = clockMaterial;
        Destroy(clockDial.GetComponent<Collider>());

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "DialRing";
        ring.transform.SetParent(clockDial.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        ring.transform.localScale = new Vector3(1.10f, 0.65f, 1.10f);
        ring.GetComponent<Renderer>().sharedMaterial = clockHandMaterial;
        Destroy(ring.GetComponent<Collider>());

        for (int m = 0; m < 4; m++)
        {
            GameObject tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tick.name = $"ClockTick_{m}";
            tick.transform.SetParent(clockDial.transform, false);
            float ang = m * 90f * Mathf.Deg2Rad;
            tick.transform.localPosition = new Vector3(Mathf.Sin(ang) * 0.38f, -1.05f, Mathf.Cos(ang) * 0.38f);
            tick.transform.localScale = new Vector3(0.06f, 0.2f, 0.06f);
            tick.GetComponent<Renderer>().sharedMaterial = barkMaterial;
            Destroy(tick.GetComponent<Collider>());
        }

        GameObject pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pin.name = "CenterPin";
        pin.transform.SetParent(clockDial.transform, false);
        pin.transform.localPosition = new Vector3(0f, -1.2f, 0f);
        pin.transform.localScale = new Vector3(0.12f, 0.4f, 0.12f);
        pin.GetComponent<Renderer>().sharedMaterial = clockHandMaterial;
        Destroy(pin.GetComponent<Collider>());

        // 1. 年数針（ゴールド短針：0年〜30年で1周）
        GameObject handPivot = new GameObject("ClockHandPivot");
        handPivot.transform.SetParent(clockDial.transform, false);
        handPivot.transform.localPosition = new Vector3(0f, -1.1f, 0f);
        clockHandTransform = handPivot.transform;

        GameObject handBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
        handBody.name = "YearHandPointer";
        handBody.transform.SetParent(handPivot.transform, false);
        handBody.transform.localPosition = new Vector3(0f, 0f, 0.17f);
        handBody.transform.localScale = new Vector3(0.055f, 0.2f, 0.34f);
        handBody.GetComponent<Renderer>().sharedMaterial = clockHandMaterial;
        Destroy(handBody.GetComponent<Collider>());

        // 2. 四季針（スカイブルー長針：1年ごとにくるっと1周して春夏秋冬を指す）
        GameObject seasonPivot = new GameObject("SeasonHandPivot");
        seasonPivot.transform.SetParent(clockDial.transform, false);
        seasonPivot.transform.localPosition = new Vector3(0f, -1.3f, 0f);
        seasonHandTransform = seasonPivot.transform;

        GameObject seasonBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seasonBody.name = "SeasonHandPointer";
        seasonBody.transform.SetParent(seasonPivot.transform, false);
        seasonBody.transform.localPosition = new Vector3(0f, 0f, 0.21f);
        seasonBody.transform.localScale = new Vector3(0.035f, 0.2f, 0.42f);
        seasonBody.GetComponent<Renderer>().sharedMaterial = seasonHandMaterial;
        Destroy(seasonBody.GetComponent<Collider>());

        // --- B. デジタル表示パネル (WorldSpace Canvas + 標準Font) ---
        GameObject canvasObj = new GameObject("ClockWorldCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(billboardGroup.transform, false);
        canvasObj.transform.localPosition = new Vector3(0.045f, 0f, -0.008f);
        canvasObj.transform.localRotation = Quaternion.identity;
        canvasObj.transform.localScale = new Vector3(0.0005f, 0.0005f, 0.0005f);

        Canvas c = canvasObj.GetComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        RectTransform cRt = canvasObj.GetComponent<RectTransform>();
        cRt.sizeDelta = new Vector2(320f, 180f);

        GameObject bgCard = new GameObject("BgCard", typeof(RectTransform), typeof(Image));
        bgCard.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRt = bgCard.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        Image bgImg = bgCard.GetComponent<Image>();
        bgImg.color = new Color(0.09f, 0.12f, 0.18f, 0.90f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        yearHeaderText = CreateClockLabel(canvasObj.transform, "YearHeaderText", font, 24, new Vector2(0f, 52f), new Vector2(290f, 40f));
        yearMainText   = CreateClockLabel(canvasObj.transform, "YearMainText",   font, 34, new Vector2(0f, 2f),  new Vector2(290f, 50f));
        stageSubText   = CreateClockLabel(canvasObj.transform, "StageSubText",   font, 21, new Vector2(0f, -50f), new Vector2(290f, 36f));
    }

    Text CreateClockLabel(Transform parent, string name, Font font, int fontSize, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public void SetTreePosition(Vector3 newPos)
    {
        EnsurePlanterBuilt();
        if (planterRoot != null)
        {
            planterRoot.transform.position = newPos;
        }
    }

    /// <summary>
    /// タイムラプス中に1年（約0.9秒）進むごとに「春 → 夏 → 秋 → 冬」の4季節すべてを巡り、
    /// 木の葉の色・季節ごとの葉の茂り方（夏は大きく茂り、冬は小さく雪化粧）・鉢の地面（花びら絨毯・夏芝・落ち葉・積雪）を連動変化させる！
    /// </summary>
    public void PlayOneYearFourSeasons(int targetYears, float duration, int startYear = 2026, int startAge = 20)
    {
        EnsurePlanterBuilt();
        if (!isVisible) SetPlanterVisible(true, true);

        if (yearCycleRoutine != null)
        {
            StopCoroutine(yearCycleRoutine);
        }
        yearCycleRoutine = StartCoroutine(OneYearFourSeasonsRoutine(targetYears, duration, startYear, startAge));

        // 10年目・20年目・30年目の節目には根元から控えめな光のリングを広げる
        if (targetYears == 10 || targetYears == 20 || targetYears == 30)
        {
            TriggerMilestoneWave(targetYears);
        }
    }

    IEnumerator OneYearFourSeasonsRoutine(int targetYears, float duration, int startYear, int startAge)
    {
        int prevYears = Mathf.Max(0, targetYears - 1);
        int currentYear = startYear + targetYears;
        int currentAge = startAge + targetYears;

        string[] seasonNames = { "春・桜満開", "夏・深緑", "秋・紅葉", "冬・雪化粧" };
        Color[] foliageColors = { colorSpring, colorSummer, colorAutumn, colorWinter };
        // 季節ごとの葉の茂り具合倍率（春:1.05倍、夏:1.18倍で大きく青々と茂る、秋:1.00倍、冬:0.78倍でキュッと小さく落葉＆雪化粧）
        float[] seasonalCanopyMultipliers = { 1.05f, 1.18f, 1.00f, 0.78f };

        string stageLabel = GetGrowthStageLabel(targetYears);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float yearProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
            float continuousYear = Mathf.Lerp(prevYears, targetYears, yearProgress);

            // 1年（約0.9秒）を4分割して 春 -> 夏 -> 秋 -> 冬 をはっきり見せる
            // 各季節の中で「前半65%はその季節の色をしっかりキープ（目に焼き付ける）」「後半35%で次の季節へ滑らかに遷移」させる
            float seasonFloat = yearProgress * 4.0f;
            int sIdx = Mathf.Clamp(Mathf.FloorToInt(seasonFloat), 0, 3);
            int nextSIdx = (sIdx + 1) % 4;
            float localPhase = seasonFloat - sIdx; // 0.0 〜 1.0
            float transitionT = Mathf.Clamp01((localPhase - 0.65f) / 0.35f);

            Color currentFoliageCol = Color.Lerp(foliageColors[sIdx], foliageColors[nextSIdx], transitionT);
            float currentCanopyMul  = Mathf.Lerp(seasonalCanopyMultipliers[sIdx], seasonalCanopyMultipliers[nextSIdx], transitionT);

            // 1. 木の葉の色を更新（鉢の土は常に黒土のまま固定）
            SetMatColor(foliageMaterial, currentFoliageCol);

            // 2. 年数に応じた木の成長 ＋ 季節ごとの葉の茂り具合（夏に膨らみ、冬に縮む呼吸感）を反映
            ApplyStagedGrowthMorph(continuousYear, currentCanopyMul);

            // 3. アナログ時計の2本の針を回転（短針：30年時計、長針：1年ごとに1周する四季時計）
            if (clockHandTransform != null)
            {
                float yearAngle = (continuousYear / 30f) * 360f;
                clockHandTransform.localRotation = Quaternion.Euler(0f, -yearAngle, 0f);
            }
            if (seasonHandTransform != null)
            {
                float seasonAngle = yearProgress * 360f;
                seasonHandTransform.localRotation = Quaternion.Euler(0f, -seasonAngle, 0f);
            }

            // 4. デジタルビルボード表示の更新
            UpdateClockLabels(currentYear, targetYears, currentAge, seasonNames[sIdx], foliageColors[sIdx], stageLabel);

            yield return null;
        }

        // 30年目完了時は華やかな春（満開＋黄金の果実）でフィニッシュ！
        Color finalColor = (targetYears >= 30) ? colorSpring : colorWinter;
        string finalSeasonStr = (targetYears >= 30) ? "春・桜満開" : "冬・雪化粧";
        SetMatColor(foliageMaterial, finalColor);
        ApplyStagedGrowthMorph(targetYears, (targetYears >= 30) ? 1.12f : 0.85f);

        if (clockHandTransform != null)
        {
            clockHandTransform.localRotation = Quaternion.Euler(0f, -(targetYears / 30f) * 360f, 0f);
        }
        if (seasonHandTransform != null)
        {
            seasonHandTransform.localRotation = Quaternion.identity;
        }
        UpdateClockLabels(currentYear, targetYears, currentAge, finalSeasonStr, finalColor, stageLabel);

        currentDisplayedYears = targetYears;
        yearCycleRoutine = null;
    }

    void UpdateClockLabels(int calendarYear, int elapsedYears, int age, string seasonLabel, Color seasonColor, string stageLabel)
    {
        string colorHex = ColorUtility.ToHtmlStringRGB(seasonColor);
        if (yearHeaderText != null)
        {
            yearHeaderText.text = $"{calendarYear}年  <color=#{colorHex}><b>【{seasonLabel}】</b></color>";
        }
        if (yearMainText != null)
        {
            yearMainText.text = elapsedYears == 0
                ? $"<color=#{colorHex}><b>スタート (0年目)</b></color>"
                : $"<color=#{colorHex}><b>{elapsedYears}年目</b></color> <size=24>({age}歳)</size>";
        }
        if (stageSubText != null)
        {
            stageSubText.text = stageLabel;
        }
    }

    string GetGrowthStageLabel(int years)
    {
        if (years == 0) return "スタート: 種・双葉の芽吹き";
        if (years <= 8) return "第1段階: 若木の成長";
        if (years < 20) return "第2段階: 枝広がる成木";
        return "第3段階: 黄金の実る大樹";
    }

    /// <summary>
    /// 1年目からすぐに「葉のついたかわいい木」を表示して木の色変化が最初からハッキリ見えるようにし、
    /// 年数（1〜30年）とともに幹・枝・葉が大きく育ち、季節ごとに葉が膨らんだり縮んだりする
    /// </summary>
    void ApplyStagedGrowthMorph(float continuousYears, float seasonalCanopyMultiplier = 1.0f)
    {
        // 1. 双葉は 0年目（スタート待機時〜0.3年目）だけ表示し、1年目からは木を主役にする
        if (sproutGroup != null)
        {
            if (continuousYears < 0.3f)
            {
                sproutGroup.SetActive(true);
                sproutGroup.transform.localScale = Vector3.one * 1.3f;
            }
            else
            {
                sproutGroup.SetActive(false);
            }
        }

        // 2. 幹と全体スケール（1年目からすぐに登場し、最初から色変化がしっかり見える大きさ0.58倍〜30年目の1.32倍まで成長！）
        if (trunkContainer != null)
        {
            if (continuousYears < 0.15f)
            {
                trunkContainer.SetActive(false);
            }
            else
            {
                trunkContainer.SetActive(true);
                float treeT = Mathf.Clamp01(continuousYears / 30.0f);
                float scaleXZ = Mathf.Lerp(0.58f, 1.32f, Mathf.SmoothStep(0f, 1f, treeT));
                float scaleY  = Mathf.Lerp(0.62f, 1.30f, Mathf.SmoothStep(0f, 1f, treeT));
                trunkContainer.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
            }
        }

        // 3. 側枝の展開
        if (branchGroup != null)
        {
            float branchT = Mathf.Clamp01((continuousYears - 1.0f) / 10.0f);
            float bScale = Mathf.Lerp(0.55f, 1.0f, Mathf.SmoothStep(0f, 1f, branchT));
            branchGroup.transform.localScale = new Vector3(bScale, bScale, bScale);
        }

        // 4. 葉クラスタのボリューム（1年目からしっかり大きく表示＋季節ごとの茂り具合で春・夏は大きく膨らみ、冬はキュッと縮む！）
        if (canopyContainer != null)
        {
            float canopyT = Mathf.Clamp01(continuousYears / 25.0f);
            float baseCanopyScale = Mathf.Lerp(0.75f, 1.18f, Mathf.SmoothStep(0f, 1f, canopyT));
            float finalCanopyScale = baseCanopyScale * seasonalCanopyMultiplier;
            canopyContainer.transform.localScale = new Vector3(finalCanopyScale, finalCanopyScale, finalCanopyScale);
        }

        // 5. 20年目以降に「黄金の果実（複利の果実）」が次々と実る
        if (goldenFruitsGroup != null)
        {
            if (continuousYears < 19.5f)
            {
                goldenFruitsGroup.SetActive(false);
            }
            else
            {
                goldenFruitsGroup.SetActive(true);
                int fruitCount = goldenFruitTransforms.Count;
                for (int i = 0; i < fruitCount; i++)
                {
                    float appearYear = 19.8f + i * 0.9f;
                    float fProgress = Mathf.Clamp01((continuousYears - appearYear) / 1.2f);
                    float fScale = Mathf.SmoothStep(0f, 0.025f, fProgress);
                    goldenFruitTransforms[i].localScale = new Vector3(fScale, fScale, fScale);
                }
            }
        }
    }

    /// <summary>
    /// 手動スライダー操作や＋1年/－1年ボタン操作でも、木と鉢が常に表示され、年数に応じた季節と成長がリアルタイムに反映される
    /// </summary>
    public void UpdateTimePlanter(int years, int startYear = 2026, int startAge = 20, bool immediate = false)
    {
        EnsurePlanterBuilt();
        if (!isVisible) SetPlanterVisible(true, false);

        int clampedYears = Mathf.Clamp(years, 0, 30);
        int currentYear = startYear + clampedYears;
        int currentAge = startAge + clampedYears;

        if (yearCycleRoutine != null)
        {
            StopCoroutine(yearCycleRoutine);
            yearCycleRoutine = null;
        }

        string[] seasonNames = { "春・桜満開", "夏・深緑", "秋・紅葉", "冬・雪化粧" };
        Color[] foliageColors = { colorSpring, colorSummer, colorAutumn, colorWinter };
        float[] seasonalCanopyMultipliers = { 1.05f, 1.18f, 1.00f, 0.78f };

        int sIdx = (clampedYears == 0 || clampedYears == 30) ? 0 : ((clampedYears - 1) % 4);

        Color seasonColor = (clampedYears == 0) ? colorSprout : foliageColors[sIdx];
        float canopyMul   = (clampedYears == 0) ? 1.0f : seasonalCanopyMultipliers[sIdx];
        string seasonStr  = (clampedYears == 0) ? "春・芽吹き" : seasonNames[sIdx];

        ApplyStagedGrowthMorph(clampedYears, canopyMul);

        SetMatColor(foliageMaterial, seasonColor);

        if (clockHandTransform != null)
        {
            clockHandTransform.localRotation = Quaternion.Euler(0f, -(clampedYears / 30f) * 360f, 0f);
        }
        if (seasonHandTransform != null)
        {
            seasonHandTransform.localRotation = Quaternion.Euler(0f, -sIdx * 90f, 0f);
        }

        string stageLabel = GetGrowthStageLabel(clampedYears);
        UpdateClockLabels(currentYear, clampedYears, currentAge, seasonStr, seasonColor, stageLabel);

        currentDisplayedYears = clampedYears;
    }
}
