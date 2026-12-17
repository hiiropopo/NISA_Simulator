using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.InputSystem;

/// <summary>
/// Meta Quest MR環境用 高精度VRポインター＆UIインタラクション
/// - 右手・左手の両手コントローラーに完全対応（OVRInput + UnityEngine.XR + Unity InputSystem 全対応）
/// - UI操作（ボタン・スライダー）: 人差し指トリガー または A/B/X/Yボタン
/// - 現実世界の机へのスナップ: 中指トリガー（グリップトリガー / HandTrigger）
/// </summary>
public class VRUIInteraction : MonoBehaviour
{
    public enum HandType { Right, Left }
    public HandType hand = HandType.Right;

    public OVRInput.Controller activeController
    {
        get => (hand == HandType.Right) ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        set => hand = (value == OVRInput.Controller.LTouch) ? HandType.Left : HandType.Right;
    }

    [Header("Laser Visuals")]
    public float maxDistance = 4.0f;
    public Color laserColor = new Color(1f, 1f, 1f, 0.35f);
    public Color hitColor = new Color(0.2f, 0.8f, 1f, 0.95f); // インタラクティブ対象に当たった時のアクセントシアン
    public Color laserHitColor
    {
        get => hitColor;
        set => hitColor = value;
    }
    public float laserWidth = 0.003f;

    private LineRenderer lineRenderer;
    private GameObject reticle;

    // インタラクション対象
    private Button currentHoverButton;
    private Image currentHoverImage;
    private Color originalHoverColor;

    // スライダーのステートフル・ドラッグ保持用
    private Slider activeSlider = null;
    private RectTransform activeSliderRt = null;
    private Canvas activeCanvas = null;
    private float lastSliderValue = -1f;

    private bool prevTrigger = false;
    private bool prevGrip = false;

    void Awake()
    {
        CreateVisuals();
    }

    void Start()
    {
        AttachToControllerAnchor();
    }

    public void Setup(HandType handType)
    {
        hand = handType;
        name = (hand == HandType.Right) ? "VRPointer_Right" : "VRPointer_Left";
        AttachToControllerAnchor();
    }

