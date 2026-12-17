using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// 素手（ハンドトラッキング）でもコントローラーでも、お金のブロックを1塊ずつ直感的に掴んで持てるグラバー
/// - 素手の親指と人差し指のピンチ（つまむ動作）、または手を握る（グラブ動作）でお札の1塊を掴める
/// - コントローラーの中指グリップトリガーでも同様に1塊ずつ掴める
/// - 右手・左手の両方に対応
/// </summary>
public class BareHandMoneyGrabber : MonoBehaviour
{
    public bool isRightHand = true;

    [Header("Grab Settings")]
    public float grabRadius = 0.09f; // 9cm以内のお札の塊をキャッチ

    // 現在この手で掴んでいるお札の塊
    private OVRGrabbable heldGrabbable = null;
    private Rigidbody heldRigidbody = null;
    private Transform originalParent = null;

    // 素手トラッキング・OVRGrabber参照
    private OVRHand ovrHand = null;
    private OVRSkeleton ovrSkeleton = null;
    private OVRGrabber ovrGrabber = null;
    private OVRGrabbable trackedOvrGrabbable = null;

    private bool wasGrabbing = false;
    private float grabStartTime = 0f;

    public bool IsHoldingMoney => heldGrabbable != null || trackedOvrGrabbable != null;

    public void Setup(bool rightHand)
    {
        isRightHand = rightHand;
        ovrHand = GetComponentInChildren<OVRHand>(true);
        ovrSkeleton = GetComponentInChildren<OVRSkeleton>(true);
        ovrGrabber = GetComponent<OVRGrabber>() ?? GetComponentInChildren<OVRGrabber>(true);
    }

    void Update()
    {
        if (ovrHand == null) ovrHand = GetComponentInChildren<OVRHand>(true);
        if (ovrSkeleton == null) ovrSkeleton = GetComponentInChildren<OVRSkeleton>(true);
        if (ovrGrabber == null) ovrGrabber = GetComponent<OVRGrabber>() ?? GetComponentInChildren<OVRGrabber>(true);

        // 同じ手の OVRGrabber（コントローラー物理グラブ）による掴み・離しの追跡
        SyncOvrGrabberState();

        Vector3 grabCenter = GetGrabCenterPosition();
        bool isGrabbingNow = CheckGrabInput();

        if (!wasGrabbing && isGrabbingNow)
        {
            TryGrabNearestBundle(grabCenter);
        }
        else if (wasGrabbing && !isGrabbingNow)
        {
            ReleaseHeldBundle();
        }

        wasGrabbing = isGrabbingNow;
    }

    void SyncOvrGrabberState()
    {
        if (heldGrabbable != null) return;

        OVRGrabbable currentOvr = (ovrGrabber != null) ? ovrGrabber.grabbedObject : null;
        if (currentOvr == trackedOvrGrabbable) return;

        if (trackedOvrGrabbable != null)
        {
            EndTrackedOvrGrab();
        }
        if (currentOvr != null)
        {
            trackedOvrGrabbable = currentOvr;
            BeginGrabFeedback(currentOvr);
        }
    }

    void BeginGrabFeedback(OVRGrabbable target)
    {
        if (target == null) return;
        grabStartTime = Time.time;
        var bundleInfo = target.GetComponent<MoneyBundleInfo>();
        NisaFeedbackManager.EnsureInstance().PlayMoneyGrab(isRightHand);
        NisaExperimentLogger.EnsureInstance().RecordMoneyGrabStart(bundleInfo);
        NisaOnboardingGuide.NotifyMoneyGrabbedGlobal();
    }

    void EndTrackedOvrGrab()
    {
        if (trackedOvrGrabbable == null) return;
        float holdDuration = Mathf.Max(0f, Time.time - grabStartTime);
        trackedOvrGrabbable = null;
        NisaFeedbackManager.EnsureInstance().PlayMoneyRelease(isRightHand);
        NisaExperimentLogger.EnsureInstance().RecordMoneyGrabEnd(holdDuration);
    }

