using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 現実世界の机の上に並列（左:元本、右:増えたお金）でピシッとお札の山を出現・更新する高速スポウナー
/// - 架空の机は生成せず、現実世界の机の上面に直接接地
/// - お札の束を遮る3D看板は置かず、純粋なお札の見た目と量感だけを際立たせる
/// </summary>
public class MoneySpawner : MonoBehaviour
{
    [Header("Prefab & Settings")]
    public GameObject moneyPrefab;

    // 寸法定数 (メートル)
    public const float BILL_WIDTH = 0.16f;           // 幅 16cm (X)
    public const float BILL_DEPTH = 0.08f;           // 奥行 8cm (Z)
    public const float BUNDLE_HEIGHT = 0.01f;        // 100万円束(100枚)の厚み: 1cm (0.01m) (Y)
    public const float SINGLE_BILL_HEIGHT = 0.0001f; // 1万円札(1枚)の厚み: 0.1mm (0.0001m) (Y)

    private List<GameObject> spawnedMoneyList = new List<GameObject>();
    private bool isPoolWarmedUp = false;

    // 最新の計算状態キャッシュ（机の位置変更時の即座再描画用）
    private long cachedPrincipal = 6_000_000;
    private long cachedNetProfit = 2_160_000;
    private long cachedTaxAmount = 550_000;
    private bool cachedIsNisaMode = true;
    private bool cachedIsBankMode = false;

    public enum LayerType
    {
        Principal, // 第1層（元本分）：通常色（ピュアホワイト）
        NetProfit, // 第2層（手取り複利分）：黄金色（ゴールド）
        Tax        // 第3層（税金分）：NISAならエメラルドグリーン、課税なら警告レッド
    }

    private struct LayeredItem
    {
        public float height;
        public LayerType layer;
        public long amount;
    }

    // レイヤー別共有マテリアル
    private Material principalMaterial;
    private Material netProfitMaterial;
    private Material taxNisaMaterial;
    private Material taxTaxableMaterial;

    void Awake()
    {
        EnsurePrefab();
        EnsureMaterials();
        WarmupPool(100); // 100束（1億円分）を事前プールし、スライダー移動時のInstantiateを完全排除

        // もし架空の机が残っていれば破棄
        var vDesk = GameObject.Find("VirtualDesk");
        if (vDesk != null) Destroy(vDesk);
        var deskMgr = GameObject.Find("DeskManager");
        if (deskMgr != null) Destroy(deskMgr);
    }

    void Start()
    {
        WarmupPool(100);
    }

    void EnsurePrefab()
    {
        if (moneyPrefab == null)
        {
            moneyPrefab = Resources.Load<GameObject>("Money");
#if UNITY_EDITOR
            if (moneyPrefab == null)
            {
                moneyPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Money.prefab");
            }
#endif
        }
    }