    void CreateVisuals()
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null) lineRenderer = gameObject.AddComponent<LineRenderer>();

            lineRenderer.startWidth = laserWidth;
            lineRenderer.endWidth = laserWidth * 0.4f;
            lineRenderer.positionCount = 2;
            lineRenderer.useWorldSpace = true;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(unlitShader);
            mat.color = laserColor;
            lineRenderer.material = mat;
        }

        if (reticle == null)
        {
            // 既存のレティクルがあれば再利用
            Transform existing = transform.Find($"Reticle_{hand}");
            if (existing != null)
            {
                reticle = existing.gameObject;
            }
            else
            {
                reticle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                reticle.name = $"Reticle_{hand}";
                reticle.transform.SetParent(transform, false);
                reticle.transform.localScale = Vector3.one * 0.012f;

                Collider col = reticle.GetComponent<Collider>();
                if (col != null) Destroy(col);

                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Material mat = new Material(unlitShader);
                mat.color = hitColor;
                reticle.GetComponent<Renderer>().material = mat;
                reticle.SetActive(false);
            }
        }
    }

    public void AttachToControllerAnchor()
    {
        bool isRight = (hand == HandType.Right);
        Transform targetAnchor = null;

        // 1. OVRCameraRig からアンカーを直接取得
        var rig = FindFirstObjectByType<OVRCameraRig>();
        if (rig != null)
        {
            targetAnchor = isRight 
                ? (rig.rightControllerAnchor != null ? rig.rightControllerAnchor : rig.rightHandAnchor)
                : (rig.leftControllerAnchor != null ? rig.leftControllerAnchor : rig.leftHandAnchor);

            // OVRCameraRig.Awake() 前でプロパティが未初期化の場合、子階層から直接探索
            if (targetAnchor == null)
            {
                string controllerAnchorName = isRight ? "RightControllerAnchor" : "LeftControllerAnchor";
                string handAnchorName = isRight ? "RightHandAnchor" : "LeftHandAnchor";
                var allTransforms = rig.GetComponentsInChildren<Transform>(true);
                foreach (var t in allTransforms)
                {
                    if (t.name == controllerAnchorName)
                    {
                        targetAnchor = t;
                        break;
                    }
                }
                if (targetAnchor == null)
                {
                    foreach (var t in allTransforms)
                    {
                        if (t.name == handAnchorName)
                        {
                            targetAnchor = t;
                            break;
                        }
                    }
                }
            }
        }

        // 2. 名前による探索フォールバック
        if (targetAnchor == null)
        {
            string[] names = isRight
                ? new string[] { "RightControllerAnchor", "RightControllerInHandAnchor", "RightHandOnControllerAnchor", "RightHandAnchor" }
                : new string[] { "LeftControllerAnchor", "LeftControllerInHandAnchor", "LeftHandOnControllerAnchor", "LeftHandAnchor" };

            foreach (var n in names)
            {
                var go = GameObject.Find(n);
                if (go != null)
                {
                    targetAnchor = go.transform;
                    break;
                }
            }
        }

        if (targetAnchor != null)
        {
            transform.SetParent(targetAnchor, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            Debug.Log($"[VRUIInteraction] {(isRight ? "右手" : "左手")}ポインターをアンカーに結合: {targetAnchor.name}");
        }
    }

    void Update()
    {
        // アンカーが外れている、またはOVRCameraRig配下でない場合は再探索
        if (transform.parent == null || transform.parent.GetComponentInParent<OVRCameraRig>() == null)
        {
            AttachToControllerAnchor();
            if (transform.parent == null) return;
        }

        // コントローラーの先端（0.06m前方）から発射し、手自身のコライダーへの誤爆を防止
        Vector3 origin = transform.position + transform.forward * 0.06f;
        Vector3 direction = transform.forward;
        Ray ray = new Ray(origin, direction);

        // 全ヒットを取得してUIコンポーネントを優先解析（トリガーコライダーは除外）
        RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit closestInteractiveHit = default;
        RaycastHit closestGeneralHit = default;
        bool foundInteractive = false;
        bool foundGeneral = false;
        float minInteractiveDist = float.MaxValue;
        float minGeneralDist = float.MaxValue;

        Button hitButton = null;
        Slider hitSlider = null;

        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            // OVRCameraRig自身（右手・左手のGrabberやControllerコライダー等）はすべて除外
            if (h.transform.IsChildOf(transform.root)) continue;

            Button btn = h.collider.GetComponentInParent<Button>();
            Slider sld = h.collider.GetComponentInParent<Slider>();

            if (btn != null || sld != null)
            {
                if (h.distance < minInteractiveDist)
                {
                    minInteractiveDist = h.distance;
                    closestInteractiveHit = h;
                    foundInteractive = true;
                    hitButton = btn;
                    hitSlider = sld;
                }
            }
            else
            {
                // お札の束（OVRGrabbable / Money）は机スナップ用の地面判定から除外（手で掴む時に机が移動するのを防ぐ）
                if (h.collider.GetComponent<OVRGrabbable>() != null || h.collider.gameObject.layer == 8) continue;

                if (h.distance < minGeneralDist)
                {
                    minGeneralDist = h.distance;
                    closestGeneralHit = h;
                    foundGeneral = true;
                }
            }
        }

        Vector3 hitPoint;
        if (foundInteractive)
        {
            hitPoint = closestInteractiveHit.point;
        }
        else if (foundGeneral)
        {
            hitPoint = closestGeneralHit.point;
        }
        else
        {
            hitPoint = origin + direction * maxDistance;
        }

        // レーザー＆レティクル描画
        bool isInteracting = (foundInteractive || activeSlider != null);
        UpdateVisuals(origin, hitPoint, isInteracting);

        // ホバーエフェクト（ボタン）
        HandleHover(hitButton);

        // 入力判定（トリガー、A/B、X/Y、ドラッグ処理）
        HandleInput(ray, hitButton, hitSlider, hitPoint, closestGeneralHit, foundGeneral);
    }

    void UpdateVisuals(Vector3 start, Vector3 end, bool isInteractive)
    {
        if (lineRenderer != null)
        {
            lineRenderer.SetPosition(0, start);
            lineRenderer.SetPosition(1, end);
            if (lineRenderer.material != null)
            {
                lineRenderer.material.color = isInteractive ? hitColor : laserColor;
            }
        }

        if (reticle != null)
        {
            reticle.SetActive(true);
            reticle.transform.position = end;
            var rend = reticle.GetComponent<Renderer>();
            if (rend != null && rend.material != null)
            {
                rend.material.color = isInteractive ? hitColor : new Color(1f, 1f, 1f, 0.4f);
            }
        }
    }

    void HandleHover(Button hitButton)
    {
        if (activeSlider != null) return; // スライダードラッグ中はホバー変更なし

        if (hitButton != currentHoverButton)
        {
            if (currentHoverImage != null)
            {
                currentHoverImage.color = originalHoverColor;
                currentHoverImage = null;
            }

            currentHoverButton = hitButton;

            if (currentHoverButton != null && currentHoverButton.interactable)
            {
                Image img = currentHoverButton.GetComponent<Image>();
                if (img != null)
                {
                    currentHoverImage = img;
                    originalHoverColor = img.color;
                    img.color = Color.Lerp(originalHoverColor, Color.white, 0.35f);
                }
            }
        }
    }

    /// <summary>
    /// UI操作用ボタン判定（人差し指トリガー または A/B/X/Yボタン）
    /// 右手・左手のどちらのコントローラーのポインターをUIに当てていても、確実にボタン・トリガーが反応する
    /// </summary>
    bool CheckIsPressed(bool isAimingAtUI)
    {
        bool isRight = (hand == HandType.Right);

        // 1. OVRInput による両手コントローラーのトリガー・ボタン検出
        float rTrig = Mathf.Max(
            OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.RTouch),
            OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger),
            OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger)
        );
        float lTrig = Mathf.Max(
            OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.LTouch),
            OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.Active),
            OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger)
        );

        bool rBtn = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch)
                 || OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger)
                 || OVRInput.Get(OVRInput.RawButton.RIndexTrigger)
                 || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch)
                 || OVRInput.Get(OVRInput.Button.Two, OVRInput.Controller.RTouch)
                 || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RHand)
                 || OVRInput.Get(OVRInput.RawButton.A)
                 || OVRInput.Get(OVRInput.RawButton.B);

        bool lBtn = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch)
                 || OVRInput.Get(OVRInput.RawButton.LIndexTrigger)
                 || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LTouch)
                 || OVRInput.Get(OVRInput.Button.Two, OVRInput.Controller.LTouch)
                 || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LHand)
                 || OVRInput.Get(OVRInput.Button.Three)
                 || OVRInput.Get(OVRInput.Button.Four)
                 || OVRInput.Get(OVRInput.RawButton.X)
                 || OVRInput.Get(OVRInput.RawButton.Y);

        // 2. UnityEngine.XR (XRNode.RightHand / LeftHand) による検出
        bool xrRight = CheckXRNodePressed(XRNode.RightHand);
        bool xrLeft = CheckXRNodePressed(XRNode.LeftHand);

        // 3. Unity Input System (XRController) による検出
        bool isysRight = CheckInputSystemPressed(UnityEngine.InputSystem.XR.XRController.rightHand);
        bool isysLeft = CheckInputSystemPressed(UnityEngine.InputSystem.XR.XRController.leftHand);

        bool rightPressed = (rTrig > 0.25f || rBtn || xrRight || isysRight);
        bool leftPressed = (lTrig > 0.25f || lBtn || xrLeft || isysLeft);

        // このポインターがUIボタン・スライダーを狙っている（またはドラッグ中の）場合は、
        // 右手・左手どちらのトリガー/ボタン入力であっても反応させる（XRランタイムの左右マッピング差異も完全吸収）
        if (isAimingAtUI)
        {
            return rightPressed || leftPressed;
        }

        return isRight ? rightPressed : leftPressed;
    }

    bool CheckXRNodePressed(XRNode node)
    {
        UnityEngine.XR.InputDevice xrDevice = InputDevices.GetDeviceAtXRNode(node);
        if (!xrDevice.isValid) return false;

        if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float tv) && tv > 0.25f) return true;
        if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool tb) && tb) return true;
        if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool pb) && pb) return true;
        if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool sb) && sb) return true;
        return false;
    }

    bool CheckInputSystemPressed(UnityEngine.InputSystem.XR.XRController xrCtrl)
    {
        if (xrCtrl == null) return false;

        var trigControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>("trigger");
        if (trigControl != null && trigControl.ReadValue() > 0.25f) return true;
        var trigBtnControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("triggerPressed");
        if (trigBtnControl != null && trigBtnControl.isPressed) return true;
        var primBtnControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton");
        if (primBtnControl != null && primBtnControl.isPressed) return true;
        var secBtnControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("secondaryButton");
        if (secBtnControl != null && secBtnControl.isPressed) return true;
        return false;
    }

    /// <summary>
    /// 現実の机へのスナップ用ボタン判定（中指で押すグリップトリガー / HandTrigger）
    /// </summary>
    bool CheckIsGripPressed()
    {
        bool isRight = (hand == HandType.Right);

        // 1. OVRInput
        float rGrip = Mathf.Max(
            OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.RTouch),
            OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger),
            OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger)
        );
        float lGrip = Mathf.Max(
            OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.LTouch),
            OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger)
        );

        bool rGripBtn = OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.RTouch)
                     || OVRInput.Get(OVRInput.Button.SecondaryHandTrigger)
                     || OVRInput.Get(OVRInput.RawButton.RHandTrigger);

        bool lGripBtn = OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.LTouch)
                     || OVRInput.Get(OVRInput.RawButton.LHandTrigger);

        // 2. UnityEngine.XR
        bool xrGrip = false;
        XRNode targetNode = isRight ? XRNode.RightHand : XRNode.LeftHand;
        UnityEngine.XR.InputDevice xrDevice = InputDevices.GetDeviceAtXRNode(targetNode);
        if (xrDevice.isValid)
        {
            if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float gv) && gv > 0.5f) xrGrip = true;
            if (xrDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool gb) && gb) xrGrip = true;
        }

        // 3. Unity Input System
        bool isysGrip = false;
        var xrCtrl = isRight
            ? UnityEngine.InputSystem.XR.XRController.rightHand
            : UnityEngine.InputSystem.XR.XRController.leftHand;
        if (xrCtrl != null)
        {
            var gripControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>("grip");
            if (gripControl != null && gripControl.ReadValue() > 0.5f) isysGrip = true;
            var gripBtnControl = xrCtrl.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("gripPressed");
            if (gripBtnControl != null && gripBtnControl.isPressed) isysGrip = true;
        }

        if (isRight)
        {
            return (rGrip > 0.5f || rGripBtn || xrGrip || isysGrip);
        }
        else
        {
            return (lGrip > 0.5f || lGripBtn || xrGrip || isysGrip);
        }
    }

    void HandleInput(Ray ray, Button hitButton, Slider hitSlider, Vector3 hitPoint, RaycastHit generalHit, bool hasGeneralHit)
    {
        bool isAimingAtUI = (hitButton != null || hitSlider != null || activeSlider != null);
        bool isPressed = CheckIsPressed(isAimingAtUI);
        bool triggerDown = (!prevTrigger && isPressed);
        bool triggerHold = isPressed;
        bool triggerUp = (prevTrigger && !isPressed);
        prevTrigger = isPressed;

        bool isGrip = CheckIsGripPressed();
        bool gripDown = (!prevGrip && isGrip);
        prevGrip = isGrip;

        var controller = (hand == HandType.Right) ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;

        // --- 1. スライダーのドラッグ開始 ---
        if (triggerDown && hitSlider != null && hitSlider.interactable)
        {
            activeSlider = hitSlider;
            activeSliderRt = hitSlider.GetComponent<RectTransform>();
            activeCanvas = hitSlider.GetComponentInParent<Canvas>();
            TriggerHaptic(0.25f, 0.08f, controller);
        }

        // --- 2. スライダーのドラッグ継続（ステートフル：手ブレしても絶対外れない） ---
        if (triggerHold && activeSlider != null && activeSliderRt != null)
        {
            // Canvasのワールド平面を定義
            Transform canvasTransform = (activeCanvas != null) ? activeCanvas.transform : activeSliderRt.transform;
            Plane canvasPlane = new Plane(canvasTransform.forward, canvasTransform.position);

            float enter;
            if (canvasPlane.Raycast(ray, out enter))
            {
                Vector3 planePoint = ray.GetPoint(enter);
                Vector3 localPoint = activeSliderRt.InverseTransformPoint(planePoint);

                // スライダーのローカル幅（xMin 〜 xMax）で滑らかに正規化
                float t = Mathf.InverseLerp(activeSliderRt.rect.xMin, activeSliderRt.rect.xMax, localPoint.x);
                t = Mathf.Clamp01(t);

                float newValue = Mathf.Lerp(activeSlider.minValue, activeSlider.maxValue, t);
                if (activeSlider.wholeNumbers) newValue = Mathf.Round(newValue);

                if (Mathf.Abs(newValue - lastSliderValue) > 0.001f)
                {
                    activeSlider.value = newValue;
                    lastSliderValue = newValue;
                    // 値変更ごとの微弱なクリック振動フィードバック
                    TriggerHaptic(0.15f, 0.03f, controller);
                }
            }
        }

        // --- 3. スライダーのドラッグ終了 ---
        if (triggerUp && activeSlider != null)
        {
            activeSlider = null;
            activeSliderRt = null;
            activeCanvas = null;
            TriggerHaptic(0.15f, 0.05f, controller);
        }

        // --- 4. ボタンのクリック実行（人差し指トリガー / A・B・X・Yボタン） ---
        if (triggerDown && activeSlider == null && hitButton != null && hitButton.interactable)
        {
            Debug.Log($"[VRUIInteraction] ★ ボタン実行: {hitButton.gameObject.name} (Hand: {hand})");
            hitButton.onClick.Invoke();
            // ボタン押下によって選択色が変化した場合、ホバー解除時にもその新しい色を維持する
            if (currentHoverImage != null)
            {
                originalHoverColor = currentHoverImage.color;
            }
            TriggerHaptic(0.45f, 0.12f, controller);
        }

        // --- 5. 現実世界の机にスナップ（中指トリガー / グリップトリガーを押した時のみ実行） ---
        if (gripDown && activeSlider == null && hitButton == null && hitSlider == null)
        {
            // 手を札束に近づけて掴もうとしている時は、机スナップを発動させない（そのまま札束を掴めるようにする）
            bool isHandNearMoney = false;
            Collider[] nearby = Physics.OverlapSphere(transform.position, 0.16f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (nearby[i] != null && (nearby[i].GetComponent<OVRGrabbable>() != null || nearby[i].gameObject.layer == 8))
                {
                    isHandNearMoney = true;
                    break;
                }
            }

            // すでに何かを掴んでいる場合も机スナップしない
            var grabber = transform.GetComponentInParent<OVRGrabber>();
            if (grabber != null && grabber.grabbedObject != null)
            {
                isHandNearMoney = true;
            }

            if (!isHandNearMoney && RealWorldDeskManager.Instance != null)
            {
                // 部屋のメッシュや机のコライダーに当たっている場合はその座標へスナップ
                if (hasGeneralHit && generalHit.point.y >= 0.25f && generalHit.point.y <= 1.30f)
                {
                    RealWorldDeskManager.Instance.SnapToRaycastPoint(generalHit.point);
                    TriggerHaptic(0.6f, 0.15f, controller);
                }
                else
                {
                    // 机にメッシュコライダーがない場合でも、ポインターが指している方向（距離0.75mまたは机の高さ平面との交点）にスナップ
                    float targetY = RealWorldDeskManager.Instance.deskSurfacePosition.y;
                    Plane deskPlane = new Plane(Vector3.up, new Vector3(0f, targetY, 0f));
                    Vector3 snapPos;
                    if (ray.direction.y < -0.05f && deskPlane.Raycast(ray, out float enterDist) && enterDist > 0.15f && enterDist < 2.5f)
                    {
                        snapPos = ray.GetPoint(enterDist);
                    }
                    else
                    {
                        snapPos = ray.origin + ray.direction * 0.70f;
                        snapPos.y = Mathf.Clamp(snapPos.y, 0.45f, 1.10f);
                    }
                    RealWorldDeskManager.Instance.SnapToRaycastPoint(snapPos);
                    TriggerHaptic(0.6f, 0.15f, controller);
                }
            }
        }
    }

    void TriggerHaptic(float amplitude, float duration, OVRInput.Controller controller)
    {
        try
        {
            OVRInput.SetControllerVibration(amplitude, amplitude, controller);
            StartCoroutine(StopHapticAfter(duration, controller));
        }
        catch { }
    }

    System.Collections.IEnumerator StopHapticAfter(float delay, OVRInput.Controller controller)
    {
        yield return new WaitForSeconds(delay);
        try
        {
            OVRInput.SetControllerVibration(0f, 0f, controller);
        }
        catch { }
    }
}
