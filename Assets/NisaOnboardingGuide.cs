using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 投資初心者・被験者向けの「スタート画面 ＋ ゲーム風5ステップ・ミッションガイド」
/// - 起動時は正面パネルの位置に分かりやすいスタート画面を表示し、基礎知識と操作方法を案内
/// - 開始後は操作盤の左横（お札や木と一切被らないコックピット位置）にサブパネルを展開
/// - 次に押すべきボタンを枠パルスで光らせて誘導し、操作に応じたリアルタイム解説を表示したあと自由操作へ移行
/// </summary>
public class NisaOnboardingGuide : MonoBehaviour
{
    public enum GuidePhase
    {
        StartScreen = 0,
        Step1_SelectDeposit = 1,
        Step2_PlayTimelapse = 2,
        Step3_CompareTaxable = 3,
        Step4_CompareBank = 4,
        Step5_GrabMoney = 5,
        FreeMode = 6
    }

    public MoneyUIController uiController;
    public GuidePhase currentPhase = GuidePhase.StartScreen;

    // パネル参照
    private GameObject mainControlPanel;
    private GameObject startScreenPanel;
    private GameObject sideGuidePanel;

    // 左横ガイドパネル内のUI要素
    private Image sideTopAccentBar;
    private Text sideProgressText;
    private Text sideTitleText;
    private Text sideBodyText;
    private Image sideTipBoxBg;
    private Text sideTipText;
    private Button btnPrevStep;
    private Button btnNextStep;
    private Text btnNextStepLabel;
    private Button btnBackToStart;
    private Button btnSkipToFree;
    private Text btnSkipToFreeLabel;

    // ステップ内のサブ進行フラグ（押した直後の変化解説を出すため）
    private bool step2TimelapseStarted = false;
    private bool step3ClickedTaxable = false;
    private bool step4ClickedBank = false;
    private bool step5GrabbedMoney = false;

    // 次に押すべきボタンを光らせる外枠ハイライト（ボタン自身の色は変更しないためホバー処理と干渉しない）
    private GameObject highlightFrameObj;
    private RectTransform highlightFrameRt;
    private Image highlightFrameImg;
    private RectTransform currentHighlightTarget;

    private Font uiFont;

    public bool IsOnStartScreen => currentPhase == GuidePhase.StartScreen;
    public bool IsFreeMode => currentPhase == GuidePhase.FreeMode;

    public void Setup(MoneyUIController controller, Transform canvasTransform, Transform mainPanelTransform)
    {
        uiController = controller;
        if (mainPanelTransform != null)
        {
            mainControlPanel = mainPanelTransform.gameObject;
        }

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        BuildStartScreen(canvasTransform);
        BuildSideGuidePanel(canvasTransform);
        BuildHighlightFrame(canvasTransform);

        EnterStartScreen();
    }

    void Update()
    {
        UpdateHighlightPulse();
        CheckAutomaticStepProgress();
    }

