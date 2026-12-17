using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 新NISAシミュレーション専用のシンプル＆スタイリッシュな1画面コントロールパネル
/// ボタン式で「毎月何万円を何年間積み立てるか」を直感的に選択し、
/// 現実世界の机の上の3ゾーン札束スタックと四季を巡る時計付き樹木をリアルタイムに連動させます。
/// </summary>
public class MoneyUIController : MonoBehaviour
{
    [Header("References")]
    public MoneySpawner spawner;
    public TimePlanterController timePlanter;
    public RealWorldDeskManager deskManager;

    [Header("Header Displays")]
    public Text amountDisplayText;      // メイン金額「3,150 万円」
    public Text detailDisplayText;      // サブ説明「毎月5万円 × 15年積立...」

    [Header("Simulation Parameters")]
    public long monthlyDeposit = 50_000;     // 毎月積立額 (デフォルト5万円)
    public double annualRate = 0.05;         // 想定年利 (デフォルト5%)
    public int currentYears = 0;             // 現在の経過年数 (0〜30年)
    public bool isNisaMode = true;           // true: NISA非課税, false: 課税口座

    [Header("Monthly Deposit Controls (何万円選ぶ)")]
    public Text monthlyDepositDisplayText;
    public Button btnDepositMinus;
    public Button btnDepositPlus;
    public Button btnDeposit10k;
    public Button btnDeposit30k;
    public Button btnDeposit50k;
    public Button btnDeposit100k;
    public Button btnDeposit200k;
    public Button btnDeposit300k;

    [Header("Annual Rate Controls (銀行預金 vs 投資利回り)")]
    public Text annualRateDisplayText;
    public Button btnRateBank;               // 🏦 銀行預金 (0.1%)
    public Button btnRate3Pct;               // 堅実 (年3%)
    public Button btnRate5Pct;               // 標準・NISA (年5%)
    public Button btnRate7Pct;               // 積極 (年7%)

    [Header("3-Step Beginner Guide Bar")]
    public Text stepGuideText;
    public NisaOnboardingGuide onboardingGuide;
    private bool hasComparedRateOrTax = false;
    public bool IsTimelapsePlaying => isTimelapsePlaying;

    [Header("Years Slider & Controls (何年積み立てる)")]
    public Slider yearsSlider;               // 経過年数スライダー (0〜30年)
    public Text yearsDisplayText;            // 経過年数表示
    public Button btnYearMinus;              // -1年
    public Button btnYearPlus;               // +1年

    [Header("Account Type Controls (NISA vs 課税)")]
    public Button btnAccountNisa;
    public Button btnAccountTaxable;
    public Text nisaBreakdownText;

    [Header("Footer Actions")]
    public Button btnReset;                  // 0年にリセット
    public Button btnTimelapse;              // ▶ 30年タイムラプス再生/一時停止
    public Button btnSnapDesk;               // 📌 現実の机スナップ

    [Header("Timelapse Settings")]
    public float timelapseDuration = 27.0f;  // 0年〜30年を約27秒（1年＝約0.9秒）でゆっくり巡る
    private bool isTimelapsePlaying = false;
    private Coroutine timelapseCoroutine = null;
    private bool suppressSliderCallback = false;

    // 互換用ダミー参照
    [HideInInspector] public GameObject sliderPanel;
    [HideInInspector] public GameObject slotPanel;
    [HideInInspector] public GameObject quickPanel;
    [HideInInspector] public Button tabSliderButton;
    [HideInInspector] public Button tabSlotButton;
    [HideInInspector] public Button tabQuickButton;
    [HideInInspector] public Button spawnButton;
    [HideInInspector] public Button clearButton;
    [HideInInspector] public Text spawnButtonText;
    [HideInInspector] public Button btnModeStacked;
    [HideInInspector] public Button btnModeScatter;
    [HideInInspector] public Slider amountSlider;
    [HideInInspector] public bool isStackedMode = true;
    [HideInInspector] public DeskController deskController;

    private VRUIInteraction rightPointer;
    private VRUIInteraction leftPointer;

    void Awake()
    {
        NisaFeedbackManager.EnsureInstance();
        NisaExperimentLogger.EnsureInstance();
        EnsureRealWorldDeskManager();
        EnsureSinglePanelUI();
        EnsureOnboardingGuide();
        EnsureAllColliders();
        EnsureVRPointers();
        ApplyMonochromeTheme();
    }

    void Update()
    {
        if (rightPointer == null || leftPointer == null)
        {
            EnsureVRPointers();
        }
    }

    void Start()
    {
        if (spawner == null) spawner = FindFirstObjectByType<MoneySpawner>();
        if (timePlanter == null) timePlanter = FindFirstObjectByType<TimePlanterController>();
        if (deskManager == null) deskManager = FindFirstObjectByType<RealWorldDeskManager>();

        SetupListeners();

        if (yearsSlider != null)
        {
            currentYears = Mathf.RoundToInt(yearsSlider.value);
        }

        if (deskManager != null)
        {
            deskManager.TryDetectRealWorldDesk();
        }

        OnSimulationParametersChanged(true);
    }

    void EnsureRealWorldDeskManager()
    {
        // 架空の机が残っていれば即時破棄
        var vDesk = GameObject.Find("VirtualDesk");
        if (vDesk != null) Destroy(vDesk);
        var deskMgr = GameObject.Find("DeskManager");
        if (deskMgr != null) Destroy(deskMgr);

        if (deskManager == null)
        {
            deskManager = FindFirstObjectByType<RealWorldDeskManager>();
            if (deskManager == null)
            {
                GameObject go = new GameObject("RealWorldDeskManager");
                deskManager = go.AddComponent<RealWorldDeskManager>();
            }
        }

        // シーン内に TimePlanterController が存在しない場合は確実に自動生成する
        if (timePlanter == null)
        {
            timePlanter = FindFirstObjectByType<TimePlanterController>();
            if (timePlanter == null)
            {
                GameObject tpGo = new GameObject("TimePlanterController");
                timePlanter = tpGo.AddComponent<TimePlanterController>();
            }
        }
    }

    void EnsureOnboardingGuide()
    {
        if (onboardingGuide == null)
        {
            onboardingGuide = GetComponent<NisaOnboardingGuide>();
            if (onboardingGuide == null)
            {
                onboardingGuide = gameObject.AddComponent<NisaOnboardingGuide>();
            }
        }
        Transform mainPanel = transform.Find("MainPanel");
        onboardingGuide.Setup(this, transform, mainPanel);
    }