    OVRGrabbable GetActiveHeldGrabbable()
    {
        return heldGrabbable != null ? heldGrabbable : trackedOvrGrabbable;
    }

    void LateUpdate()
    {
        OVRGrabbable activeHeld = GetActiveHeldGrabbable();
        if (activeHeld != null && !activeHeld.gameObject.activeInHierarchy)
        {
            if (heldGrabbable != null) ReleaseHeldBundle();
            else EndTrackedOvrGrab();
        }
    }

    void OnDisable()
    {
        if (heldGrabbable != null) ReleaseHeldBundle();
        if (trackedOvrGrabbable != null) EndTrackedOvrGrab();
    }

    /// <summary>
    /// 素手（ピンチ位置・手のひら位置）またはコントローラーの掴み中心座標を取得
    /// </summary>
    public Vector3 GetGrabCenterPosition()
    {
        // 1. OVRSkeleton の人差し指先端と親指先端の中間点（ピンチ位置）
        if (ovrSkeleton != null && ovrSkeleton.IsDataValid && ovrSkeleton.Bones != null && ovrSkeleton.Bones.Count > 0)
        {
            Transform thumbTip = null;
            Transform indexTip = null;
            foreach (var b in ovrSkeleton.Bones)
            {
                if (b == null || b.Transform == null) continue;
                if (b.Id == OVRSkeleton.BoneId.Hand_ThumbTip) thumbTip = b.Transform;
                else if (b.Id == OVRSkeleton.BoneId.Hand_IndexTip) indexTip = b.Transform;
            }
            if (thumbTip != null && indexTip != null)
            {
                return (thumbTip.position + indexTip.position) * 0.5f;
            }
        }

        // 2. OVRHand の PointerPose または手のひら付近
        if (ovrHand != null && ovrHand.IsTracked)
        {
            return transform.position + transform.forward * 0.04f;
        }

        // 3. HandAnchor / ControllerAnchor の位置（素手・コントローラー共通）
        return transform.position + transform.forward * 0.03f;
    }