    // =========================================================================
    // 1. スタート画面（正面パネル位置 860x620）の構築
    // =========================================================================
    void BuildStartScreen(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("StartScreenPanel");
        if (existing != null)
        {
            startScreenPanel = existing.gameObject;
            return;
        }

        startScreenPanel = new GameObject("StartScreenPanel", typeof(RectTransform), typeof(Image));
        startScreenPanel.transform.SetParent(canvasTransform, false);
        RectTransform rootRt = startScreenPanel.GetComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(860f, 620f);
        rootRt.anchoredPosition = Vector2.zero;
        rootRt.localRotation = Quaternion.identity;
        rootRt.localScale = Vector3.one;

        Image rootBg = startScreenPanel.GetComponent<Image>();
        rootBg.color = new Color(0.06f, 0.08f, 0.12f, 0.98f);

        // 上下のアクセントライン
        CreatePanelBox(startScreenPanel.transform, "TopAccent", new Vector2(820f, 3f), new Vector2(0f, 296f), new Color(0.22f, 0.74f, 0.97f, 0.9f));
        CreatePanelBox(startScreenPanel.transform, "BottomAccent", new Vector2(820f, 2f), new Vector2(0f, -296f), new Color(0.22f, 0.74f, 0.97f, 0.5f));

        // タイトル・サブタイトル
        CreateText(startScreenPanel.transform, "SubHeader",
            "新NISA 30年資産形成 MRシミュレーター",
            18, FontStyle.Bold, new Color(0.22f, 0.74f, 0.97f, 1f),
            new Vector2(800f, 28f), new Vector2(0f, 264f), TextAnchor.MiddleCenter);

        CreateText(startScreenPanel.transform, "MainHeader",
            "目の前の机で「複利と非課税の力」を体験しよう",
            29, FontStyle.Bold, Color.white,
            new Vector2(800f, 44f), new Vector2(0f, 224f), TextAnchor.MiddleCenter);

        // 基礎知識カード 1: お札の色の意味
        BuildInfoCard(startScreenPanel.transform, "InfoCard1", new Vector2(0f, 124f),
            new Color(0.98f, 0.75f, 0.14f, 1f),
            "■ 1. 机に積み上がる「お札の色」の意味",
            "・【白いお札】 あなたが毎月コツコツ積み立てた「元本」（1束＝100万円・厚さ1cm）\n" +
            "・【金色のお札】 投資の複利（雪だるま効果）で増えた「運用益」  ／  【赤いお札】 税金で引かれる分");

        // 基礎知識カード 2: NISAとは？
        BuildInfoCard(startScreenPanel.transform, "InfoCard2", new Vector2(0f, 12f),
            new Color(0.20f, 0.83f, 0.60f, 1f),
            "■ 2. 「NISA（ニーサ）」を使うと何がお得なの？",
            "・普通の口座（特定口座）では、増えた利益から【約20%の税金】が引かれてしまいます。\n" +
            "・国の非課税制度【NISA口座】なら税金は 0円！ 増えた金色のお札をまるごと全部受け取れます。");

        // 基礎知識カード 3: 操作方法
        BuildInfoCard(startScreenPanel.transform, "InfoCard3", new Vector2(0f, -100f),
            new Color(0.22f, 0.74f, 0.97f, 1f),
            "■ 3. 操作のしかた（コントローラー ＆ 素手対応）",
            "・パネルのボタンを押す ： レーザーを当てて【人差し指トリガー】（または A / X ボタン）\n" +
            "・机の上のお札をつかむ ： お札の束に手を伸ばして【素手でつまむ】または【中指グリップ】");

        // フッターボタン群
        Button btnSnap = CreateGuideButton(startScreenPanel.transform, "BtnStartSnapDesk",
            "机の高さを合わせる", new Vector2(195f, 46f), new Vector2(-288f, -230f),
            new Color(0.16f, 0.20f, 0.28f, 1f), Color.white, 15);
        btnSnap.onClick.AddListener(() =>
        {
            if (uiController != null) uiController.SnapDeskFromGuide();
        });

        Button btnStartGuided = CreateGuideButton(startScreenPanel.transform, "BtnStartGuidedTour",
            "▶ ガイド付きで体験をはじめる", new Vector2(340f, 56f), new Vector2(0f, -230f),
            new Color(0.08f, 0.58f, 0.38f, 1f), Color.white, 20);
        btnStartGuided.onClick.AddListener(StartGuidedTour);

        Button btnSkip = CreateGuideButton(startScreenPanel.transform, "BtnStartFreeMode",
            "スキップして自由操作へ", new Vector2(195f, 46f), new Vector2(288f, -230f),
            new Color(0.16f, 0.20f, 0.28f, 1f), new Color(0.82f, 0.86f, 0.92f, 1f), 15);
        btnSkip.onClick.AddListener(EnterFreeMode);
    }

    void BuildInfoCard(Transform parent, string name, Vector2 pos, Color accentColor, string heading, string body)
    {
        GameObject card = CreatePanelBox(parent, name, new Vector2(790f, 98f), pos, new Color(0.10f, 0.13f, 0.20f, 0.96f));

        // 左端のカラーバー
        CreatePanelBox(card.transform, "LeftBar", new Vector2(6f, 98f), new Vector2(-392f, 0f), accentColor);

        CreateText(card.transform, "Heading", heading, 18, FontStyle.Bold, accentColor,
            new Vector2(750f, 28f), new Vector2(6f, 26f), TextAnchor.MiddleLeft);

        Text bodyTxt = CreateText(card.transform, "Body", body, 15, FontStyle.Normal, new Color(0.90f, 0.93f, 0.97f, 1f),
            new Vector2(750f, 56f), new Vector2(6f, -16f), TextAnchor.MiddleLeft);
        bodyTxt.lineSpacing = 1.2f;
    }

