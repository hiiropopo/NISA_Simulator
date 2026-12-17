using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// 比較実験（金融庁2Dシミュレーター vs 本MRシミュレーター）の定量評価用 行動ログ記録＆CSV自動出力マネージャー
/// - 操作回数（積立額変更、利回り変更、銀行預金比較、特定口座比較、年数調整、タイムラプス再生/完走）を記録
/// - 身体インタラクション（お札を素手/コントローラーで掴んだ層別回数・保持合計秒数）を記録
/// - 1セッション1行のサマリーCSVと時系列イベントCSVを UTF-8 (BOM付) で自動保存
/// </summary>
public class NisaExperimentLogger : MonoBehaviour
{
    public static NisaExperimentLogger Instance { get; private set; }

    [Header("Experiment Metadata")]
    public string participantCondition = "MR_NISA";

    private string sessionId;
    private string sessionStartIso;
    private float sessionStartUnscaledTime;

    // 定量カウント指標
    private int depositChangeCount = 0;
    private int rateSwitchCount = 0;
    private int bankModeCompareCount = 0;
    private int taxableAccountCompareCount = 0;
    private int nisaAccountSwitchCount = 0;
    private int sliderYearAdjustCount = 0;
    private int timelapseStartCount = 0;
    private int timelapseCompleteCount = 0;

    // 身体インタラクション指標（お札を掴んだ行動）
    private int moneyGrabCount = 0;
    private int principalGrabCount = 0;
    private int profitGrabCount = 0;
    private int taxGrabCount = 0;
    private float totalMoneyHoldSeconds = 0f;

    // 最新状態のスナップショット
    private long latestDeposit = 50_000;
    private double latestRate = 0.05;
    private int latestYears = 0;
    private bool latestIsNisa = true;
    private long latestTotalAmount = 0;

    // 時系列イベントバッファ
    private readonly List<string> eventLines = new List<string>();
    private string eventFilePath;
    private string summaryFilePath;
    private int lastFlushedEventCount = 0;
    private float nextPeriodicFlushTime = 30f;

    private static readonly Encoding Utf8Bom = new UTF8Encoding(true);
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    public static NisaExperimentLogger EnsureInstance()
    {
        if (Instance != null) return Instance;

        var existing = FindFirstObjectByType<NisaExperimentLogger>();
        if (existing != null)
        {
            Instance = existing;
            existing.InitializeSessionIfNeeded();
            return existing;
        }

        GameObject go = new GameObject("NisaExperimentLogger");
        Instance = go.AddComponent<NisaExperimentLogger>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeSessionIfNeeded();
    }

    void InitializeSessionIfNeeded()
    {
        if (!string.IsNullOrEmpty(sessionId)) return;

        DateTime now = DateTime.Now;
        sessionId = now.ToString("yyyyMMdd_HHmmss");
        sessionStartIso = now.ToString("yyyy-MM-dd HH:mm:ss");
        sessionStartUnscaledTime = Time.unscaledTime;

        string dir = GetLogDirectory();
        Directory.CreateDirectory(dir);

        eventFilePath = Path.Combine(dir, $"NisaMR_Events_{sessionId}.csv");
        summaryFilePath = Path.Combine(dir, "NisaMR_Summary_Log.csv");

        eventLines.Add("Timestamp,ElapsedSec,EventType,Detail");
        LogEvent("SessionStart", $"Condition={participantCondition}");
        FlushLogs();

        Debug.Log($"[NisaExperimentLogger] 実験ログ記録開始: {dir}");
    }

    /// <summary>
    /// 現在の被験者セッションを確定保存して終了する（リセット操作前の確定用）
    /// </summary>
    public void EndCurrentSession()
    {
        if (string.IsNullOrEmpty(sessionId)) return;
        LogEvent("SessionEnd", $"TotalSec={GetSessionSeconds():F1};Reason=ReturnToStart");
        FlushLogs();
        sessionId = null;
    }