    /// <summary>
    /// 不要なタブやモード切替を全廃し、1枚のボタン式NISAコントロールパネルに一本化
    /// </summary>
    void EnsureSinglePanelUI()
    {
        Transform mainPanel = transform.Find("MainPanel");
        if (mainPanel == null)
        {
            var img = GetComponentInChildren<Image>(true);
            if (img != null) mainPanel = img.transform;
        }

        if (mainPanel == null) return;

        // 不要なタブバー、スロットパネル、クイックパネル、旧モード切替バーを非表示化・クリーンアップ
        Transform tabBar = mainPanel.Find("TabBar");
        if (tabBar != null) tabBar.gameObject.SetActive(false);

        Transform sPanel = mainPanel.Find("SlotPanel");
        if (sPanel != null) sPanel.gameObject.SetActive(false);

        Transform qPanel = mainPanel.Find("QuickPanel");
        if (qPanel != null) qPanel.gameObject.SetActive(false);

        Transform modeSwitchBar = mainPanel.Find("ModeSwitchBar");
        if (modeSwitchBar != null) modeSwitchBar.gameObject.SetActive(false);

        Transform modeLabel = mainPanel.Find("ModeLabel");
        if (modeLabel != null) modeLabel.gameObject.SetActive(false);

        Transform btnStacked = mainPanel.Find("BtnModeStacked");
        if (btnStacked != null) btnStacked.gameObject.SetActive(false);

        Transform btnScatter = mainPanel.Find("BtnModeScatter");
        if (btnScatter != null) btnScatter.gameObject.SetActive(false);

        Transform oldSpawn = mainPanel.Find("SpawnButton");
        if (oldSpawn != null) oldSpawn.gameObject.SetActive(false);

        Transform oldClear = mainPanel.Find("ClearButton");
        if (oldClear != null) oldClear.gameObject.SetActive(false);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        // メイン金額表示（大きいフォントで「手取り総額」だけをクリーンに表示）
        if (amountDisplayText != null)
        {
            amountDisplayText.supportRichText = true;
            amountDisplayText.fontSize = 50;
            amountDisplayText.fontStyle = FontStyle.Bold;
            amountDisplayText.resizeTextForBestFit = false;
            amountDisplayText.horizontalOverflow = HorizontalWrapMode.Wrap;
            amountDisplayText.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform amtRt = amountDisplayText.GetComponent<RectTransform>();
            if (amtRt != null) amtRt.sizeDelta = new Vector2(820f, 68f);
        }

        // サブ金額行（元本・運用益・税金/比較差額を大きくクリアに表示）
        if (detailDisplayText != null)
        {
            detailDisplayText.supportRichText = true;
            detailDisplayText.fontSize = 19;
            detailDisplayText.resizeTextForBestFit = true;
            detailDisplayText.resizeTextMinSize = 14;
            detailDisplayText.resizeTextMaxSize = 20;
            detailDisplayText.color = new Color(0.88f, 0.91f, 0.96f, 1f);
            RectTransform detRt = detailDisplayText.GetComponent<RectTransform>();
            if (detRt != null) detRt.sizeDelta = new Vector2(810f, 32f);
        }

        // --- 初心者向け3ステップ体験ガイドバー (DetailDisplay(Y=182) と SliderPanel(上端Y=110) の間に配置) ---
        Transform guideBanner = mainPanel.Find("StepGuideBanner");
        if (guideBanner == null)
        {
            GameObject bannerGo = new GameObject("StepGuideBanner", typeof(RectTransform), typeof(Image));
            bannerGo.transform.SetParent(mainPanel, false);
            guideBanner = bannerGo.transform;

            Image bannerImg = bannerGo.GetComponent<Image>();
            bannerImg.color = new Color(0.11f, 0.16f, 0.25f, 0.96f);
            bannerImg.raycastTarget = false;

            GameObject txtGo = new GameObject("StepGuideText", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(guideBanner, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(10f, 0f);
            txtRt.offsetMax = new Vector2(-10f, 0f);

            stepGuideText = txtGo.GetComponent<Text>();
            stepGuideText.font = font;
            stepGuideText.fontSize = 15;
            stepGuideText.resizeTextForBestFit = true;
            stepGuideText.resizeTextMinSize = 11;
            stepGuideText.resizeTextMaxSize = 15;
            stepGuideText.alignment = TextAnchor.MiddleCenter;
            stepGuideText.supportRichText = true;
            stepGuideText.color = Color.white;
        }
        else
        {
            stepGuideText = guideBanner.Find("StepGuideText")?.GetComponent<Text>();
        }
        RectTransform guideRt = guideBanner.GetComponent<RectTransform>();
        if (guideRt != null)
        {
            guideRt.sizeDelta = new Vector2(800f, 32f);
            guideRt.anchoredPosition = new Vector2(0f, 138f);
        }

        // SliderPanel をメインコントロールパネルとして使用
        if (sliderPanel == null)
        {
            Transform sp = mainPanel.Find("SliderPanel");
            if (sp != null) sliderPanel = sp.gameObject;
        }

        if (sliderPanel != null)
        {
            sliderPanel.SetActive(true);
            RectTransform spRt = sliderPanel.GetComponent<RectTransform>();
            spRt.sizeDelta = new Vector2(800f, 304f);
            spRt.anchoredPosition = new Vector2(0f, -42f);

            // 旧金額スライダー用ラベル群がシーン上に残っていれば非表示化して干渉を防ぐ
            string[] oldLabels = { "SliderHint", "LabelMin", "LabelMid1", "LabelMid2", "LabelMax" };
            foreach (string lbl in oldLabels)
            {
                Transform oldLbl = sliderPanel.transform.Find(lbl);
                if (oldLbl != null) oldLbl.gameObject.SetActive(false);
            }

            // --- 1段目: 毎月積立額ボタン群 (Y = 118f) ---
            Transform depRow = sliderPanel.transform.Find("DepositRow");
            if (depRow == null)
            {
                GameObject depRowGo = new GameObject("DepositRow", typeof(RectTransform));
                depRowGo.transform.SetParent(sliderPanel.transform, false);
                depRow = depRowGo.transform;

                GameObject depLblGo = new GameObject("MonthlyDepositLabel", typeof(RectTransform), typeof(Text));
                depLblGo.transform.SetParent(depRow, false);
                RectTransform dlRt = depLblGo.GetComponent<RectTransform>();
                dlRt.sizeDelta = new Vector2(240f, 32f);
                dlRt.anchoredPosition = new Vector2(-255f, 0f);
                monthlyDepositDisplayText = depLblGo.GetComponent<Text>();
                monthlyDepositDisplayText.font = font;
                monthlyDepositDisplayText.text = $"毎月積立額: <color=#FBBF24><b>{FormatYenShort(monthlyDeposit)}</b></color>";
                monthlyDepositDisplayText.fontSize = 17;
                monthlyDepositDisplayText.alignment = TextAnchor.MiddleLeft;
                monthlyDepositDisplayText.color = Color.white;

                // プリセットボタン (1万, 3万, 5万, 10万, 20万, 30万)
                btnDeposit10k  = CreateButton(depRow, "BtnDeposit10k",  "1万",  new Vector2(48f, 32f), new Vector2(-110f, 0f), font);
                btnDeposit30k  = CreateButton(depRow, "BtnDeposit30k",  "3万",  new Vector2(48f, 32f), new Vector2(-58f, 0f), font);
                btnDeposit50k  = CreateButton(depRow, "BtnDeposit50k",  "5万",  new Vector2(48f, 32f), new Vector2(-6f, 0f), font);
                btnDeposit100k = CreateButton(depRow, "BtnDeposit100k", "10万", new Vector2(56f, 32f), new Vector2(50f, 0f), font);
                btnDeposit200k = CreateButton(depRow, "BtnDeposit200k", "20万", new Vector2(56f, 32f), new Vector2(110f, 0f), font);
                btnDeposit300k = CreateButton(depRow, "BtnDeposit300k", "30万", new Vector2(56f, 32f), new Vector2(170f, 0f), font);

                // 微調整
                btnDepositMinus = CreateButton(depRow, "BtnDepositMinus", "－1万", new Vector2(66f, 32f), new Vector2(238f, 0f), font);
                btnDepositPlus  = CreateButton(depRow, "BtnDepositPlus",  "＋1万", new Vector2(66f, 32f), new Vector2(310f, 0f), font);
            }
            else
            {
                monthlyDepositDisplayText = depRow.Find("MonthlyDepositLabel")?.GetComponent<Text>();
                btnDeposit10k  = depRow.Find("BtnDeposit10k")?.GetComponent<Button>();
                btnDeposit30k  = depRow.Find("BtnDeposit30k")?.GetComponent<Button>();
                btnDeposit50k  = depRow.Find("BtnDeposit50k")?.GetComponent<Button>();
                btnDeposit100k = depRow.Find("BtnDeposit100k")?.GetComponent<Button>();
                btnDeposit200k = depRow.Find("BtnDeposit200k")?.GetComponent<Button>();
                btnDeposit300k = depRow.Find("BtnDeposit300k")?.GetComponent<Button>();
                btnDepositMinus = depRow.Find("BtnDepositMinus")?.GetComponent<Button>();
                btnDepositPlus  = depRow.Find("BtnDepositPlus")?.GetComponent<Button>();
            }
            RectTransform drRt = depRow.GetComponent<RectTransform>();
            if (drRt != null)
            {
                drRt.sizeDelta = new Vector2(760f, 36f);
                drRt.anchoredPosition = new Vector2(0f, 118f);
            }

            // --- 2段目: 運用スタイル・想定利回り選択 (銀行預金 0.1% vs 年3%/5%/7%) (Y = 64f) ---
            Transform rateRow = sliderPanel.transform.Find("RateRow");
            if (rateRow == null)
            {
                GameObject rateRowGo = new GameObject("RateRow", typeof(RectTransform));
                rateRowGo.transform.SetParent(sliderPanel.transform, false);
                rateRow = rateRowGo.transform;

                GameObject rateLblGo = new GameObject("AnnualRateLabel", typeof(RectTransform), typeof(Text));
                rateLblGo.transform.SetParent(rateRow, false);
                RectTransform rlRt = rateLblGo.GetComponent<RectTransform>();
                rlRt.sizeDelta = new Vector2(240f, 32f);
                rlRt.anchoredPosition = new Vector2(-255f, 0f);
                annualRateDisplayText = rateLblGo.GetComponent<Text>();
                annualRateDisplayText.font = font;
                annualRateDisplayText.text = $"想定利回り(年利): <color=#34D399><b>{(annualRate * 100):0.#}%</b></color>";
                annualRateDisplayText.fontSize = 16;
                annualRateDisplayText.alignment = TextAnchor.MiddleLeft;
                annualRateDisplayText.supportRichText = true;
                annualRateDisplayText.color = Color.white;

                btnRateBank = CreateButton(rateRow, "BtnRateBank", "銀行預金 (0.1%)", new Vector2(126f, 32f), new Vector2(-68f, 0f), font);
                btnRate3Pct = CreateButton(rateRow, "BtnRate3Pct", "堅実 (年3%)",       new Vector2(98f, 32f),  new Vector2(52f, 0f), font);
                btnRate5Pct = CreateButton(rateRow, "BtnRate5Pct", "標準・NISA (年5%)", new Vector2(136f, 32f), new Vector2(177f, 0f), font);
                btnRate7Pct = CreateButton(rateRow, "BtnRate7Pct", "積極 (年7%)",       new Vector2(96f, 32f),  new Vector2(301f, 0f), font);

                ConfigureCompactButtonText(btnRateBank);
                ConfigureCompactButtonText(btnRate3Pct);
                ConfigureCompactButtonText(btnRate5Pct);
                ConfigureCompactButtonText(btnRate7Pct);
            }
            else
            {
                annualRateDisplayText = rateRow.Find("AnnualRateLabel")?.GetComponent<Text>();
                btnRateBank = rateRow.Find("BtnRateBank")?.GetComponent<Button>();
                btnRate3Pct = rateRow.Find("BtnRate3Pct")?.GetComponent<Button>();
                btnRate5Pct = rateRow.Find("BtnRate5Pct")?.GetComponent<Button>();
                btnRate7Pct = rateRow.Find("BtnRate7Pct")?.GetComponent<Button>();
            }
            RectTransform rrRt = rateRow.GetComponent<RectTransform>();
            if (rrRt != null)
            {
                rrRt.sizeDelta = new Vector2(760f, 36f);
                rrRt.anchoredPosition = new Vector2(0f, 64f);
            }

            // --- 3段目: 経過年数スライダーエリア (Y = 10f) ---
            Transform yearRow = sliderPanel.transform.Find("YearRow");
            if (yearRow == null)
            {
                GameObject yearRowGo = new GameObject("YearRow", typeof(RectTransform));
                yearRowGo.transform.SetParent(sliderPanel.transform, false);
                yearRow = yearRowGo.transform;

                GameObject yrLblGo = new GameObject("YearsLabel", typeof(RectTransform), typeof(Text));
                yrLblGo.transform.SetParent(yearRow, false);
                RectTransform ylRt = yrLblGo.GetComponent<RectTransform>();
                ylRt.sizeDelta = new Vector2(240f, 32f);
                ylRt.anchoredPosition = new Vector2(-255f, 0f);
                yearsDisplayText = yrLblGo.GetComponent<Text>();
                yearsDisplayText.font = font;
                yearsDisplayText.text = "積立期間: <color=#38BDF8><b>0 年間</b></color> (2026年/20歳)";
                yearsDisplayText.fontSize = 17;
                yearsDisplayText.alignment = TextAnchor.MiddleLeft;
                yearsDisplayText.color = Color.white;

                // スライダー本体の探索または移動
                Slider sld = sliderPanel.GetComponentInChildren<Slider>(true);
                if (sld != null)
                {
                    yearsSlider = sld;
                    yearsSlider.transform.SetParent(yearRow, false);
                    RectTransform sldRt = yearsSlider.GetComponent<RectTransform>();
                    sldRt.sizeDelta = new Vector2(360f, 28f);
                    sldRt.anchoredPosition = new Vector2(40f, 0f);
                }

                btnYearMinus = CreateButton(yearRow, "BtnYearMinus", "－1年", new Vector2(66f, 32f), new Vector2(238f, 0f), font);
                btnYearPlus  = CreateButton(yearRow, "BtnYearPlus",  "＋1年", new Vector2(66f, 32f), new Vector2(310f, 0f), font);
            }
            else
            {
                yearsDisplayText = yearRow.Find("YearsLabel")?.GetComponent<Text>();
                if (yearsSlider == null) yearsSlider = yearRow.GetComponentInChildren<Slider>(true);
                btnYearMinus = yearRow.Find("BtnYearMinus")?.GetComponent<Button>();
                btnYearPlus  = yearRow.Find("BtnYearPlus")?.GetComponent<Button>();
            }
            RectTransform yrRt = yearRow.GetComponent<RectTransform>();
            if (yrRt != null)
            {
                yrRt.sizeDelta = new Vector2(760f, 38f);
                yrRt.anchoredPosition = new Vector2(0f, 10f);
            }

            // --- 4段目: NISA口座 vs 課税口座切替 (Y = -44f) ---
            Transform accRow = sliderPanel.transform.Find("AccountRow");
            if (accRow == null)
            {
                GameObject accRowGo = new GameObject("AccountRow", typeof(RectTransform));
                accRowGo.transform.SetParent(sliderPanel.transform, false);
                accRow = accRowGo.transform;

                btnAccountNisa = CreateButton(accRow, "BtnAccountNisa", "● NISA口座 (非課税)", new Vector2(230f, 34f), new Vector2(-120f, 0f), font);
                btnAccountTaxable = CreateButton(accRow, "BtnAccountTaxable", "○ 特定口座 (課税20.3%)", new Vector2(230f, 34f), new Vector2(120f, 0f), font);
            }
            else
            {
                btnAccountNisa = accRow.Find("BtnAccountNisa")?.GetComponent<Button>();
                btnAccountTaxable = accRow.Find("BtnAccountTaxable")?.GetComponent<Button>();
            }
            RectTransform arRt = accRow.GetComponent<RectTransform>();
            if (arRt != null)
            {
                arRt.sizeDelta = new Vector2(760f, 36f);
                arRt.anchoredPosition = new Vector2(0f, -44f);
            }

            // --- 5段目: 資産内訳 ハイライトサマリーボックス (Y = -102f) ---
            Transform bdBox = sliderPanel.transform.Find("NisaBreakdownBox");
            if (bdBox == null)
            {
                GameObject boxGo = new GameObject("NisaBreakdownBox", typeof(RectTransform), typeof(Image));
                boxGo.transform.SetParent(sliderPanel.transform, false);
                bdBox = boxGo.transform;
                Image boxImg = boxGo.GetComponent<Image>();
                boxImg.color = new Color(0.04f, 0.06f, 0.11f, 0.94f);
                boxImg.raycastTarget = false;
            }
            RectTransform boxRt = bdBox.GetComponent<RectTransform>();
            if (boxRt != null)
            {
                boxRt.sizeDelta = new Vector2(770f, 40f);
                boxRt.anchoredPosition = new Vector2(0f, -102f);
            }

            Transform bdGo = bdBox.Find("NisaBreakdownLabel") ?? sliderPanel.transform.Find("NisaBreakdownLabel");
            if (bdGo == null)
            {
                GameObject bGo = new GameObject("NisaBreakdownLabel", typeof(RectTransform), typeof(Text));
                bGo.transform.SetParent(bdBox, false);
                bdGo = bGo.transform;
                nisaBreakdownText = bGo.GetComponent<Text>();
                nisaBreakdownText.font = font;
                nisaBreakdownText.fontSize = 18;
                nisaBreakdownText.resizeTextForBestFit = true;
                nisaBreakdownText.resizeTextMinSize = 14;
                nisaBreakdownText.resizeTextMaxSize = 19;
                nisaBreakdownText.alignment = TextAnchor.MiddleCenter;
                nisaBreakdownText.supportRichText = true;
                nisaBreakdownText.color = Color.white;
            }
            else
            {
                if (bdGo.parent != bdBox) bdGo.SetParent(bdBox, false);
                nisaBreakdownText = bdGo.GetComponent<Text>();
                if (nisaBreakdownText != null)
                {
                    nisaBreakdownText.fontSize = 18;
                    nisaBreakdownText.resizeTextForBestFit = true;
                    nisaBreakdownText.resizeTextMinSize = 14;
                    nisaBreakdownText.resizeTextMaxSize = 19;
                }
            }
            RectTransform bRt = bdGo.GetComponent<RectTransform>();
            if (bRt != null)
            {
                bRt.anchorMin = Vector2.zero;
                bRt.anchorMax = Vector2.one;
                bRt.offsetMin = new Vector2(12f, 0f);
                bRt.offsetMax = new Vector2(-12f, 0f);
            }
        }

        // --- フッター: リセットボタン & タイムラプスボタン & 現実の机スナップボタン (Y = -242f) ---
        Transform footArea = mainPanel.Find("FooterArea");
        if (footArea == null)
        {
            GameObject footGo = new GameObject("FooterArea", typeof(RectTransform));
            footGo.transform.SetParent(mainPanel, false);
            footArea = footGo.transform;

            btnReset = CreateButton(footArea, "BtnReset", "↺ 0年目に戻す", new Vector2(150f, 34f), new Vector2(-235f, 0f), font);
            btnTimelapse = CreateButton(footArea, "BtnTimelapse", "▶ 30年タイムラプス", new Vector2(210f, 34f), new Vector2(-20f, 0f), font);
            btnSnapDesk = CreateButton(footArea, "BtnSnapDesk", "現実の机にスナップ", new Vector2(195f, 34f), new Vector2(215f, 0f), font);
        }
        else
        {
            btnReset = footArea.Find("BtnReset")?.GetComponent<Button>();
            btnTimelapse = footArea.Find("BtnTimelapse")?.GetComponent<Button>();
            btnSnapDesk = footArea.Find("BtnSnapDesk")?.GetComponent<Button>();

            if (btnTimelapse == null)
            {
                btnTimelapse = CreateButton(footArea, "BtnTimelapse", "▶ 30年タイムラプス", new Vector2(210f, 34f), new Vector2(-20f, 0f), font);
            }
            if (btnReset != null)
            {
                RectTransform rRt = btnReset.GetComponent<RectTransform>();
                rRt.sizeDelta = new Vector2(150f, 34f);
                rRt.anchoredPosition = new Vector2(-235f, 0f);
            }
            if (btnSnapDesk != null)
            {
                RectTransform sRt = btnSnapDesk.GetComponent<RectTransform>();
                sRt.sizeDelta = new Vector2(195f, 34f);
                sRt.anchoredPosition = new Vector2(215f, 0f);
            }
        }
        RectTransform fRt = footArea.GetComponent<RectTransform>();
        if (fRt != null)
        {
            fRt.sizeDelta = new Vector2(760f, 40f);
            fRt.anchoredPosition = new Vector2(0f, -242f);
        }
        UpdateTimelapseButtonVisual();
    }

    Button CreateButton(Transform parent, string name, string label, Vector2 size, Vector2 pos, Font font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.GetComponent<Image>();
        img.color = new Color(0.16f, 0.18f, 0.22f, 0.95f);

        Button btn = go.GetComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        btn.colors = colors;

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(go.transform, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        Text txt = txtGo.GetComponent<Text>();
        txt.font = font;
        txt.text = label;
        txt.fontSize = 15;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = new Color(0.9f, 0.92f, 0.96f, 1f);

        return btn;
    }

    void ConfigureCompactButtonText(Button btn)
    {
        if (btn == null) return;
        Text txt = btn.GetComponentInChildren<Text>();
        if (txt != null)
        {
            txt.fontSize = 14;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = 15;
        }
    }

    void EnsureAllColliders()
    {
        var buttons = GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            var col = btn.GetComponent<BoxCollider>();
            if (col == null)
            {
                col = btn.gameObject.AddComponent<BoxCollider>();
            }
            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null && col != null)
            {
                col.size = new Vector3(rt.rect.width, rt.rect.height, 20f);
                col.center = Vector3.zero;
            }
        }

        var sliders = GetComponentsInChildren<Slider>(true);
        foreach (var s in sliders)
        {
            // 子オブジェクトの不要コライダーを削除して親スライダーにヒットを集約
            var childCols = s.GetComponentsInChildren<Collider>(true);
            foreach (var cc in childCols)
            {
                if (cc.gameObject != s.gameObject) Destroy(cc);
            }

            var col = s.GetComponent<BoxCollider>();
            if (col == null)
            {
                col = s.gameObject.AddComponent<BoxCollider>();
            }
            RectTransform rt = s.GetComponent<RectTransform>();
            if (rt != null && col != null)
            {
                // スライダーを掴みやすいように縦幅・奥行きに十分な厚みを持たせる
                col.size = new Vector3(rt.rect.width + 30f, Mathf.Max(rt.rect.height * 3.0f, 60f), 40f);
                col.center = Vector3.zero;
            }
        }
    }

    void EnsureVRPointers()
    {
        // シーン内の OVRControllerHelper の左右設定が m_controller=3 (All) になっていて
        // 両手とも右コントローラーの見た目になる問題を自動修正
        var helpers = FindObjectsByType<OVRControllerHelper>(FindObjectsSortMode.None);
        foreach (var h in helpers)
        {
            if (h == null) continue;
            string pName = h.transform.parent != null ? h.transform.parent.name : "";
            if (pName.Contains("Left"))
            {
                h.m_controller = OVRInput.Controller.LTouch;
            }
            else if (pName.Contains("Right"))
            {
                h.m_controller = OVRInput.Controller.RTouch;
            }
        }

        // シーン内の OVRGrabber の掴み判定半径を広げて、お札の一塊を手で掴みやすく調整
        var grabbers = FindObjectsByType<OVRGrabber>(FindObjectsSortMode.None);
        foreach (var g in grabbers)
        {
            if (g == null) continue;
            var sc = g.GetComponent<SphereCollider>();
            if (sc != null)
            {
                sc.isTrigger = true;
                sc.radius = Mathf.Max(sc.radius, 0.08f);
            }
        }

        // 素手（ハンドトラッキング）＆コントローラー両対応の BareHandMoneyGrabber を右手・左手のアンカーにセットアップ
        var rig = FindFirstObjectByType<OVRCameraRig>();
        if (rig != null)
        {
            Transform rHandAnchor = rig.rightHandAnchor != null ? rig.rightHandAnchor : rig.rightControllerAnchor;
            if (rHandAnchor != null)
            {
                var rBare = rHandAnchor.GetComponent<BareHandMoneyGrabber>();
                if (rBare == null) rBare = rHandAnchor.gameObject.AddComponent<BareHandMoneyGrabber>();
                rBare.Setup(true);
            }

            Transform lHandAnchor = rig.leftHandAnchor != null ? rig.leftHandAnchor : rig.leftControllerAnchor;
            if (lHandAnchor != null)
            {
                var lBare = lHandAnchor.GetComponent<BareHandMoneyGrabber>();
                if (lBare == null) lBare = lHandAnchor.gameObject.AddComponent<BareHandMoneyGrabber>();
                lBare.Setup(false);
            }
        }

        // シーン内の既存のポインターを右手用・左手用でそれぞれ再利用し、重複があれば破棄
        var allInteractions = FindObjectsByType<VRUIInteraction>(FindObjectsSortMode.None);
        foreach (var inter in allInteractions)
        {
            if (inter == null) continue;
            if (inter.hand == VRUIInteraction.HandType.Right)
            {
                if (rightPointer == null)
                {
                    rightPointer = inter;
                }
                else if (rightPointer != inter)
                {
                    inter.enabled = false;
                    inter.gameObject.SetActive(false);
                    Destroy(inter.gameObject);
                }
            }
            else if (inter.hand == VRUIInteraction.HandType.Left)
            {
                if (leftPointer == null)
                {
                    leftPointer = inter;
                }
                else if (leftPointer != inter)
                {
                    inter.enabled = false;
                    inter.gameObject.SetActive(false);
                    Destroy(inter.gameObject);
                }
            }
        }

        if (rightPointer == null)
        {
            var rPointerGo = new GameObject("VRPointer_Right");
            rightPointer = rPointerGo.AddComponent<VRUIInteraction>();
        }
        rightPointer.gameObject.name = "VRPointer_Right";
        rightPointer.gameObject.SetActive(true);
        rightPointer.enabled = true;
        rightPointer.Setup(VRUIInteraction.HandType.Right);

        if (leftPointer == null)
        {
            var lPointerGo = new GameObject("VRPointer_Left");
            leftPointer = lPointerGo.AddComponent<VRUIInteraction>();
        }
        leftPointer.gameObject.name = "VRPointer_Left";
        leftPointer.gameObject.SetActive(true);
        leftPointer.enabled = true;
        leftPointer.Setup(VRUIInteraction.HandType.Left);
    }

    void ApplyMonochromeTheme()
    {
        Image[] allImages = GetComponentsInChildren<Image>(true);
        foreach (var img in allImages)
        {
            if (img.gameObject.name == "MainPanel")
            {
                img.color = new Color(0.07f, 0.08f, 0.1f, 0.96f);
            }
        }
    }

    void SetupListeners()
    {
        if (yearsSlider != null)
        {
            yearsSlider.minValue = 0;
            yearsSlider.maxValue = 30;
            yearsSlider.wholeNumbers = true;
            yearsSlider.value = currentYears;
            yearsSlider.onValueChanged.RemoveAllListeners();
            yearsSlider.onValueChanged.AddListener(OnYearsSliderChanged);
        }

        // 毎月積立額プリセットボタン
        if (btnDeposit10k != null)  btnDeposit10k.onClick.AddListener(() => SetMonthlyDeposit(10_000));
        if (btnDeposit30k != null)  btnDeposit30k.onClick.AddListener(() => SetMonthlyDeposit(30_000));
        if (btnDeposit50k != null)  btnDeposit50k.onClick.AddListener(() => SetMonthlyDeposit(50_000));
        if (btnDeposit100k != null) btnDeposit100k.onClick.AddListener(() => SetMonthlyDeposit(100_000));
        if (btnDeposit200k != null) btnDeposit200k.onClick.AddListener(() => SetMonthlyDeposit(200_000));
        if (btnDeposit300k != null) btnDeposit300k.onClick.AddListener(() => SetMonthlyDeposit(300_000));

        // 毎月積立額微調整ボタン
        if (btnDepositMinus != null) btnDepositMinus.onClick.AddListener(() => ChangeMonthlyDeposit(-10_000));
        if (btnDepositPlus != null)  btnDepositPlus.onClick.AddListener(() => ChangeMonthlyDeposit(10_000));

        // 運用スタイル・想定利回り切替ボタン
        if (btnRateBank != null) btnRateBank.onClick.AddListener(() => SetAnnualRate(0.001));
        if (btnRate3Pct != null) btnRate3Pct.onClick.AddListener(() => SetAnnualRate(0.03));
        if (btnRate5Pct != null) btnRate5Pct.onClick.AddListener(() => SetAnnualRate(0.05));
        if (btnRate7Pct != null) btnRate7Pct.onClick.AddListener(() => SetAnnualRate(0.07));

        // 年数微調整ボタン
        if (btnYearMinus != null) btnYearMinus.onClick.AddListener(() => ChangeYears(-1));
        if (btnYearPlus != null)  btnYearPlus.onClick.AddListener(() => ChangeYears(1));

        // 口座種別切替ボタン
        if (btnAccountNisa != null)    btnAccountNisa.onClick.AddListener(() => SetAccountType(true));
        if (btnAccountTaxable != null) btnAccountTaxable.onClick.AddListener(() => SetAccountType(false));

        // フッターアクション
        if (btnReset != null) btnReset.onClick.AddListener(OnResetClicked);
        if (btnTimelapse != null) btnTimelapse.onClick.AddListener(OnTimelapseClicked);
        if (btnSnapDesk != null) btnSnapDesk.onClick.AddListener(OnSnapDeskClicked);
    }

    public void SetMonthlyDeposit(long amount)
    {
        long newDeposit = System.Math.Clamp(amount, 10_000, 300_000);
        bool changed = (newDeposit != monthlyDeposit);
        monthlyDeposit = newDeposit;
        OnSimulationParametersChanged();
        if (changed)
        {
            NisaExperimentLogger.EnsureInstance().RecordDepositChange(monthlyDeposit);
        }
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyDepositChanged(monthlyDeposit);
        }
    }