    // =========================================================================
    // 2. 左横サブパネル（460x580、プレイヤー側へ16度内向き配置）の構築
    // =========================================================================
    void BuildSideGuidePanel(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("SideGuidePanel");
        if (existing != null)
        {
            sideGuidePanel = existing.gameObject;
            return;
        }

        sideGuidePanel = new GameObject("SideGuidePanel", typeof(RectTransform), typeof(Image));
        sideGuidePanel.transform.SetParent(canvasTransform, false);
        RectTransform sideRt = sideGuidePanel.GetComponent<RectTransform>();
        sideRt.sizeDelta = new Vector2(460f, 580f);
        // MainPanel(幅860: 左端-430)のさらに左横に隙間を空けて配置し、16度内向きに傾ける
        sideRt.localPosition = new Vector3(-685f, 0f, -65f);
        sideRt.localRotation = Quaternion.Euler(0f, -16f, 0f);
        sideRt.localScale = Vector3.one;

        Image sideBg = sideGuidePanel.GetComponent<Image>();
        sideBg.color = new Color(0.06f, 0.09f, 0.15f, 0.96f);

        GameObject topBar = CreatePanelBox(sideGuidePanel.transform, "SideTopAccent", new Vector2(460f, 6f), new Vector2(0f, 287f), new Color(0.98f, 0.75f, 0.14f, 1f));
        sideTopAccentBar = topBar.GetComponent<Image>();

        // 進捗ラベル (STEP X / 5)
        sideProgressText = CreateText(sideGuidePanel.transform, "SideProgressText",
            "STEP 1 / 5  ―  操作ガイド", 17, FontStyle.Bold, new Color(0.22f, 0.74f, 0.97f, 1f),
            new Vector2(416f, 30f), new Vector2(0f, 250f), TextAnchor.MiddleLeft);

        // ステップ大見出し
        sideTitleText = CreateText(sideGuidePanel.transform, "SideTitleText",
            "毎月の積立額を選んでみよう", 22, FontStyle.Bold, new Color(0.98f, 0.82f, 0.25f, 1f),
            new Vector2(416f, 56f), new Vector2(0f, 198f), TextAnchor.MiddleLeft);
        sideTitleText.resizeTextForBestFit = true;
        sideTitleText.resizeTextMinSize = 17;
        sideTitleText.resizeTextMaxSize = 22;

        // メイン解説ボックス
        GameObject bodyBox = CreatePanelBox(sideGuidePanel.transform, "SideBodyBox", new Vector2(420f, 200f), new Vector2(0f, 54f), new Color(0.10f, 0.14f, 0.23f, 0.96f));
        sideBodyText = CreateText(bodyBox.transform, "SideBodyText", "", 17, FontStyle.Normal, Color.white,
            new Vector2(392f, 180f), Vector2.zero, TextAnchor.MiddleLeft);
        sideBodyText.lineSpacing = 1.25f;
        sideBodyText.resizeTextForBestFit = true;
        sideBodyText.resizeTextMinSize = 13;
        sideBodyText.resizeTextMaxSize = 17;

        // ワンポイント補足ボックス
        GameObject tipBox = CreatePanelBox(sideGuidePanel.transform, "SideTipBox", new Vector2(420f, 92f), new Vector2(0f, -104f), new Color(0.08f, 0.20f, 0.18f, 0.95f));
        sideTipBoxBg = tipBox.GetComponent<Image>();
        sideTipText = CreateText(tipBox.transform, "SideTipText", "", 15, FontStyle.Normal, new Color(0.80f, 0.96f, 0.88f, 1f),
            new Vector2(392f, 76f), Vector2.zero, TextAnchor.MiddleLeft);
        sideTipText.lineSpacing = 1.2f;
        sideTipText.resizeTextForBestFit = true;
        sideTipText.resizeTextMinSize = 12;
        sideTipText.resizeTextMaxSize = 15;

        // ステップ送り・戻しボタン
        btnPrevStep = CreateGuideButton(sideGuidePanel.transform, "BtnPrevStep",
            "◀ 前のステップ", new Vector2(190f, 42f), new Vector2(-112f, -192f),
            new Color(0.16f, 0.20f, 0.28f, 1f), new Color(0.88f, 0.91f, 0.96f, 1f), 15);
        btnPrevStep.onClick.AddListener(GoToPreviousStep);

        btnNextStep = CreateGuideButton(sideGuidePanel.transform, "BtnNextStep",
            "次のステップへ ▶", new Vector2(210f, 42f), new Vector2(102f, -192f),
            new Color(0.12f, 0.46f, 0.68f, 1f), Color.white, 16);
        btnNextStepLabel = btnNextStep.GetComponentInChildren<Text>();
        btnNextStep.onClick.AddListener(GoToNextStep);

        // 下部ユーティリティ（スタート画面へ戻る / 自由操作へ切替）
        btnBackToStart = CreateGuideButton(sideGuidePanel.transform, "BtnBackToStart",
            "↺ スタート画面へ", new Vector2(196f, 34f), new Vector2(-109f, -250f),
            new Color(0.14f, 0.16f, 0.22f, 1f), new Color(0.75f, 0.80f, 0.88f, 1f), 14);
        btnBackToStart.onClick.AddListener(ResetAndReturnToStartScreen);

        btnSkipToFree = CreateGuideButton(sideGuidePanel.transform, "BtnSkipToFree",
            "ガイドを終了(自由操作)", new Vector2(196f, 34f), new Vector2(109f, -250f),
            new Color(0.14f, 0.16f, 0.22f, 1f), new Color(0.75f, 0.80f, 0.88f, 1f), 14);
        btnSkipToFreeLabel = btnSkipToFree.GetComponentInChildren<Text>();
        btnSkipToFree.onClick.AddListener(OnBottomRightButtonClicked);
    }