    /// <summary>
    /// 次の被験者向けに全カウントを初期化し、新しいSessionId・CSV行で記録を開始する
    /// </summary>
    public void StartNewSession()
    {
        if (!string.IsNullOrEmpty(sessionId))
        {
            EndCurrentSession();
        }

        depositChangeCount = 0;
        rateSwitchCount = 0;
        bankModeCompareCount = 0;
        taxableAccountCompareCount = 0;
        nisaAccountSwitchCount = 0;
        sliderYearAdjustCount = 0;
        timelapseStartCount = 0;
        timelapseCompleteCount = 0;

        moneyGrabCount = 0;
        principalGrabCount = 0;
        profitGrabCount = 0;
        taxGrabCount = 0;
        totalMoneyHoldSeconds = 0f;

        latestDeposit = 50_000;
        latestRate = 0.05;
        latestYears = 0;
        latestIsNisa = true;
        latestTotalAmount = 0;

        eventLines.Clear();
        lastFlushedEventCount = 0;
        nextPeriodicFlushTime = Time.unscaledTime + 30f;

        // 同一秒内の連打でも衝突しないようミリ秒付きで新SessionIdを発行
        DateTime now = DateTime.Now;
        sessionId = now.ToString("yyyyMMdd_HHmmss_fff");
        sessionStartIso = now.ToString("yyyy-MM-dd HH:mm:ss");
        sessionStartUnscaledTime = Time.unscaledTime;

        string dir = GetLogDirectory();
        Directory.CreateDirectory(dir);

        eventFilePath = Path.Combine(dir, $"NisaMR_Events_{sessionId}.csv");
        summaryFilePath = Path.Combine(dir, "NisaMR_Summary_Log.csv");

        eventLines.Add("Timestamp,ElapsedSec,EventType,Detail");
        LogEvent("SessionStart", $"Condition={participantCondition}");
        FlushLogs();

        Debug.Log($"[NisaExperimentLogger] 新しい被験者セッションを開始: {sessionId}");
    }

    string GetLogDirectory()
    {
#if UNITY_EDITOR
        string rootDir = Directory.GetParent(Application.dataPath)?.FullName ?? Application.persistentDataPath;
        return Path.Combine(rootDir, "ExperimentLogs");
#else
        return Path.Combine(Application.persistentDataPath, "ExperimentLogs");
#endif
    }

    void Update()
    {
        if (Time.unscaledTime >= nextPeriodicFlushTime)
        {
            nextPeriodicFlushTime = Time.unscaledTime + 30f;
            FlushLogs();
        }
    }

    void OnApplicationPause(bool pause)
    {
        if (pause)
        {
            FlushLogs();
        }
    }

    void OnApplicationQuit()
    {
        LogEvent("SessionEnd", $"TotalSec={GetSessionSeconds():F1}");
        FlushLogs();
    }

    public float GetSessionSeconds()
    {
        return Mathf.Max(0f, Time.unscaledTime - sessionStartUnscaledTime);
    }

    public void UpdateLatestState(long deposit, double rate, int years, bool isNisa, long totalAmount)
    {
        latestDeposit = deposit;
        latestRate = rate;
        latestYears = years;
        latestIsNisa = isNisa;
        latestTotalAmount = totalAmount;
    }

    public void RecordDepositChange(long monthlyDeposit)
    {
        InitializeSessionIfNeeded();
        depositChangeCount++;
        LogEvent("DepositChange", $"Monthly={monthlyDeposit}");
    }

    public void RecordRateSwitch(double annualRate)
    {
        InitializeSessionIfNeeded();
        rateSwitchCount++;
        if (annualRate <= 0.005)
        {
            bankModeCompareCount++;
            LogEvent("BankModeCompare", $"Rate={annualRate:0.000}");
        }
        else
        {
            LogEvent("RateSwitch", $"Rate={annualRate:0.000}");
        }
    }

    public void RecordAccountSwitch(bool isNisa)
    {
        InitializeSessionIfNeeded();
        if (isNisa)
        {
            nisaAccountSwitchCount++;
            LogEvent("AccountSwitch", "NISA");
        }
        else
        {
            taxableAccountCompareCount++;
            LogEvent("AccountSwitch", "Taxable");
        }
    }

    public void RecordYearManualAdjust(int years)
    {
        InitializeSessionIfNeeded();
        sliderYearAdjustCount++;
        LogEvent("YearManualAdjust", $"Years={years}");
    }

    public void RecordTimelapseStart(long deposit, double rate, bool isNisa)
    {
        InitializeSessionIfNeeded();
        timelapseStartCount++;
        LogEvent("TimelapseStart", $"Deposit={deposit};Rate={rate:0.000};NISA={isNisa}");
        FlushLogs();
    }

    public void RecordTimelapseComplete(long deposit, double rate, int years, bool isNisa)
    {
        InitializeSessionIfNeeded();
        timelapseCompleteCount++;
        LogEvent("TimelapseComplete", $"Deposit={deposit};Rate={rate:0.000};Years={years};NISA={isNisa}");
        FlushLogs();
    }