    void EnsureMaterials()
    {
        if (principalMaterial != null) return;

        EnsurePrefab();
        Material baseMat = null;
        if (moneyPrefab != null)
        {
            var mr = moneyPrefab.GetComponent<Renderer>();
            if (mr != null) baseMat = mr.sharedMaterial;
        }

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // 1. 元本用 (自然な白・通常)
        principalMaterial = baseMat != null ? new Material(baseMat) : new Material(litShader);
        principalMaterial.name = "Mat_Principal_Optimized";
        principalMaterial.SetColor("_BaseColor", Color.white);
        principalMaterial.SetColor("_Color", Color.white);
        principalMaterial.DisableKeyword("_EMISSION");

        // 2. 複利用 (淡く上品なシャンパンゴールド・紙幣テクスチャのリアルな質感を活かす)
        netProfitMaterial = baseMat != null ? new Material(baseMat) : new Material(litShader);
        netProfitMaterial.name = "Mat_NetProfit_Optimized";
        netProfitMaterial.SetColor("_BaseColor", new Color(1.0f, 0.94f, 0.74f, 1.0f));
        netProfitMaterial.SetColor("_Color", new Color(1.0f, 0.94f, 0.74f, 1.0f));
        netProfitMaterial.DisableKeyword("_EMISSION");

        // 3. 税金用（NISA非課税：淡く自然なペールグリーン・紙幣のディテールを活かす）
        taxNisaMaterial = baseMat != null ? new Material(baseMat) : new Material(litShader);
        taxNisaMaterial.name = "Mat_Tax_Nisa_Optimized";
        taxNisaMaterial.SetColor("_BaseColor", new Color(0.80f, 0.96f, 0.84f, 1.0f));
        taxNisaMaterial.SetColor("_Color", new Color(0.80f, 0.96f, 0.84f, 1.0f));
        taxNisaMaterial.DisableKeyword("_EMISSION");

        // 4. 税金用（課税口座：落ち着いた淡いレッド）
        taxTaxableMaterial = baseMat != null ? new Material(baseMat) : new Material(litShader);
        taxTaxableMaterial.name = "Mat_Tax_Taxable_Optimized";
        taxTaxableMaterial.SetColor("_BaseColor", new Color(1.0f, 0.72f, 0.72f, 1.0f));
        taxTaxableMaterial.SetColor("_Color", new Color(1.0f, 0.72f, 0.72f, 1.0f));
        taxTaxableMaterial.DisableKeyword("_EMISSION");
    }

    /// <summary>
    /// オブジェクトプールを事前にインスタンス化（スライダー移動時のヒッチ・カクツキを完全防止）
    /// </summary>
    public void WarmupPool(int count)
    {
        if (isPoolWarmedUp || moneyPrefab == null) return;

        EnsureMaterials();
        Vector3 basePos = GetDeskSpawnBase();

        for (int i = 0; i < count; i++)
        {
            GameObject obj = Instantiate(moneyPrefab, basePos, Quaternion.identity, transform);
            obj.name = $"MoneyPool_{i}";
            obj.transform.localScale = new Vector3(BILL_WIDTH, BUNDLE_HEIGHT, BILL_DEPTH);

            SetupGrabbableBundle(obj);

            obj.SetActive(false);
            spawnedMoneyList.Add(obj);
        }

        isPoolWarmedUp = true;
    }

    /// <summary>
    /// 札束1塊（100万円束など）を手で直接持てるように Collider / Rigidbody / OVRGrabbable を設定
    /// </summary>
    void SetupGrabbableBundle(GameObject obj)
    {
        if (obj == null) return;

        // 1. Rigidbody設定（机の上で崩れないよう通常はKinematic、手で掴んで離した時はそのまま空間または机に置ける）
        var rb = obj.GetComponent<Rigidbody>();
        if (rb == null) rb = obj.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // 2. BoxCollider設定（手で掴めるように有効化。薄いお札でも掴みやすいよう最小判定厚みを確保）
        var col = obj.GetComponent<BoxCollider>();
        if (col == null) col = obj.AddComponent<BoxCollider>();
        col.enabled = true;
        col.isTrigger = false;

        // 3. OVRGrabbable設定（両手どちらのコントローラーでも一塊ずつ持てるようにする）
        var grabbable = obj.GetComponent<OVRGrabbable>();
        if (grabbable == null) grabbable = obj.AddComponent<OVRGrabbable>();
        grabbable.enabled = true;
    }

    /// <summary>
    /// 現実世界の机の上面の中心座標を取得
    /// </summary>
    public Vector3 GetDeskSpawnBase()
    {
        if (RealWorldDeskManager.Instance != null)
        {
            return RealWorldDeskManager.Instance.deskSurfacePosition;
        }
        return new Vector3(0f, 0.70f, 0.75f);
    }

    /// <summary>
    /// 現実の机の位置が更新された時に呼ばれ、お札の山を即座に再配置
    /// </summary>
    public void RefreshDeskPosition(Vector3 newDeskPos)
    {
        transform.position = newDeskPos;
        UpdateCompoundStack(cachedPrincipal, cachedNetProfit, cachedTaxAmount, cachedIsNisaMode);
    }