    // =========================================================================
    // 3. 次に押すボタンを光らせるパルス枠（ボタン自体の色は変えない安全設計）
    // =========================================================================
    void BuildHighlightFrame(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("GuideHighlightFrame");
        if (existing != null)
        {
            highlightFrameObj = existing.gameObject;
            highlightFrameRt = highlightFrameObj.GetComponent<RectTransform>();
            highlightFrameImg = highlightFrameObj.GetComponent<Image>();
            return;
        }

        highlightFrameObj = new GameObject("GuideHighlightFrame", typeof(RectTransform), typeof(Image));
        highlightFrameObj.transform.SetParent(canvasTransform, false);
        highlightFrameRt = highlightFrameObj.GetComponent<RectTransform>();
        highlightFrameImg = highlightFrameObj.GetComponent<Image>();
        highlightFrameImg.color = new Color(0.22f, 0.85f, 1.0f, 0.45f);
        highlightFrameImg.raycastTarget = false;
        highlightFrameObj.SetActive(false);
    }

    void SetHighlightTarget(Button targetBtn)
    {
        if (targetBtn == null || !targetBtn.gameObject.activeInHierarchy)
        {
            currentHighlightTarget = null;
            if (highlightFrameObj != null) highlightFrameObj.SetActive(false);
            return;
        }

        currentHighlightTarget = targetBtn.GetComponent<RectTransform>();
        if (highlightFrameObj != null && currentHighlightTarget != null)
        {
            highlightFrameObj.SetActive(true);
            // 対象ボタンの背面に配置して、ボタンの文字を曇らせず外枠だけが光るようにする
            highlightFrameObj.transform.SetParent(currentHighlightTarget.parent, false);
            highlightFrameObj.transform.SetAsFirstSibling();
            highlightFrameRt.anchorMin = currentHighlightTarget.anchorMin;
            highlightFrameRt.anchorMax = currentHighlightTarget.anchorMax;
            highlightFrameRt.pivot = currentHighlightTarget.pivot;
            highlightFrameRt.anchoredPosition = currentHighlightTarget.anchoredPosition;
            highlightFrameRt.sizeDelta = currentHighlightTarget.sizeDelta + new Vector2(12f, 10f);
            highlightFrameRt.localRotation = Quaternion.identity;
            highlightFrameRt.localScale = Vector3.one;
        }
    }

    void UpdateHighlightPulse()
    {
        if (highlightFrameObj == null || !highlightFrameObj.activeSelf || currentHighlightTarget == null) return;

        if (!currentHighlightTarget.gameObject.activeInHierarchy)
        {
            highlightFrameObj.SetActive(false);
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f);
        float scale = Mathf.Lerp(1.0f, 1.06f, pulse);
        highlightFrameRt.localScale = new Vector3(scale, scale, 1f);
        highlightFrameImg.color = Color.Lerp(
            new Color(0.98f, 0.78f, 0.15f, 0.28f),
            new Color(0.25f, 0.92f, 1.00f, 0.78f),
            pulse);
    }

    // =========================================================================
    // 4. フェーズ遷移・ステップ進行制御
    // =========================================================================
    public void EnterStartScreen()
    {
        currentPhase = GuidePhase.StartScreen;
        if (uiController != null)
        {
            uiController.StopTimelapse(false);
        }

        if (startScreenPanel != null) startScreenPanel.SetActive(true);
        if (mainControlPanel != null) mainControlPanel.SetActive(false);
        if (sideGuidePanel != null) sideGuidePanel.SetActive(false);
        SetHighlightTarget(null);
    }

    public void ResetAndReturnToStartScreen()
    {
        // 現在の被験者のログを確定保存してからUIを初期化し、次の被験者用の新セッションを開始
        var logger = NisaExperimentLogger.EnsureInstance();
        logger.EndCurrentSession();

        if (uiController != null)
        {
            uiController.ResetToInitialForGuide();
        }

        logger.StartNewSession();
        EnterStartScreen();
    }

    public void StartGuidedTour()
    {
        step2TimelapseStarted = false;
        step3ClickedTaxable = false;
        step4ClickedBank = false;
        step5GrabbedMoney = false;

        if (startScreenPanel != null) startScreenPanel.SetActive(false);
        if (mainControlPanel != null) mainControlPanel.SetActive(true);
        if (sideGuidePanel != null) sideGuidePanel.SetActive(true);

        NisaFeedbackManager.EnsureInstance().PlayAccountSwitch(true);
        SetPhase(GuidePhase.Step1_SelectDeposit);
    }

