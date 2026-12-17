using UnityEngine;

/// <summary>
/// 旧DeskController（架空の机コントローラー）の非推奨互換クラス。
/// パススルーMR環境では架空の机オブジェクト（VirtualDesk）を生成せず、
/// 現実世界の机の上面（RealWorldDeskManager）の位置を返します。
/// </summary>
public class DeskController : MonoBehaviour
{
    public float deskHeight = 0.72f;
    public float deskDistance = 0.75f;

    public float SurfaceY
    {
        get
        {
            if (RealWorldDeskManager.Instance != null)
                return RealWorldDeskManager.Instance.deskSurfacePosition.y;
            return deskHeight;
        }
    }

    public Vector3 DeskCenter
    {
        get
        {
            if (RealWorldDeskManager.Instance != null)
                return RealWorldDeskManager.Instance.deskSurfacePosition;
            return new Vector3(0f, deskHeight, deskDistance);
        }
    }

    void Awake()
    {
        // 既存のVirtualDeskが残っていれば確実に削除
        var existing = GameObject.Find("VirtualDesk");
        if (existing != null) Destroy(existing);
    }

    public void EnsureDeskBuilt()
    {
        // 架空の机（バーチャルデスク）は生成しない
        var existing = GameObject.Find("VirtualDesk");
        if (existing != null) Destroy(existing);
    }
}