    public void SetBankMode(bool isBankMode)
    {
        cachedIsBankMode = isBankMode;
    }

    /// <summary>
    /// メインスポーンメソッド（3ゾーン並列配置）
    /// </summary>
    public void SpawnLayeredNisaStack(long principal, long netProfit, long taxAmount, bool isNisaMode)
    {
        UpdateCompoundStack(principal, netProfit, taxAmount, isNisaMode);
    }

    /// <summary>
    /// 現実の机の上に並列（左:元本、右:増えたお金[複利利益＋税金分を一体で積み上げ]）でお札の束をリアルタイムに更新
    /// - NISAモード時: 増えたお金（手取り利益＋非課税分）をすべて一緒に金色で表示し、どれだけ増えたかの塊感を最大化
    /// - 特定口座モード時: 同じ山の中で、特定口座で引かれる税金部分だけを赤色で表示
    /// </summary>
    public void UpdateCompoundStack(long principal, long netProfit, long taxAmount, bool isNisaMode = true)
    {
        cachedPrincipal = principal;
        cachedNetProfit = netProfit;
        cachedTaxAmount = taxAmount;
        cachedIsNisaMode = isNisaMode;

        EnsurePrefab();
        if (moneyPrefab == null) return;

        EnsureMaterials();

        Vector3 deskCenter = GetDeskSpawnBase();
        float surfaceY = deskCenter.y;

        List<LayeredItem> principalItems = new List<LayeredItem>();
        List<LayeredItem> profitAndTaxItems = new List<LayeredItem>();

        AddLayerItems(principalItems, principal, LayerType.Principal);

        // 増えているお金（手取り複利利益 ＋ 税金相当分）を一つの同じ塊・山にまとめて追加
        // NISAの時は両方とも金色（TaxもApplyLayerVisualで金色マテリアル）になり、
        // 特定口座ボタンを押した時だけ、上のTax部分がそのまま赤色に変わる！
        AddLayerItems(profitAndTaxItems, netProfit, LayerType.NetProfit);
        AddLayerItems(profitAndTaxItems, taxAmount, LayerType.Tax);

        int totalNeeded = principalItems.Count + profitAndTaxItems.Count;
        while (spawnedMoneyList.Count < totalNeeded)
        {
            GameObject newObj = Instantiate(moneyPrefab, deskCenter, Quaternion.identity, transform);
            newObj.transform.localScale = new Vector3(BILL_WIDTH, BUNDLE_HEIGHT, BILL_DEPTH);
            SetupGrabbableBundle(newObj);
            newObj.SetActive(false);
            spawnedMoneyList.Add(newObj);
        }

        int objIndex = 0;

        // 1. 左ゾーン: 積立元本 (中央手前を主役ステージとして、すぐ左へ1,000万円ブロックを展開)
        // 操作パネル（Z: +0.30m）のずっと手前（Z: +0.02m）を1列目とし、2列目はさらに手前（Z: -0.08m）へ展開
        Vector3 pZoneBase = deskCenter + new Vector3(-0.11f, 0f, 0.02f);
        float pMaxHeight = LayoutBlockItems(principalItems, pZoneBase, surfaceY, isNisaMode, ref objIndex, -1);

        // 2. 右ゾーン: 増えたお金（中央すぐ右から1,000万円ブロックを展開。一番目立つど真ん中〜やや右の特等席！）
        Vector3 prZoneBase = deskCenter + new Vector3(0.09f, 0f, 0.02f);
        float prMaxHeight = LayoutBlockItems(profitAndTaxItems, prZoneBase, surfaceY, isNisaMode, ref objIndex, 1);

        // 残りのプールオブジェクトを非アクティブ化
        for (int i = objIndex; i < spawnedMoneyList.Count; i++)
        {
            if (spawnedMoneyList[i] != null && spawnedMoneyList[i].activeSelf)
            {
                spawnedMoneyList[i].SetActive(false);
            }
        }
    }