    public void EnterFreeMode()
    {
        if (startScreenPanel != null) startScreenPanel.SetActive(false);
        if (mainControlPanel != null) mainControlPanel.SetActive(true);
        if (sideGuidePanel != null) sideGuidePanel.SetActive(true);

        SetPhase(GuidePhase.FreeMode);
    }

    void OnBottomRightButtonClicked()
    {
        if (currentPhase == GuidePhase.FreeMode)
        {
            // 自由操作中ならステップ1からガイドを再開
            StartGuidedTour();
        }
        else
        {
            EnterFreeMode();
        }
    }

    void GoToPreviousStep()
    {
        if (currentPhase == GuidePhase.Step1_SelectDeposit)
        {
            EnterStartScreen();
        }
        else if (currentPhase > GuidePhase.Step1_SelectDeposit && currentPhase <= GuidePhase.Step5_GrabMoney)
        {
            SetPhase((GuidePhase)((int)currentPhase - 1));
        }
        else if (currentPhase == GuidePhase.FreeMode)
        {
            SetPhase(GuidePhase.Step5_GrabMoney);
        }
    }

    void GoToNextStep()
    {
        if (currentPhase == GuidePhase.FreeMode)
        {
            StartGuidedTour();
            return;
        }

        if (currentPhase >= GuidePhase.Step1_SelectDeposit && currentPhase < GuidePhase.Step5_GrabMoney)
        {
            SetPhase((GuidePhase)((int)currentPhase + 1));
        }
        else
        {
            EnterFreeMode();
        }
    }

    public void SetPhase(GuidePhase nextPhase)
    {
        currentPhase = nextPhase;

        if (uiController != null)
        {
            if (nextPhase == GuidePhase.Step1_SelectDeposit)
            {
                // 紙の共通タスクと完全統一（毎月5万円・年利5%・0年スタート）
                uiController.PrepareStateForGuideStep(5, 0, true, true);
            }
            else if (nextPhase == GuidePhase.Step3_CompareTaxable)
            {
                step3ClickedTaxable = false;
                uiController.PrepareStateForGuideStep(5, 30, true, true);
            }
            else if (nextPhase == GuidePhase.Step4_CompareBank)
            {
                step4ClickedBank = false;
                uiController.PrepareStateForGuideStep(5, 30, true, true);
            }
            else if (nextPhase == GuidePhase.Step5_GrabMoney)
            {
                uiController.PrepareStateForGuideStep(5, 30, true, true);
            }
        }

        RefreshGuideContent();
        if (uiController != null)
        {
            uiController.UpdateBannerFromGuide(GetTopBannerMessage());
        }
    }

    // =========================================================================
    // 5. ユーザー操作イベントからの自動進行フック
    // =========================================================================
    void CheckAutomaticStepProgress()
    {
        if (uiController == null) return;

        // STEP 2: タイムラプスやスライダーで25年目以上に到達したら、十分に成長を見届けたので自動でSTEP 3へ案内可能に強調
        if (currentPhase == GuidePhase.Step2_PlayTimelapse && step2TimelapseStarted)
        {
            if (!uiController.IsTimelapsePlaying && uiController.currentYears >= 25)
            {
                SetPhase(GuidePhase.Step3_CompareTaxable);
            }
            else
            {
                RefreshGuideContent();
            }
        }
    }

    public void NotifyDepositChanged(long newAmount)
    {
        if (currentPhase == GuidePhase.Step1_SelectDeposit)
        {
            SetPhase(GuidePhase.Step2_PlayTimelapse);
        }
    }

    public void NotifyTimelapseStarted()
    {
        if (currentPhase == GuidePhase.Step1_SelectDeposit)
        {
            step2TimelapseStarted = true;
            SetPhase(GuidePhase.Step2_PlayTimelapse);
        }
        else if (currentPhase == GuidePhase.Step2_PlayTimelapse)
        {
            step2TimelapseStarted = true;
            RefreshGuideContent();
        }
    }

    public void NotifyYearsManuallyChanged(int years)
    {
        if (currentPhase == GuidePhase.Step2_PlayTimelapse && years >= 15)
        {
            step2TimelapseStarted = true;
            RefreshGuideContent();
        }
    }

    public void NotifyAccountTypeChanged(bool isNisa)
    {
        if (currentPhase == GuidePhase.Step3_CompareTaxable)
        {
            if (!isNisa)
            {
                // 特定口座を押して赤い税金を体験した！
                step3ClickedTaxable = true;
                RefreshGuideContent();
            }
            else if (step3ClickedTaxable && isNisa)
            {
                // 確認後にNISA口座へ戻したら自動でSTEP 4へ！
                SetPhase(GuidePhase.Step4_CompareBank);
            }
        }
    }