    public void ChangeMonthlyDeposit(long delta)
    {
        SetMonthlyDeposit(monthlyDeposit + delta);
    }

    public void ChangeYears(int delta)
    {
        StopTimelapse(false);
        int newYears = Mathf.Clamp(currentYears + delta, 0, 30);
        bool changed = (newYears != currentYears);
        suppressSliderCallback = true;
        if (yearsSlider != null) yearsSlider.value = newYears;
        suppressSliderCallback = false;
        currentYears = newYears;
        OnSimulationParametersChanged(true);
        if (changed)
        {
            NisaFeedbackManager.EnsureInstance().PlayYearTick(currentYears);
            NisaExperimentLogger.EnsureInstance().RecordYearManualAdjust(currentYears);
        }
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyYearsManuallyChanged(currentYears);
        }
    }

    public void SetAccountType(bool isNisa)
    {
        bool changed = (isNisaMode != isNisa);
        isNisaMode = isNisa;
        if (!isNisa)
        {
            hasComparedRateOrTax = true;
        }
        OnSimulationParametersChanged();
        if (changed)
        {
            NisaFeedbackManager.EnsureInstance().PlayAccountSwitch(isNisaMode);
            NisaExperimentLogger.EnsureInstance().RecordAccountSwitch(isNisaMode);
        }
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyAccountTypeChanged(isNisaMode);
        }
    }

    public void SetAnnualRate(double rate)
    {
        double clamped = System.Math.Clamp(rate, 0.0, 0.20);
        bool changed = System.Math.Abs(annualRate - clamped) > 0.0001;
        annualRate = clamped;
        if (System.Math.Abs(annualRate - 0.05) > 0.0001)
        {
            hasComparedRateOrTax = true;
        }
        OnSimulationParametersChanged(true);
        if (changed)
        {
            NisaFeedbackManager.EnsureInstance().PlayRateSwitch(annualRate);
            NisaExperimentLogger.EnsureInstance().RecordRateSwitch(annualRate);
        }
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyRateChanged(annualRate);
        }
    }

    public void OnYearsSliderChanged(float val)
    {
        if (suppressSliderCallback) return;
        StopTimelapse(false);
        int newYears = Mathf.Clamp(Mathf.RoundToInt(val), 0, 30);
        bool changed = (newYears != currentYears);
        currentYears = newYears;
        OnSimulationParametersChanged(true);
        if (changed)
        {
            NisaFeedbackManager.EnsureInstance().PlayYearTick(currentYears);
            NisaExperimentLogger.EnsureInstance().RecordYearManualAdjust(currentYears);
        }
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyYearsManuallyChanged(currentYears);
        }
    }

    public void OnSimulationParametersChanged(bool immediateTree = false, float yearDuration = 0.416f)
    {
        // 1. NisaCompoundCalculator で計算
        var result = NisaCompoundCalculator.Calculate(monthlyDeposit, annualRate, currentYears);

        // 2. 四季を巡るリアル樹木＆タイムクロック（TimePlanterController）と連携
        if (timePlanter != null)
        {
            if (isTimelapsePlaying && !immediateTree)
            {
                timePlanter.PlayOneYearFourSeasons(currentYears, yearDuration, 2026, 20);
            }
            else
            {
                timePlanter.UpdateTimePlanter(currentYears, 2026, 20, true);
            }
        }

        // 3. 机の上の3ゾーン札束スタック（MoneySpawner）とリアルタイム連携
        if (spawner != null)
        {
            spawner.SetBankMode(annualRate <= 0.005);
            spawner.SpawnLayeredNisaStack(result.PrincipalAmount, result.NetProfitAmount, result.TaxAmount, isNisaMode);
        }

        // 4. UI 表示・実験ロガー状態スナップショットのリアルタイム更新
        UpdateNisaUI(result);
        UpdateDepositButtonsVisual();
        UpdateRateButtonsVisual();
        UpdateAccountButtonsVisual();
        UpdateStepGuideVisual();
        long displayedTotal = (isNisaMode || annualRate <= 0.005) ? result.TotalAmount : result.TaxableTotalAmount;
        NisaExperimentLogger.EnsureInstance().UpdateLatestState(monthlyDeposit, annualRate, currentYears, isNisaMode, displayedTotal);
    }

    void UpdateDepositButtonsVisual()
    {
        if (monthlyDepositDisplayText != null)
        {
            monthlyDepositDisplayText.text = $"毎月積立額: <color=#FBBF24><b>{FormatYenShort(monthlyDeposit)}</b></color>";
        }

        HighlightDepositButton(btnDeposit10k,  monthlyDeposit == 10_000);
        HighlightDepositButton(btnDeposit30k,  monthlyDeposit == 30_000);
        HighlightDepositButton(btnDeposit50k,  monthlyDeposit == 50_000);
        HighlightDepositButton(btnDeposit100k, monthlyDeposit == 100_000);
        HighlightDepositButton(btnDeposit200k, monthlyDeposit == 200_000);
        HighlightDepositButton(btnDeposit300k, monthlyDeposit == 300_000);
    }

    void UpdateRateButtonsVisual()
    {
        bool isBank = annualRate <= 0.005;
        if (annualRateDisplayText != null)
        {
            annualRateDisplayText.text = isBank
                ? "運用スタイル: <color=#94A3B8><b>銀行預金 (0.1%)</b></color>"
                : $"想定利回り(年利): <color=#34D399><b>{(annualRate * 100):0.#}%</b></color>";
        }

        Color goldActive = new Color(0.95f, 0.82f, 0.25f, 1f);
        Color slateCyanActive = new Color(0.38f, 0.72f, 0.92f, 1f);

        HighlightSelectableButton(btnRateBank, isBank, slateCyanActive);
        HighlightSelectableButton(btnRate3Pct, System.Math.Abs(annualRate - 0.03) < 0.001, goldActive);
        HighlightSelectableButton(btnRate5Pct, System.Math.Abs(annualRate - 0.05) < 0.001, goldActive);
        HighlightSelectableButton(btnRate7Pct, System.Math.Abs(annualRate - 0.07) < 0.001, goldActive);
    }

    public void UpdateBannerFromGuide(string msg)
    {
        if (stepGuideText != null && !string.IsNullOrEmpty(msg))
        {
            stepGuideText.text = msg;
        }
    }

    void UpdateStepGuideVisual()
    {
        if (stepGuideText == null) return;

        if (onboardingGuide != null)
        {
            stepGuideText.text = onboardingGuide.GetTopBannerMessage();
            return;
        }

        if (currentYears == 0)
        {
            stepGuideText.text = "<color=#FBBF24><b>▶ STEP 1:</b> 積立額・利回りを選ぶ</color>   |   <color=#38BDF8><b>STEP 2:</b> [▶ 30年タイムラプス] で成長を見る</color>   |   <color=#94A3B8>STEP 3: 税金や銀行預金と比べる</color>";
        }
        else if (isTimelapsePlaying)
        {
            stepGuideText.text = "<color=#94A3B8>● STEP 1 完了</color>   |   <color=#FBBF24><b>▶ STEP 2: 30年の複利成長と四季の移り変わりを体感中...</b></color>   |   <color=#94A3B8>STEP 3: 税金や銀行預金と比べる</color>";
        }
        else if (!hasComparedRateOrTax)
        {
            stepGuideText.text = "<color=#34D399>● STEP 1・2 完了</color>   |   <color=#FBBF24><b>▶ STEP 3: [特定口座] や [銀行預金] を押して差を比べ、お札を素手で掴んでみよう！</b></color>";
        }
        else
        {
            stepGuideText.text = "<color=#34D399><b>★ 全ステップ体験中！</b></color> 目の前の金色の札束（増えたお金）や赤色の税金分を素手で掴んで量感を確かめてみましょう";
        }
    }

    void HighlightDepositButton(Button btn, bool isSelected)
    {
        HighlightSelectableButton(btn, isSelected, new Color(0.95f, 0.82f, 0.25f, 1f));
    }

    void HighlightSelectableButton(Button btn, bool isSelected, Color selectedBgColor)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        Text txt = btn.GetComponentInChildren<Text>();

        if (img != null)
        {
            img.color = isSelected ? selectedBgColor : new Color(0.16f, 0.18f, 0.22f, 1f);
        }
        if (txt != null)
        {
            txt.color = isSelected ? new Color(0.08f, 0.08f, 0.1f, 1f) : new Color(0.85f, 0.88f, 0.92f, 1f);
            txt.fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    void UpdateAccountButtonsVisual()
    {
        if (btnAccountNisa != null)
        {
            Image img = btnAccountNisa.GetComponent<Image>();
            Text txt = btnAccountNisa.GetComponentInChildren<Text>();
            if (img != null) img.color = isNisaMode ? new Color(0.12f, 0.40f, 0.25f, 1f) : new Color(0.15f, 0.17f, 0.21f, 1f);
            if (txt != null)
            {
                txt.color = isNisaMode ? Color.white : new Color(0.65f, 0.68f, 0.72f, 1f);
                txt.text = isNisaMode ? "● NISA口座 (非課税メリット)" : "○ NISA口座 (非課税)";
                txt.fontStyle = isNisaMode ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        if (btnAccountTaxable != null)
        {
            Image img = btnAccountTaxable.GetComponent<Image>();
            Text txt = btnAccountTaxable.GetComponentInChildren<Text>();
            if (img != null) img.color = !isNisaMode ? new Color(0.45f, 0.15f, 0.15f, 1f) : new Color(0.15f, 0.17f, 0.21f, 1f);
            if (txt != null)
            {
                txt.color = !isNisaMode ? Color.white : new Color(0.65f, 0.68f, 0.72f, 1f);
                txt.text = !isNisaMode ? "● 特定口座 (税金20.3%徴収)" : "○ 特定口座 (課税)";
                txt.fontStyle = !isNisaMode ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }

    public void UpdateNisaUI(NisaCompoundCalculator.Result result)
    {
        int currentYear = 2026 + result.Years;
        int currentAge = 20 + result.Years;
        bool isBankMode = annualRate <= 0.005;

        if (isBankMode && result.Years > 0)
        {
            var nisa5Result = NisaCompoundCalculator.Calculate(monthlyDeposit, 0.05, currentYears);
            long diffWithNisa = System.Math.Max(0, nisa5Result.TotalAmount - result.TotalAmount);

            if (amountDisplayText != null)
            {
                amountDisplayText.text = $"<color=#CBD5E1>{FormatYenLarge(result.TotalAmount)}</color>";
            }

            if (detailDisplayText != null)
            {
                detailDisplayText.text = $"【銀行預金・年0.1%】 積立元本 {FormatYenShort(result.PrincipalAmount)}  ＋  利息 +{FormatYenShort(result.GrossProfitAmount)} （<color=#FBBF24>年5%のNISAなら +{FormatYenShort(diffWithNisa)} 増</color>）";
            }

            if (yearsDisplayText != null)
            {
                yearsDisplayText.text = $"積立期間: <color=#38BDF8><b>{result.Years} 年間</b></color> （{currentYear}年 / {currentAge}歳）";
            }

            if (nisaBreakdownText != null)
            {
                nisaBreakdownText.text = $"積立元本 <b>{FormatYenShort(result.PrincipalAmount)}</b>   ｜   利息 <color=#94A3B8><b>+{FormatYenShort(result.GrossProfitAmount)}</b></color>   ｜   <color=#FBBF24><b>標準NISAとの差額 -{FormatYenShort(diffWithNisa)}</b></color>";
            }
            return;
        }

        if (amountDisplayText != null)
        {
            if (result.Years == 0)
            {
                amountDisplayText.text = $"<color=#FFFFFF>{FormatYenLarge(0)}</color>";
            }
            else if (isNisaMode)
            {
                amountDisplayText.text = $"<color=#FFFFFF>{FormatYenLarge(result.TotalAmount)}</color>";
            }
            else
            {
                amountDisplayText.text = $"<color=#FCA5A5>{FormatYenLarge(result.TaxableTotalAmount)}</color>";
            }
        }

        if (detailDisplayText != null)
        {
            if (result.Years == 0)
            {
                string styleName = isBankMode ? "銀行預金 (年0.1%)" : $"想定年利 {(annualRate * 100):0.#}%";
                detailDisplayText.text = $"★ スタート設定: 毎月 {FormatYenShort(monthlyDeposit)} / {styleName}  ―  [▶ 30年タイムラプス] またはスライダーで開始";
            }
            else if (isNisaMode)
            {
                detailDisplayText.text = $"【NISA口座・非課税】 積立元本 {FormatYenShort(result.PrincipalAmount)}  ＋  増えたお金 <color=#FBBF24>+{FormatYenShort(result.GrossProfitAmount)}</color> （<color=#34D399>税金 0円！</color>）";
            }
            else
            {
                detailDisplayText.text = $"【特定口座・課税】 積立元本 {FormatYenShort(result.PrincipalAmount)}  ＋  手取り利益 <color=#FBBF24>+{FormatYenShort(result.NetProfitAmount)}</color> （<color=#F87171>税金 -{FormatYenShort(result.TaxAmount)} 消失</color>）";
            }
        }

        if (yearsDisplayText != null)
        {
            yearsDisplayText.text = $"積立期間: <color=#38BDF8><b>{result.Years} 年間</b></color> （{currentYear}年 / {currentAge}歳）";
        }

        if (nisaBreakdownText != null)
        {
            long displayProfit = isNisaMode ? result.GrossProfitAmount : result.NetProfitAmount;
            string taxBreakdown = isNisaMode
                ? $"NISA節税恩恵 <color=#34D399><b>+{FormatYenShort(result.TaxAmount)}</b></color>"
                : $"税金消失(20.3%) <color=#F87171><b>-{FormatYenShort(result.TaxAmount)}</b></color>";

            nisaBreakdownText.text = $"積立元本 <b>{FormatYenShort(result.PrincipalAmount)}</b>   ｜   {(isNisaMode ? "増えたお金" : "手取り運用益")} <color=#FBBF24><b>+{FormatYenShort(displayProfit)}</b></color>   ｜   {taxBreakdown}";
        }
    }

    void OnResetClicked()
    {
        StopTimelapse(false);
        suppressSliderCallback = true;
        if (yearsSlider != null) yearsSlider.value = 0;
        suppressSliderCallback = false;
        currentYears = 0;
        OnSimulationParametersChanged(true);
    }

    void OnTimelapseClicked()
    {
        if (isTimelapsePlaying)
        {
            StopTimelapse(false);
        }
        else
        {
            StartTimelapse();
        }
    }

    public void StartTimelapse()
    {
        StopTimelapse(false);
        isTimelapsePlaying = true;
        UpdateTimelapseButtonVisual();
        if (onboardingGuide != null)
        {
            onboardingGuide.NotifyTimelapseStarted();
        }
        UpdateStepGuideVisual();
        NisaExperimentLogger.EnsureInstance().RecordTimelapseStart(monthlyDeposit, annualRate, isNisaMode);
        timelapseCoroutine = StartCoroutine(TimelapseRoutine());
    }

    public void StopTimelapse(bool hidePlanter = false)
    {
        if (timelapseCoroutine != null)
        {
            StopCoroutine(timelapseCoroutine);
            timelapseCoroutine = null;
        }
        if (isTimelapsePlaying)
        {
            isTimelapsePlaying = false;
            UpdateTimelapseButtonVisual();
            UpdateStepGuideVisual();
        }
        if (timePlanter != null)
        {
            if (hidePlanter)
            {
                timePlanter.SetPlanterVisible(false);
            }
            else
            {
                timePlanter.SetParticlesActive(false);
            }
        }
    }

    IEnumerator TimelapseRoutine()
    {
        // タイムラプス開始時に木＆時計をポップアップ出現させる！
        if (timePlanter != null)
        {
            timePlanter.SetPlanterVisible(true, true);
            timePlanter.SetParticlesActive(true);
        }

        // すでに30年目（最後）に到達している状態から再生を押した場合は、0年目（種・双葉🌱）に戻してからスタート
        if (currentYears >= 30)
        {
            currentYears = 0;
            suppressSliderCallback = true;
            if (yearsSlider != null) yearsSlider.value = 0;
            suppressSliderCallback = false;
            if (timePlanter != null) timePlanter.UpdateTimePlanter(0, 2026, 20, true);
            OnSimulationParametersChanged(true);
            yield return new WaitForSeconds(0.35f);
        }
        else if (timePlanter != null)
        {
            timePlanter.UpdateTimePlanter(currentYears, 2026, 20, true);
        }

        // Inspectorに旧デフォルト値(12.5秒など)が残っている場合も27秒（24〜30秒レンジ）に補正
        float effectiveDuration = (timelapseDuration < 20f) ? 27.0f : Mathf.Clamp(timelapseDuration, 24f, 30f);
        // 0年〜30年を effectiveDuration (デフォルト27.0秒) で進行（1年あたり約0.9秒）
        float stepInterval = effectiveDuration / 30f;

        if (timePlanter != null)
        {
            timePlanter.animationDuration = stepInterval;
        }

        while (currentYears < 30 && isTimelapsePlaying)
        {
            currentYears++;
            suppressSliderCallback = true;
            if (yearsSlider != null) yearsSlider.value = currentYears;
            suppressSliderCallback = false;

            // 1年進むごとに「春🌸→夏🌿→秋🍁→冬❄️」と4シーズンを駆け巡りながら木が成長＆札束が増加！
            OnSimulationParametersChanged(false, stepInterval);
            NisaFeedbackManager.EnsureInstance().PlayYearTick(currentYears);

            yield return new WaitForSeconds(stepInterval);
            if (!isTimelapsePlaying) break;
        }

        // 30年目に到達して完了したときは、完成した大樹（黄金の果実つき）のまま机の上に残す
        bool completed = (currentYears >= 30 && isTimelapsePlaying);
        isTimelapsePlaying = false;
        timelapseCoroutine = null;
        UpdateTimelapseButtonVisual();
        UpdateStepGuideVisual();
        if (completed)
        {
            NisaExperimentLogger.EnsureInstance().RecordTimelapseComplete(monthlyDeposit, annualRate, currentYears, isNisaMode);
        }
    }

    void UpdateTimelapseButtonVisual()
    {
        if (btnTimelapse == null) return;
        Image img = btnTimelapse.GetComponent<Image>();
        Text txt = btnTimelapse.GetComponentInChildren<Text>();

        if (img != null)
        {
            img.color = isTimelapsePlaying
                ? new Color(0.85f, 0.35f, 0.12f, 1f) // 再生中: 目立つアンバーオレンジ
                : new Color(0.14f, 0.36f, 0.56f, 1f); // 待機中: 爽やかなスカイブルー
        }
        if (txt != null)
        {
            txt.color = Color.white;
            txt.fontStyle = FontStyle.Bold;
            txt.text = isTimelapsePlaying ? "⏸ タイムラプス停止" : "▶ 30年タイムラプス";
        }
    }

    public void SnapDeskFromGuide()
    {
        OnSnapDeskClicked();
    }

    public void ResetToInitialForGuide()
    {
        StopTimelapse(false);
        monthlyDeposit = 50_000;
        annualRate = 0.05;
        isNisaMode = true;
        hasComparedRateOrTax = false;
        suppressSliderCallback = true;
        if (yearsSlider != null) yearsSlider.value = 0;
        suppressSliderCallback = false;
        currentYears = 0;
        OnSimulationParametersChanged(true);
    }

    /// <summary>
    /// ステップ2をスキップして比較ステップ(STEP 3/4/5)に進んだ場合でも、お札が机に出ている状態で比較できるよう条件を整える
    /// </summary>
    public void PrepareStateForGuideStep(int minRequiredYears, int fallbackYears, bool ensureNisa, bool ensureStandardRate)
    {
        StopTimelapse(false);
        bool modified = false;

        if (currentYears < minRequiredYears)
        {
            currentYears = fallbackYears;
            suppressSliderCallback = true;
            if (yearsSlider != null) yearsSlider.value = currentYears;
            suppressSliderCallback = false;
            modified = true;
        }
        if (ensureNisa && !isNisaMode)
        {
            isNisaMode = true;
            modified = true;
        }
        if (ensureStandardRate && annualRate <= 0.005)
        {
            annualRate = 0.05;
            modified = true;
        }

        if (modified)
        {
            OnSimulationParametersChanged(true);
        }
    }

    void OnSnapDeskClicked()
    {
        if (RealWorldDeskManager.Instance != null)
        {
            // プレイヤーの視線の目の前の高さ70cm位置に机を即座に再配置
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            camFwd.y = 0;
            camFwd.Normalize();

            Vector3 newDeskPos = camPos + camFwd * 0.70f;
            newDeskPos.y = 0.70f; // 一般的なデスク天板高

            RealWorldDeskManager.Instance.SetDeskSurfacePosition(newDeskPos);
        }
    }

    public static string FormatYenLarge(long amount)
    {
        if (amount >= 100_000_000)
        {
            long oku = amount / 100_000_000;
            long man = (amount % 100_000_000) / 10_000;
            return man > 0 ? $"{oku}億 {man:N0}万円" : $"{oku}億円";
        }
        else if (amount >= 10_000)
        {
            return $"{(amount / 10_000):N0} 万円";
        }
        return $"{amount:N0} 円";
    }

    public static string FormatYenShort(long amount)
    {
        if (amount >= 100_000_000)
        {
            long oku = amount / 100_000_000;
            long man = (amount % 100_000_000) / 10_000;
            return man > 0 ? $"{oku}億 {man:N0}万円" : $"{oku}億円";
        }
        else if (amount >= 10_000)
        {
            return $"{(amount / 10_000):N0} 万円";
        }
        return $"{amount:N0} 円";
    }
}