    /// <summary>
    /// 1,000万円（10束＝高さ10cm）を1つのまとまり（1ブロック）として、
    /// 操作盤の奥に隠れないよう「横方向（左右）＋手前（最大2列）＋上（2階建て）」に整然と並べる。
    /// 一目で「1,000万円の塊がいくつあるか」を数えやすく、かつ操作盤の目の前で大迫力に見える配置！
    /// </summary>
    /// <param name="expandDirX">-1: 左方向へ展開（元本用）, +1: 右方向へ展開（増えたお金用）</param>
    float LayoutBlockItems(List<LayeredItem> items, Vector3 zoneBase, float surfaceY, bool isNisaMode, ref int objIndex, int expandDirX)
    {
        if (items.Count == 0) return 0f;

        const int BUNDLES_PER_10M_BLOCK = 10; // 10束（高さ10cm）＝ 1,000万円の塊
        const int MAX_COLS_X = 3;             // 横に3ブロック（3,000万円分）並べる
        const int MAX_ROWS_Z = 2;             // 前後は手前側へ最大2列まで（操作盤の奥には絶対行かない）
        const int BLOCKS_PER_TIER = MAX_COLS_X * MAX_ROWS_Z; // 1段あたり6ブロック（6,000万円分）、それ以上は2段目へ積む

        float blockStepX = BILL_WIDTH + 0.022f;  // 1,000万円ブロックごとの横間隔（約2.2cmの隙間）
        float blockStepZ = BILL_DEPTH + 0.020f;  // 前後の列間隔（約2.0cmの隙間）
        float tierStepY = (BUNDLES_PER_10M_BLOCK * BUNDLE_HEIGHT) + 0.012f; // 2階建てにする際の段差

        float maxHeight = 0f;
        float currentBlockCumulativeHeight = 0f;

        for (int i = 0; i < items.Count; i++)
        {
            int blockIndex = i / BUNDLES_PER_10M_BLOCK; // 何個目の「1,000万円ブロック」か
            int levelIndex = i % BUNDLES_PER_10M_BLOCK; // 1,000万円ブロック内の何段目（0〜9）か

            if (levelIndex == 0)
            {
                currentBlockCumulativeHeight = 0f;
            }

            // 1,000万円ブロックの配置グリッド計算（横 → 手前 → 上の順）
            int tier = blockIndex / BLOCKS_PER_TIER;
            int rem = blockIndex % BLOCKS_PER_TIER;
            int rowZ = rem / MAX_COLS_X; // 0: 基準列, 1: 手前列
            int colX = rem % MAX_COLS_X; // 0, 1, 2: 横方向

            float itemHeight = items[i].height;
            float baseBlockY = surfaceY + (tier * tierStepY);
            float currentY = baseBlockY + currentBlockCumulativeHeight + (itemHeight * 0.5f);
            currentBlockCumulativeHeight += itemHeight;

            float offsetX = expandDirX * colX * blockStepX;
            // 奥（+Z）ではなく手前（-Z）に2列目を展開することで、操作盤の後ろに回り込むのを完全に防止
            float offsetZ = -rowZ * blockStepZ;

            Vector3 targetPos = new Vector3(zoneBase.x + offsetX, currentY, zoneBase.z + offsetZ);

            if (currentY > maxHeight) maxHeight = currentY;

            GameObject obj = spawnedMoneyList[objIndex++];

            // プレイヤーが現在コントローラーまたは素手で掴んでいる最中の塊は、手から無理やり剥がさずそのまま持たせておく
            var grabbable = obj.GetComponent<OVRGrabbable>();
            bool isCurrentlyGrabbed = (grabbable != null && grabbable.isGrabbed) || BareHandMoneyGrabber.IsObjectHeldByAnyHand(obj);

            if (!isCurrentlyGrabbed)
            {
                if (obj.transform.parent != transform)
                {
                    obj.transform.SetParent(transform, true);
                }
                var rb = obj.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
                }
                obj.transform.position = targetPos;
                obj.transform.rotation = Quaternion.identity;
            }

            obj.transform.localScale = new Vector3(BILL_WIDTH, itemHeight, BILL_DEPTH);

            // 100万円未満の薄いお札（0.1mm等）でも手で掴みやすいようにBoxColliderのYサイズを補正
            var boxCol = obj.GetComponent<BoxCollider>();
            if (boxCol != null)
            {
                boxCol.enabled = true;
                float minGrabHeight = Mathf.Max(1.0f, 0.008f / Mathf.Max(itemHeight, 0.0001f));
                boxCol.size = new Vector3(1.0f, minGrabHeight, 1.0f);
            }

            // 掴んだ際に「元本/複利利益/税金」を識別できるようにメタデータを更新
            var bundleInfo = obj.GetComponent<MoneyBundleInfo>();
            if (bundleInfo == null) bundleInfo = obj.AddComponent<MoneyBundleInfo>();
            bundleInfo.layerType = items[i].layer;
            bundleInfo.amount = items[i].amount;
            bundleInfo.isNisaMode = isNisaMode;

            ApplyLayerVisual(obj, items[i].layer, isNisaMode);

            if (!obj.activeSelf) obj.SetActive(true);
        }