    public void NotifyRateChanged(double rate)
    {
        if (currentPhase == GuidePhase.Step4_CompareBank)
        {
            if (rate <= 0.005)
            {
                // 銀行預金(0.1%)を押して利息の少なさを体験した！
                step4ClickedBank = true;
                RefreshGuideContent();
            }
            else if (step4ClickedBank && rate >= 0.01)
            {
                // 再び投資利回り(3%/5%/7%)に戻したら自動で最終STEP 5へ！
                SetPhase(GuidePhase.Step5_GrabMoney);
            }
        }
    }

    public static void NotifyMoneyGrabbedGlobal()
    {
        var guide = FindFirstObjectByType<NisaOnboardingGuide>();
        if (guide != null)
        {
            guide.NotifyMoneyGrabbed();
        }
    }

    public void NotifyMoneyGrabbed()
    {
        if (currentPhase == GuidePhase.Step5_GrabMoney && !step5GrabbedMoney)
        {
            step5GrabbedMoney = true;
            RefreshGuideContent();
        }
    }

    // =========================================================================
    // 6. 各ステップのテキスト・ハイライト更新
    // =========================================================================
    void RefreshGuideContent()
    {
        if (sideGuidePanel == null || uiController == null) return;

        switch (currentPhase)
        {
            case GuidePhase.Step1_SelectDeposit:
                sideTopAccentBar.color = new Color(0.98f, 0.75f, 0.14f, 1f);
                sideProgressText.text = "STEP 1 / 5  ―  基本設定（月5万円・年5%）";
                sideTitleText.text = "毎月積立額「5万円」を選ぼう";
                sideBodyText.text =
                    "まずは共通タスクの条件に合わせ、毎月の積立額を【5万円】（想定年利5%）に設定しましょう。\n\n" +
                    "・正面パネル1段目の光っている【5万】ボタンを押すか、下の【5万円のまま次へ ▶】を押してください。";
                sideTipBoxBg.color = new Color(0.12f, 0.18f, 0.28f, 0.95f);
                sideTipText.text = "★ ポイント：毎月5万円×30年間で、新NISAの生涯投資枠（元本1,800万円）にちょうど満額到達します。";
                btnNextStepLabel.text = "5万円のまま次へ ▶";
                btnSkipToFreeLabel.text = "ガイドを終了(自由操作)";
                SetHighlightTarget(uiController.btnDeposit50k != null ? uiController.btnDeposit50k : btnNextStep);
                break;

            case GuidePhase.Step2_PlayTimelapse:
                sideTopAccentBar.color = new Color(0.22f, 0.74f, 0.97f, 1f);
                sideProgressText.text = "STEP 2 / 5  ―  30年の複利成長";
                if (!step2TimelapseStarted)
                {
                    sideTitleText.text = "30年タイムラプスを再生しよう";
                    sideBodyText.text =
                        "正面パネル一番下の光っているボタン\n【▶ 30年タイムラプス】を押してみましょう！\n\n" +
                        "約27秒間で30年分の時間が進み、右の木が四季を巡って成長するとともに、机の上にお札が積み上がります。";
                    sideTipBoxBg.color = new Color(0.08f, 0.20f, 0.26f, 0.95f);
                    sideTipText.text = "★ 注目：白いお札（元本）の横に、どれだけ金色のお札（増えた利益）が積み上がるか見てみましょう。";
                    btnNextStepLabel.text = "次のステップへ ▶";
                    SetHighlightTarget(uiController.btnTimelapse);
                }
                else
                {
                    sideTitleText.text = "後半の「伸びの加速」に注目！";
                    sideBodyText.text =
                        $"現在【{uiController.currentYears}年目】をシミュレーション中！\n\n" +
                        "最初は少しずつしか増えませんが、15年〜30年目になると「増えた利益がさらに利益を生む（複利効果）」で、金色のお札が一気に増えていきます！";
                    sideTipBoxBg.color = new Color(0.08f, 0.22f, 0.18f, 0.95f);
                    sideTipText.text = "★ 30年目まで到達すると自動でSTEP 3に進みます（手動で次へ進むこともできます）。";
                    btnNextStepLabel.text = "STEP 3 へ進む ▶";
                    SetHighlightTarget(null);
                }
                btnSkipToFreeLabel.text = "ガイドを終了(自由操作)";
                break;

            case GuidePhase.Step3_CompareTaxable:
                sideTopAccentBar.color = new Color(0.96f, 0.38f, 0.38f, 1f);
                sideProgressText.text = "STEP 3 / 5  ―  非課税メリットの比較";
                if (!step3ClickedTaxable)
                {
                    sideTitleText.text = "「特定口座」を押して税金を比較！";
                    sideBodyText.text =
                        "いまは【NISA口座】なので税金は0円、増えたお金はすべて金色です。\n\n" +
                        "正面パネル4段目の光っているボタン\n【○ 特定口座 (課税)】を押して、NISAを使わない普通の口座だとどうなるか見てみましょう！";
                    sideTipBoxBg.color = new Color(0.24f, 0.10f, 0.12f, 0.95f);
                    sideTipText.text = "★ 注目：正面パネルの一番大きな「手取り金額」と、机の金色のお札の上部に注目してください！";
                    btnNextStepLabel.text = "次のステップへ ▶";
                    SetHighlightTarget(uiController.btnAccountTaxable);
                }
                else
                {
                    sideTitleText.text = "赤いお札＝税金で消える約20%（約480万円）！";
                    sideBodyText.text =
                        "金色のお札の上部が【赤色】に変わり、上の手取り総額も大きく減りました！\n\n" +
                        "月5万円×30年（年5%）の運用益にかかる約20.3%（約480万円分）が税金で引かれます。NISAならこの赤いお札もまるごと受け取れます！\n確認したら【NISA口座】に戻しましょう。";
                    sideTipBoxBg.color = new Color(0.08f, 0.22f, 0.18f, 0.95f);
                    sideTipText.text = "★ 光っている【NISA口座】ボタンを押して非課税に戻すと、次のステップへ進みます！";
                    btnNextStepLabel.text = "STEP 4 へ進む ▶";
                    SetHighlightTarget(uiController.btnAccountNisa);
                }
                btnSkipToFreeLabel.text = "ガイドを終了(自由操作)";
                break;

            case GuidePhase.Step4_CompareBank:
                sideTopAccentBar.color = new Color(0.58f, 0.64f, 0.72f, 1f);
                sideProgressText.text = "STEP 4 / 5  ―  銀行預金との比較";
                if (!step4ClickedBank)
                {
                    sideTitleText.text = "もし「銀行預金」のままだったら？";
                    sideBodyText.text =
                        "もし投資をせず、同じ金額を30年間ずっと銀行に預けていたらどうなるでしょうか？\n\n" +
                        "正面パネル2段目の光っているボタン\n【銀行預金 (0.1%)】を押して比べてみましょう！";
                    sideTipBoxBg.color = new Color(0.12f, 0.16f, 0.24f, 0.95f);
                    sideTipText.text = "★ 日本の一般的な普通・定期預金の金利水準（年0.1%）で30年間積み立てた場合を計算します。";
                    btnNextStepLabel.text = "次のステップへ ▶";
                    SetHighlightTarget(uiController.btnRateBank);
                }
                else
                {
                    sideTitleText.text = "銀行預金だけではほとんど増えない！";
                    sideBodyText.text =
                        "右側の金色のお札（増えたお金）がほとんど消えて、白い元本だけになってしまいました！\n\n" +
                        "この差を確認したら、光っている【標準・NISA (年5%)】ボタンを押して長期投資モードに戻しましょう。";
                    sideTipBoxBg.color = new Color(0.08f, 0.22f, 0.18f, 0.95f);
                    sideTipText.text = "★ 世界全体の株式などに長期・積立・分散投資した場合、歴史的な平均利回りは年5%前後とされています。";
                    btnNextStepLabel.text = "STEP 5 へ進む ▶";
                    SetHighlightTarget(uiController.btnRate5Pct);
                }
                btnSkipToFreeLabel.text = "ガイドを終了(自由操作)";
                break;

            case GuidePhase.Step5_GrabMoney:
                sideTopAccentBar.color = new Color(0.20f, 0.83f, 0.60f, 1f);
                sideProgressText.text = "STEP 5 / 5  ―  実物スケールの体感";
                if (!step5GrabbedMoney)
                {
                    sideTitleText.text = "お札の束を「手」で掴んでみよう！";
                    sideBodyText.text =
                        "机の上のお札は本物と同じ実寸サイズです（1束＝100万円、10束の塊＝1,000万円）！\n\n" +
                        "お札の束に手を伸ばして、【親指と人差し指でつまむ】または【コントローラーの中指グリップ】で持ち上げてみましょう！";
                }
                else
                {
                    sideTitleText.text = "ナイスキャッチ！実感を確かめよう";
                    sideBodyText.text =
                        "お札の束を掴めました！\n1束（厚さ1cm）で100万円です。\n\n" +
                        "白い元本と、複利で増えた金色のお札、そしてNISAで守られた税金分の塊をぜひ見比べてみてください。\n下のボタンで自由操作モードへ進めます！";
                }
                sideTipBoxBg.color = new Color(0.08f, 0.22f, 0.18f, 0.95f);
                sideTipText.text = "★ 準備ができたら【自由操作をはじめる ▶】を押して、色々な積立額や利回りを試してみましょう！";
                btnNextStepLabel.text = "自由操作をはじめる ▶";
                btnSkipToFreeLabel.text = "ガイドを終了(自由操作)";
                SetHighlightTarget(step5GrabbedMoney ? btnNextStep : null);
                break;

            case GuidePhase.FreeMode:
                sideTopAccentBar.color = new Color(0.20f, 0.83f, 0.60f, 1f);
                sideProgressText.text = "★ FREE SIMULATION  ―  自由操作モード";
                sideTitleText.text = "自由に条件を変えて試してみよう！";
                sideBodyText.text =
                    "すべての基本操作を体験しました！\nここからは自由に条件を変えて比較できます。\n\n" +
                    "【お札の色の早見表】\n" +
                    "・白いお札 ： 積立元本（生涯上限1,800万円）\n" +
                    "・金色のお札 ： 複利で増えた運用益\n" +
                    "・赤いお札 ： 特定口座だと引かれる税金(20.3%)";
                sideTipBoxBg.color = new Color(0.10f, 0.18f, 0.26f, 0.95f);
                sideTipText.text = "★ 試してみよう：「月3万と月10万の差」や「堅実(年3%)と積極(年7%)の差」もワンタッチで比較できます！";
                btnNextStepLabel.text = "ステップ1から見直す";
                btnSkipToFreeLabel.text = "ガイドを最初から再生";
                SetHighlightTarget(null);
                break;
        }

        if (uiController != null)
        {
            uiController.UpdateBannerFromGuide(GetTopBannerMessage());
        }
    }

