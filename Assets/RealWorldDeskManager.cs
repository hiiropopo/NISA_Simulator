using UnityEngine;
using System.Collections.Generic;
#if META_XR_SDK_CORE || META_MRUK
using Meta.XR.MRUtilityKit;
#endif

/// <summary>
/// 現実世界の机（Meta Quest MRパススルー環境の実際のデスク）を検出し、
/// その天板上面にお札の山・四季の樹木・操作パネルを正確に配置・スナップするマネージャー。
/// バーチャルな架空の机は表示せず、現実の机の上に直接お金を出現させます。
/// また、コントローラーで現実の机を指してクリックすれば、いつでもその位置に再配置可能です。
/// </summary>
public class RealWorldDeskManager : MonoBehaviour
{
    public static RealWorldDeskManager Instance { get; private set; }

    [Header("Detected Real-World Desk")]
    public Vector3 deskSurfacePosition = new Vector3(0f, 0.72f, 0.75f); // 現実の机の上面位置
    public bool isDeskDetected = false;

    [Header("UI Panel Offset (操作盤の配置オフセット)")]
    public Vector3 canvasOffset = new Vector3(0f, 0.50f, 0.55f); // お札の変化を操作しながら同時に見渡せる距離・高さ
    public float canvasTiltX = 10f;

    [Header("References to Reposition")]
    public MoneySpawner moneySpawner;
    public TimePlanterController timePlanter;
    public Transform moneyCanvasTransform;

    void Awake()
    {
        Instance = this;

        // もし架空のVirtualDeskが残っていれば即座に削除
        var vDesk = GameObject.Find("VirtualDesk");
        if (vDesk != null) Destroy(vDesk);
    }

    void Start()
    {
        FindReferences();
        TryDetectRealWorldDesk();
    }

    void FindReferences()
    {
        if (moneySpawner == null) moneySpawner = FindFirstObjectByType<MoneySpawner>();
        if (timePlanter == null)
        {
            timePlanter = FindFirstObjectByType<TimePlanterController>();
            if (timePlanter == null)
            {
                GameObject tpGo = new GameObject("TimePlanterController");
                timePlanter = tpGo.AddComponent<TimePlanterController>();
            }
        }
        if (moneyCanvasTransform == null)
        {
            var canvas = GameObject.Find("MoneyCanvas");
            if (canvas != null) moneyCanvasTransform = canvas.transform;
        }
    }

    void Update()
    {
        // まだ現実の机が未検出なら定期的に探索
        if (!isDeskDetected && Time.frameCount % 60 == 0)
        {
            TryDetectRealWorldDesk();
        }
    }

    /// <summary>
    /// MRUKの家具アンカー（TABLE）または下向きRaycastで現実の机の上面を検出
    /// </summary>
    public bool TryDetectRealWorldDesk()
    {
        FindReferences();

        // 1. 下向きRaycastで現実世界の机のコライダー（MRUK SceneMesh / Table）を探索
        // プレイヤーの視界の前方（Z = 0.5m〜1.2m, Y = 0.5m〜1.0m）の現実の表面
        Vector3 playerPos = Vector3.zero;
        var cam = Camera.main;
        if (cam != null) playerPos = cam.transform.position;

        Vector3 rayOrigin = playerPos + (cam != null ? cam.transform.forward * 0.75f : Vector3.forward * 0.75f) + Vector3.up * 0.4f;
        RaycastHit hit;

        // レイヤーマスク: UIとIgnoreRaycastを除外して現実の環境メッシュを探す
        int layerMask = ~((1 << LayerMask.NameToLayer("UI")) | (1 << 2));

        if (Physics.Raycast(rayOrigin, Vector3.down, out hit, 1.8f, layerMask))
        {
            // 床（Y < 0.2m）ではなく、机の高さ（Y: 0.4m〜1.1m）であれば現実の机と判定！
            if (hit.point.y >= 0.35f && hit.point.y <= 1.15f)
            {
                SetDeskSurfacePosition(hit.point);
                isDeskDetected = true;
                Debug.Log($"[RealWorldDeskManager] ★ 現実世界の机をRaycastで検出しました: Y={hit.point.y:F2}m, Pos={hit.point}");
                return true;
            }
        }

        // 2. まだ検出できない場合、一般的な机の人間工学標準位置 (Y: 0.70m, Z: 0.75m) を暫定適用
        if (!isDeskDetected)
        {
            SetDeskSurfacePosition(new Vector3(0f, 0.70f, 0.75f));
        }

        return isDeskDetected;
    }

    /// <summary>
    /// 現実世界の机の上面位置を確定し、札束・樹木・UIをすべて机の上にアライン
    /// </summary>
    public void SetDeskSurfacePosition(Vector3 surfacePos)
    {
        deskSurfacePosition = surfacePos;
        FindReferences();

        // 1. お札の山（MoneySpawner）を机の中央〜手前（主役の位置）に配置
        if (moneySpawner != null)
        {
            moneySpawner.transform.position = deskSurfacePosition;
            // 最新データで机の上に再スタック
            moneySpawner.RefreshDeskPosition(deskSurfacePosition);
        }

        // 2. 四季の樹木＆時計（TimePlanter）を机の右サイド（お札や操作盤と一切被らない位置）に配置
        if (timePlanter != null)
        {
            Vector3 treePos = deskSurfacePosition + timePlanter.deskOffset;
            timePlanter.SetTreePosition(treePos);
        }

        // 3. 操作パネル（MoneyCanvas）を机の奥（+55cm）・高め（+50cm）に浮かべて、操作しながら手前のお札の変化を同時に見渡せるように配置
        if (moneyCanvasTransform != null)
        {
            moneyCanvasTransform.position = deskSurfacePosition + canvasOffset;
            moneyCanvasTransform.rotation = Quaternion.Euler(canvasTiltX, 0f, 0f);
        }
    }

    /// <summary>
    /// コントローラーで現実の机を指してワンタップした時に、その地点を机として即座に指定
    /// </summary>
    public void SnapToRaycastPoint(Vector3 hitPoint)
    {
        SetDeskSurfacePosition(hitPoint);
        isDeskDetected = true;
        Debug.Log($"[RealWorldDeskManager] 手動で現実の机の位置を設定しました: {hitPoint}");
    }
}