    public void RecordMoneyGrabStart(MoneyBundleInfo info)
    {
        InitializeSessionIfNeeded();
        moneyGrabCount++;

        string layerName = "Unknown";
        long amount = 0;
        if (info != null)
        {
            amount = info.amount;
            switch (info.layerType)
            {
                case MoneySpawner.LayerType.Principal:
                    principalGrabCount++;
                    layerName = "Principal";
                    break;
                case MoneySpawner.LayerType.NetProfit:
                    profitGrabCount++;
                    layerName = "NetProfit";
                    break;
                case MoneySpawner.LayerType.Tax:
                    taxGrabCount++;
                    layerName = info.isNisaMode ? "TaxSaved_NISA" : "TaxLost_Taxable";
                    break;
            }
        }
        LogEvent("MoneyGrabStart", $"Layer={layerName};Amount={amount}");
    }

    public void RecordMoneyGrabEnd(float holdDurationSeconds)
    {
        InitializeSessionIfNeeded();
        float safeDur = Mathf.Max(0f, holdDurationSeconds);
        totalMoneyHoldSeconds += safeDur;
        LogEvent("MoneyGrabEnd", $"HoldSec={safeDur:F2}");
    }

    void LogEvent(string eventType, string detail)
    {
        string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        float elapsed = GetSessionSeconds();
        string safeDetail = string.IsNullOrEmpty(detail) ? "" : detail.Replace(",", ";");
        eventLines.Add($"{ts},{elapsed:F2},{eventType},{safeDetail}");
    }

    public void FlushLogs()
    {
        if (string.IsNullOrEmpty(sessionId)) return;

        try
        {
            string dir = GetLogDirectory();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            // 1. イベント詳細ログ（増分追記）
            if (!File.Exists(eventFilePath))
            {
                File.WriteAllLines(eventFilePath, eventLines, Utf8Bom);
                lastFlushedEventCount = eventLines.Count;
            }
            else if (lastFlushedEventCount < eventLines.Count)
            {
                var newLines = eventLines.GetRange(lastFlushedEventCount, eventLines.Count - lastFlushedEventCount);
                File.AppendAllLines(eventFilePath, newLines, Utf8NoBom);
                lastFlushedEventCount = eventLines.Count;
            }

            // 2. サマリーCSV（1セッション＝1行を重複なしで上書き更新）
            UpdateSummaryCsv();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[NisaExperimentLogger] ログ保存中に例外が発生しました: {ex.Message}");
        }
    }

    void UpdateSummaryCsv()
    {
        const string header = "SessionId,Condition,StartTime,TotalSessionSeconds,DepositChangeCount,RateSwitchCount,BankModeCompareCount,TaxableAccountCompareCount,NisaAccountSwitchCount,SliderYearAdjustCount,TimelapseStartCount,TimelapseCompleteCount,MoneyGrabCount,PrincipalGrabCount,ProfitGrabCount,TaxGrabCount,TotalMoneyHoldSeconds,LastMonthlyDeposit,LastAnnualRate,LastYears,LastIsNisaMode,LastTotalAmount";

        string row = string.Join(",",
            sessionId,
            participantCondition,
            sessionStartIso,
            GetSessionSeconds().ToString("F2"),
            depositChangeCount.ToString(),
            rateSwitchCount.ToString(),
            bankModeCompareCount.ToString(),
            taxableAccountCompareCount.ToString(),
            nisaAccountSwitchCount.ToString(),
            sliderYearAdjustCount.ToString(),
            timelapseStartCount.ToString(),
            timelapseCompleteCount.ToString(),
            moneyGrabCount.ToString(),
            principalGrabCount.ToString(),
            profitGrabCount.ToString(),
            taxGrabCount.ToString(),
            totalMoneyHoldSeconds.ToString("F2"),
            latestDeposit.ToString(),
            latestRate.ToString("0.000"),
            latestYears.ToString(),
            latestIsNisa ? "1" : "0",
            latestTotalAmount.ToString()
        );

        List<string> lines = new List<string>();
        bool replaced = false;

        if (File.Exists(summaryFilePath))
        {
            string[] existing = File.ReadAllLines(summaryFilePath, Encoding.UTF8);
            for (int i = 0; i < existing.Length; i++)
            {
                if (i == 0)
                {
                    lines.Add(header);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(existing[i])) continue;
                if (existing[i].StartsWith(sessionId + ","))
                {
                    lines.Add(row);
                    replaced = true;
                }
                else
                {
                    lines.Add(existing[i]);
                }
            }
        }

        if (lines.Count == 0)
        {
            lines.Add(header);
        }
        if (!replaced)
        {
            lines.Add(row);
        }

        File.WriteAllLines(summaryFilePath, lines, Utf8Bom);
    }
}