    /// <summary>
    /// 素手の「つまむ（ピンチ）」「握る（グラブ）」またはコントローラーのグリップ入力を判定
    /// </summary>
    bool CheckGrabInput()
    {
        var handCtrl = isRightHand ? OVRInput.Controller.RHand : OVRInput.Controller.LHand;
        var touchCtrl = isRightHand ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;

        // 1. OVRHand コンポーネントによる素手ピンチ検出
        if (ovrHand != null && ovrHand.IsTracked)
        {
            if (ovrHand.GetFingerIsPinching(OVRHand.HandFinger.Index) ||
                ovrHand.GetFingerIsPinching(OVRHand.HandFinger.Middle) ||
                ovrHand.GetFingerPinchStrength(OVRHand.HandFinger.Index) > 0.55f ||
                ovrHand.GetFingerPinchStrength(OVRHand.HandFinger.Middle) > 0.60f)
            {
                return true;
            }
        }

        // 2. OVRInput による素手（RHand / LHand）のピンチ検出
        // OVRHandプレハブがシーンに無くても、Questのハンドトラッキングが有効ならOVRInput経由で素手のピンチが取得可能！
        if (OVRInput.Get(OVRInput.Button.One, handCtrl) || // 人差し指ピンチ
            OVRInput.Get(OVRInput.Button.Two, handCtrl) || // 中指ピンチ
            OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, handCtrl) > 0.55f ||
            OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, handCtrl) > 0.55f)
        {
            return true;
        }

        // 3. OpenXR / UnityEngine.XR による素手ピンチ＆コントローラーグリップ検出
        XRNode node = isRightHand ? XRNode.RightHand : XRNode.LeftHand;
        UnityEngine.XR.InputDevice dev = InputDevices.GetDeviceAtXRNode(node);
        if (dev.isValid)
        {
            if (dev.TryGetFeatureValue(CommonUsages.grip, out float gripVal) && gripVal > 0.5f) return true;
            if (dev.TryGetFeatureValue(CommonUsages.gripButton, out bool gripBtn) && gripBtn) return true;
            // OpenXR Hand Interaction Profile では素手のピンチが trigger / primaryButton にも割り当てられる
            bool isControllerConnected = OVRInput.IsControllerConnected(touchCtrl);
            if (!isControllerConnected)
            {
                if (dev.TryGetFeatureValue(CommonUsages.trigger, out float pinchVal) && pinchVal > 0.55f) return true;
                if (dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool pinchBtn) && pinchBtn) return true;
                if (dev.TryGetFeatureValue(CommonUsages.primaryButton, out bool primBtn) && primBtn) return true;
            }
        }

        // 4. コントローラーの中指グリップトリガー検出
        float ctrlGrip = isRightHand
            ? Mathf.Max(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.RTouch), OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger))
            : Mathf.Max(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.LTouch), OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger));

        if (ctrlGrip > 0.5f) return true;

        return false;
    }

    void TryGrabNearestBundle(Vector3 center)
    {
        // OVRGrabber がすでに同じ手で何かを掴んでいる場合は二重処理しない
        if (ovrGrabber != null && ovrGrabber.grabbedObject != null) return;

        Collider[] hits = Physics.OverlapSphere(center, grabRadius);
        OVRGrabbable closest = null;
        float minDist = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            var col = hits[i];
            if (col == null || !col.gameObject.activeInHierarchy) continue;

            var grabbable = col.GetComponent<OVRGrabbable>() ?? col.GetComponentInParent<OVRGrabbable>();
            if (grabbable == null) continue;

            // 反対の手ですでに掴まれている場合はスキップ
            if (grabbable.isGrabbed) continue;

            float d = Vector3.Distance(center, col.ClosestPoint(center));
            if (d < minDist)
            {
                minDist = d;
                closest = grabbable;
            }
        }

        if (closest != null)
        {
            heldGrabbable = closest;
            heldRigidbody = closest.GetComponent<Rigidbody>();
            originalParent = closest.transform.parent;

            if (heldRigidbody != null)
            {
                heldRigidbody.isKinematic = true;
                heldRigidbody.useGravity = false;
            }

            // 手のアンカーの子にして、素手の動きにそのまま追従させる
            closest.transform.SetParent(transform, true);

            BeginGrabFeedback(closest);
        }
    }

    public void ReleaseHeldBundle()
    {
        if (heldGrabbable == null) return;

        float holdDuration = Mathf.Max(0f, Time.time - grabStartTime);

        // 元の親（MoneySpawner）に戻す（位置・角度は今の空間座標を維持）
        if (originalParent != null)
        {
            heldGrabbable.transform.SetParent(originalParent, true);
        }
        else
        {
            var spawner = FindFirstObjectByType<MoneySpawner>();
            if (spawner != null) heldGrabbable.transform.SetParent(spawner.transform, true);
            else heldGrabbable.transform.SetParent(null, true);
        }

        if (heldRigidbody != null)
        {
            heldRigidbody.isKinematic = true;
            heldRigidbody.useGravity = false;
        }

        heldGrabbable = null;
        heldRigidbody = null;
        originalParent = null;

        NisaFeedbackManager.EnsureInstance().PlayMoneyRelease(isRightHand);
        NisaExperimentLogger.EnsureInstance().RecordMoneyGrabEnd(holdDuration);
    }

    /// <summary>
    /// 指定したGameObjectがいずれかの素手グラバーに掴まれているか判定
    /// </summary>
    public static bool IsObjectHeldByAnyHand(GameObject obj)
    {
        if (obj == null) return false;
        var all = FindObjectsByType<BareHandMoneyGrabber>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].heldGrabbable != null && all[i].heldGrabbable.gameObject == obj)
            {
                return true;
            }
        }
        return false;
    }
}