    public string GetTopBannerMessage()
    {
        switch (currentPhase)
        {
            case GuidePhase.Step1_SelectDeposit:
                return "<color=#FBBF24><b>◀ 左横のガイドパネルをご覧ください 【STEP 1 / 5：毎月の積立額を選ぼう】</b></color>";
            case GuidePhase.Step2_PlayTimelapse:
                return step2TimelapseStarted
                    ? "<color=#38BDF8><b>▶ STEP 2 / 5：30年間の複利成長と木の四季変化をシミュレーション中...</b></color>"
                    : "<color=#FBBF24><b>◀ 左横のガイドパネルをご覧ください 【STEP 2 / 5：下の ▶30年タイムラプス を押そう】</b></color>";
            case GuidePhase.Step3_CompareTaxable:
                return !step3ClickedTaxable
                    ? "<color=#F87171><b>◀ 【STEP 3 / 5】 光っている [特定口座 (課税)] ボタンを押して、税金の差を比べてみよう！</b></color>"
                    : "<color=#34D399><b>◀ 【STEP 3 / 5】 赤いお札が税金消失分です！確認したら [NISA口座] ボタンに戻しましょう</b></color>";
            case GuidePhase.Step4_CompareBank:
                return !step4ClickedBank
                    ? "<color=#38BDF8><b>◀ 【STEP 4 / 5】 光っている [銀行預金 (0.1%)] ボタンを押して、預金との差を比べてみよう！</b></color>"
                    : "<color=#34D399><b>◀ 【STEP 4 / 5】 差を確認したら、光っている [標準・NISA (年5%)] ボタンに戻しましょう</b></color>";
            case GuidePhase.Step5_GrabMoney:
                return "<color=#34D399><b>◀ 【STEP 5 / 5】 目の前の机のお札に手を伸ばして、素手（またはグリップ）で掴んでみよう！</b></color>";
            default:
                return "<color=#34D399><b>★ 自由操作モード</b></color>   積立額・利回り(3%/5%/7%・銀行預金)・口座・年数を自由に変えて比較できます";
        }
    }

    // =========================================================================
    // UI生成ヘルパー
    // =========================================================================
    GameObject CreatePanelBox(Transform parent, string name, Vector2 size, Vector2 pos, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    Text CreateText(Transform parent, string name, string content, int fontSize, FontStyle style, Color color, Vector2 size, Vector2 pos, TextAnchor align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Text txt = go.GetComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.supportRichText = true;
        txt.raycastTarget = false;
        return txt;
    }

    Button CreateGuideButton(Transform parent, string name, string label, Vector2 size, Vector2 pos, Color bgColor, Color textColor, int fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(BoxCollider));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.GetComponent<Image>();
        img.color = bgColor;

        Button btn = go.GetComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        btn.colors = colors;

        BoxCollider col = go.GetComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 20f);
        col.center = Vector3.zero;

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(go.transform, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(6f, 0f);
        txtRt.offsetMax = new Vector2(-6f, 0f);

        Text txt = txtGo.GetComponent<Text>();
        txt.font = uiFont;
        txt.text = label;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = textColor;
        txt.resizeTextForBestFit = true;
        txt.resizeTextMinSize = 11;
        txt.resizeTextMaxSize = fontSize;

        return btn;
    }
}