        return maxHeight;
    }

    void AddLayerItems(List<LayeredItem> targetList, long amount, LayerType layer)
    {
        if (amount <= 0) return;

        long bundleCount = amount / 1_000_000;
        long remainder = amount % 1_000_000;

        for (int i = 0; i < bundleCount; i++)
        {
            targetList.Add(new LayeredItem
            {
                height = BUNDLE_HEIGHT,
                layer = layer,
                amount = 1_000_000
            });
        }

        if (remainder >= 10_000)
        {
            long billCount = remainder / 10_000;
            float remainderHeight = billCount * SINGLE_BILL_HEIGHT; // 1万円につき0.1mm (0.0001m)

            targetList.Add(new LayeredItem
            {
                height = remainderHeight,
                layer = layer,
                amount = remainder
            });
        }
    }

    public void ApplyLayerVisual(GameObject money, LayerType layer, bool isNisaMode = true)
    {
        if (money == null) return;
        Renderer rend = money.GetComponent<Renderer>();
        if (rend == null) return;

        EnsureMaterials();

        Material targetMat = principalMaterial;
        switch (layer)
        {
            case LayerType.Principal:
                targetMat = principalMaterial;
                break;
            case LayerType.NetProfit:
                targetMat = netProfitMaterial;
                break;
            case LayerType.Tax:
                // NISA口座の時は別枠の緑色ではなく、増えたお金として一緒に金色で表示！
                // 特定口座ボタンを押した時だけ、特定口座で引かれる税金部分を赤色で表示する
                targetMat = isNisaMode ? netProfitMaterial : taxTaxableMaterial;
                break;
        }

        if (rend.sharedMaterial != targetMat)
        {
            rend.sharedMaterial = targetMat;
        }
    }

    public void ClearSpawnedMoney()
    {
        foreach (var obj in spawnedMoneyList)
        {
            if (obj != null && obj.activeSelf)
            {
                obj.SetActive(false);
            }
        }
    }

    public void SpawnMoney(long amount, bool isStacked = true)
    {
        var result = NisaCompoundCalculator.Calculate(50_000, 0.05, 10);
        SpawnLayeredNisaStack(result.PrincipalAmount, result.NetProfitAmount, result.TaxAmount, true);
    }
}

/// <summary>
/// 各札束オブジェクトに付与されるメタデータ（元本 / 複利利益 / 税金 の識別用）
/// </summary>
public class MoneyBundleInfo : MonoBehaviour
{
    public MoneySpawner.LayerType layerType;
    public long amount;
    public bool isNisaMode;
}