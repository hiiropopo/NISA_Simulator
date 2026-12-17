using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public class SetupMoneyUI : Editor
{
    private static Sprite defaultSprite;

    static SetupMoneyUI()
    {
        EditorApplication.delayCall += AutoSetup;
    }

    private static void AutoSetup()
    {
        if (Object.FindFirstObjectByType<MoneySpawner>() != null)
        {
            var existing = GameObject.Find("MoneyCanvas");
            // コライダーや最新のボタン配置があるか確認
            if (existing == null || existing.GetComponentInChildren<BoxCollider>() == null)
            {
                CreateOrUpdateUI();
            }
        }
    }

    private static Sprite GetWhiteSprite()
    {
        if (defaultSprite == null)
        {
            Texture2D tex = new Texture2D(2, 2);
            tex.SetPixels(new Color[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            defaultSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }
        return defaultSprite;
    }

    [MenuItem("NISA/Create or Update Money UI")]
    public static void CreateOrUpdateUI()
    {
        // 1. スタイリッシュデスク（机）の確認 / 作成
        EnsureDeskInScene();

        // 2. 既存の MoneyCanvas を削除して完全再構築
        GameObject canvasGo = GameObject.Find("MoneyCanvas");
        if (canvasGo != null)
        {
            Undo.DestroyObjectImmediate(canvasGo);
        }

        // 3. EventSystem の確認 / 作成
        EnsureEventSystem();

        // 4. Canvas の作成 (World Space) - 机の奥側にエレガントに配置
        canvasGo = new GameObject("MoneyCanvas");
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Money Canvas");

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
        canvasRt.sizeDelta = new Vector2(860f, 540f);
        canvasRt.localScale = Vector3.one * 0.001f; // 0.86m x 0.54m
        // 机の奥・見やすい高さと角度 (Y=1.12m, Z=0.98m, 15度傾斜)
        canvasRt.position = new Vector3(0f, 1.12f, 0.98f);
        canvasRt.rotation = Quaternion.Euler(15f, 0f, 0f);

        // 5. VR コントローラーポインター (右手 RTouch & 左手 LTouch)
        GameObject rightPointer = new GameObject("VRPointer_Right");
        VRUIInteraction rInteract = rightPointer.AddComponent<VRUIInteraction>();
        rInteract.Setup(VRUIInteraction.HandType.Right);

        GameObject leftPointer = new GameObject("VRPointer_Left");
        VRUIInteraction lInteract = leftPointer.AddComponent<VRUIInteraction>();
        lInteract.Setup(VRUIInteraction.HandType.Left);

        // 6. メインパネル背景 (マットなミニマルダーク #111317)
        GameObject panelGo = CreateImage(canvasGo, "MainPanel", new Vector2(860f, 540f), Vector2.zero, new Color(0.07f, 0.08f, 0.1f, 0.96f));
        
        CreateImage(panelGo, "BorderTop", new Vector2(820f, 1f), new Vector2(0f, 258f), new Color(1f, 1f, 1f, 0.12f));
        CreateImage(panelGo, "BorderBottom", new Vector2(820f, 1f), new Vector2(0f, -258f), new Color(1f, 1f, 1f, 0.12f));

        // 7. ヘッダーエリア
        CreateText(panelGo, "Title", "NISA SIMULATOR", 15, FontStyle.Normal, new Vector2(0f, 235f), new Vector2(800f, 22f), new Color(0.5f, 0.54f, 0.6f, 1f));

        // メイン金額表示 (大文字・純白)
        Text amountDisplayText = CreateText(panelGo, "AmountDisplay", "1,000 万円", 50, FontStyle.Bold, new Vector2(0f, 185f), new Vector2(800f, 62f), Color.white);
        
        // サブ詳細情報
        Text detailDisplayText = CreateText(panelGo, "DetailDisplay", "【NISA口座】 毎月5万円 × 15年間積立", 16, FontStyle.Normal, new Vector2(0f, 142f), new Vector2(800f, 26f), new Color(0.6f, 0.64f, 0.72f, 1f));

        // 8. 1枚の洗練されたシミュレーションパネル
        GameObject sliderPanel = CreateImage(panelGo, "SliderPanel", new Vector2(800f, 280f), new Vector2(0f, -40f), new Color(0.1f, 0.11f, 0.14f, 0.7f));
        
        // --- 1段目: 毎月積立額エリア (Y = 100f) ---
        GameObject depRowGo = CreateEmpty(sliderPanel, "DepositRow", new Vector2(760f, 36f), new Vector2(0f, 100f));
        Text monthlyDepositDisplayText = CreateText(depRowGo, "MonthlyDepositLabel", "毎月積立額: <color=#FBBF24><b>5万円</b></color>", 17, FontStyle.Normal, new Vector2(-255f, 0f), new Vector2(240f, 32f), Color.white, TextAnchor.MiddleLeft);

        Color depBtnCol = new Color(0.16f, 0.18f, 0.22f, 1f);
        Button btnDeposit10k  = CreateButton(depRowGo, "BtnDeposit10k",  "1万",  14, new Vector2(48f, 32f), new Vector2(-110f, 0f), depBtnCol, Color.white);
        Button btnDeposit30k  = CreateButton(depRowGo, "BtnDeposit30k",  "3万",  14, new Vector2(48f, 32f), new Vector2(-58f, 0f), depBtnCol, Color.white);
        Button btnDeposit50k  = CreateButton(depRowGo, "BtnDeposit50k",  "5万",  14, new Vector2(48f, 32f), new Vector2(-6f, 0f), new Color(0.95f, 0.82f, 0.25f, 1f), new Color(0.08f, 0.08f, 0.1f, 1f));
        Button btnDeposit100k = CreateButton(depRowGo, "BtnDeposit100k", "10万", 14, new Vector2(56f, 32f), new Vector2(50f, 0f), depBtnCol, Color.white);
        Button btnDeposit200k = CreateButton(depRowGo, "BtnDeposit200k", "20万", 14, new Vector2(56f, 32f), new Vector2(110f, 0f), depBtnCol, Color.white);
        Button btnDeposit300k = CreateButton(depRowGo, "BtnDeposit300k", "30万", 14, new Vector2(56f, 32f), new Vector2(170f, 0f), depBtnCol, Color.white);

        Button btnDepositMinus = CreateButton(depRowGo, "BtnDepositMinus", "－1万", 14, new Vector2(66f, 32f), new Vector2(238f, 0f), depBtnCol, Color.white);
        Button btnDepositPlus  = CreateButton(depRowGo, "BtnDepositPlus",  "＋1万", 14, new Vector2(66f, 32f), new Vector2(310f, 0f), depBtnCol, Color.white);

        // --- 2段目: 経過年数スライダーエリア (Y = 40f) ---
        Text yearsDisplayText = CreateText(sliderPanel, "YearsDisplayLabel", "積立期間: <b>0 年間</b> （2026年 / 20歳）", 16, FontStyle.Bold, new Vector2(0f, 55f), new Vector2(740f, 24f), new Color(0.95f, 0.95f, 0.98f, 1f));
        
        GameObject yearsSliderGo = CreateSlider(sliderPanel, "YearsSlider", new Vector2(630f, 26f), new Vector2(-45f, 25f));
        Slider yearsSlider = yearsSliderGo.GetComponent<Slider>();
        yearsSlider.minValue = 0;
        yearsSlider.maxValue = 30;
        yearsSlider.wholeNumbers = true;
        yearsSlider.value = 0;

        // 年数微調整ボタン
        GameObject yAdjGo = CreateEmpty(sliderPanel, "YearAdjRow", new Vector2(130f, 32f), new Vector2(315f, 25f));
        Button btnYearMinus = CreateButton(yAdjGo, "BtnYearMinus", "－1年", 14, new Vector2(58f, 30f), new Vector2(-32f, 0f), depBtnCol, Color.white);
        Button btnYearPlus  = CreateButton(yAdjGo, "BtnYearPlus",  "＋1年", 14, new Vector2(58f, 30f), new Vector2(32f, 0f), depBtnCol, Color.white);

        // 年数目盛りラベル
        string[] yearScaleLabels = { "0年", "5年", "10年", "15年", "20年", "25年", "30年" };
        for (int i = 0; i < yearScaleLabels.Length; i++)
        {
            CreateText(sliderPanel, $"YearLabel_{i * 5}", yearScaleLabels[i], 12, FontStyle.Normal, new Vector2(-330f + (i * 95f), -2f), new Vector2(70f, 20f), (i == 0 || i == 6) ? new Color(0.9f, 0.92f, 0.96f, 1f) : new Color(0.6f, 0.64f, 0.72f, 1f));
        }

        // --- 3段目: 口座切替ボタン (Y = -45f) ---
        GameObject accRowGo = CreateEmpty(sliderPanel, "AccountRow", new Vector2(760f, 32f), new Vector2(0f, -45f));
        Button btnAccountNisa    = CreateButton(accRowGo, "BtnAccountNisa",    "● NISA口座 (運用益 非課税)", 14, new Vector2(240f, 30f), new Vector2(-130f, 0f), new Color(0.12f, 0.40f, 0.25f, 1f), Color.white);
        Button btnAccountTaxable = CreateButton(accRowGo, "BtnAccountTaxable", "○ 特定口座 (20.315%課税)", 14, new Vector2(220f, 30f), new Vector2(110f, 0f), new Color(0.15f, 0.17f, 0.21f, 1f), new Color(0.65f, 0.68f, 0.72f, 1f));

        // --- 4段目: 内訳テキスト (Y = -85f) ---
        Text nisaBreakdownText = CreateText(sliderPanel, "NisaBreakdownText", "積立元本: 0円  |  手取り運用益: 0円  |  NISA節税恩恵: 0円", 15, FontStyle.Normal, new Vector2(0f, -85f), new Vector2(760f, 24f), new Color(0.8f, 0.84f, 0.9f, 1f));

        // --- 5段目: リセットボタン (Y = -118f) ---
        Button btnReset = CreateButton(sliderPanel, "BtnSimReset", "↺ 0年にリセット", 14, new Vector2(160f, 30f), new Vector2(0f, -118f), new Color(0.22f, 0.16f, 0.16f, 0.9f), Color.white);

        // 9. MoneyUIController コンポーネントの設定とバインド
        MoneyUIController controller = canvasGo.AddComponent<MoneyUIController>();
        controller.spawner = Object.FindFirstObjectByType<MoneySpawner>();
        controller.timePlanter = Object.FindFirstObjectByType<TimePlanterController>();
        controller.deskController = Object.FindFirstObjectByType<DeskController>();

        controller.amountDisplayText = amountDisplayText;
        controller.detailDisplayText = detailDisplayText;
        controller.sliderPanel = sliderPanel;

        controller.monthlyDepositDisplayText = monthlyDepositDisplayText;
        controller.btnDeposit10k  = btnDeposit10k;
        controller.btnDeposit30k  = btnDeposit30k;
        controller.btnDeposit50k  = btnDeposit50k;
        controller.btnDeposit100k = btnDeposit100k;
        controller.btnDeposit200k = btnDeposit200k;
        controller.btnDeposit300k = btnDeposit300k;
        controller.btnDepositMinus = btnDepositMinus;
        controller.btnDepositPlus  = btnDepositPlus;

        controller.yearsSlider       = yearsSlider;
        controller.yearsDisplayText  = yearsDisplayText;
        controller.btnYearMinus      = btnYearMinus;
        controller.btnYearPlus       = btnYearPlus;

        controller.btnAccountNisa    = btnAccountNisa;
        controller.btnAccountTaxable = btnAccountTaxable;
        controller.nisaBreakdownText = nisaBreakdownText;
        controller.btnReset          = btnReset;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = canvasGo;

        Debug.Log("[MoneyUI] Created clean, single-screen button-based NISA UI with Desk & 4-season Tree! Scene saved.");
    }

    private static void EnsureDeskInScene()
    {
        var deskMgr = Object.FindFirstObjectByType<RealWorldDeskManager>();
        if (deskMgr == null)
        {
            GameObject deskGo = new GameObject("RealWorldDeskManager");
            Undo.RegisterCreatedObjectUndo(deskGo, "Create RealWorldDeskManager");
            deskMgr = deskGo.AddComponent<RealWorldDeskManager>();
        }
        var vDesk = GameObject.Find("VirtualDesk");
        if (vDesk != null) Undo.DestroyObjectImmediate(vDesk);
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
            esGo.AddComponent<EventSystem>();

            var inputModuleType = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null)
            {
                esGo.AddComponent(inputModuleType);
            }
            else
            {
                esGo.AddComponent<StandaloneInputModule>();
            }
        }
    }

    private static GameObject CreateEmpty(GameObject parent, string name, Vector2 size, Vector2 anchoredPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;
        return go;
    }

    private static GameObject CreateImage(GameObject parent, string name, Vector2 size, Vector2 anchoredPos, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;
        Image img = go.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        return go;
    }

    private static Text CreateText(GameObject parent, string name, string text, int fontSize, FontStyle style, Vector2 anchoredPos, Vector2 size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;
        Text t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.alignment = anchor;
        t.color = color;
        return t;
    }

    private static Button CreateButton(GameObject parent, string name, string text, int fontSize, Vector2 size, Vector2 anchoredPos, Color bgColor, Color textColor)
    {
        GameObject go = CreateImage(parent, name, size, anchoredPos, bgColor);
        Button btn = go.AddComponent<Button>();

        ColorBlock cb = btn.colors;
        cb.normalColor = bgColor;
        cb.highlightedColor = Color.Lerp(bgColor, Color.white, 0.35f);
        cb.pressedColor = Color.Lerp(bgColor, Color.black, 0.35f);
        cb.selectedColor = bgColor;
        btn.colors = cb;

        Text t = CreateText(go, "Text", text, fontSize, FontStyle.Normal, Vector2.zero, size, textColor);
        t.raycastTarget = false;

        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 15f);
        col.center = Vector3.zero;

        return btn;
    }

    private static GameObject CreateSlider(GameObject parent, string name, Vector2 size, Vector2 anchoredPos)
    {
        GameObject sliderGo = new GameObject(name);
        sliderGo.transform.SetParent(parent.transform, false);
        RectTransform rt = sliderGo.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;

        Slider slider = sliderGo.AddComponent<Slider>();

        // 背景
        GameObject bgGo = CreateImage(sliderGo, "Background", new Vector2(0f, 10f), Vector2.zero, new Color(0.18f, 0.20f, 0.25f, 1f));
        RectTransform bgRt = bgGo.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 10f);

        // Fill Area
        GameObject fillArea = CreateEmpty(sliderGo, "Fill Area", new Vector2(-16f, 10f), Vector2.zero);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.sizeDelta = new Vector2(-16f, 10f);

        GameObject fill = CreateImage(fillArea, "Fill", Vector2.zero, Vector2.zero, new Color(0.98f, 0.82f, 0.25f, 1f));
        RectTransform fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = Vector2.zero;

        // Handle Slide Area
        GameObject handleArea = CreateEmpty(sliderGo, "Handle Slide Area", new Vector2(-16f, 0f), Vector2.zero);
        RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.sizeDelta = new Vector2(-16f, 0f);

        GameObject handle = CreateImage(handleArea, "Handle", new Vector2(26f, 26f), Vector2.zero, Color.white);
        RectTransform handleRt = handle.GetComponent<RectTransform>();

        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;

        BoxCollider col = sliderGo.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, 38f, 15f);
        col.center = Vector3.zero;

        return sliderGo;
    }
}
