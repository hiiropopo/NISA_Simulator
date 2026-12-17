using System;

/// <summary>
/// 新NISA複利積立シミュレーション計算クラス
/// 毎月積立額、想定年利、経過年数から、新NISA生涯投資枠(1800万円)を考慮した
/// 積立元本、手取り運用益(79.685%)、税金相当額(20.315%)、総額を1万円単位で算出します。
/// </summary>
public static class NisaCompoundCalculator
{
    public const long DefaultMaxPrincipal = 18_000_000; // 新NISA生涯投資枠上限: 1,800万円
    public const double TaxRate = 0.20315;              // 申告分離課税率: 20.315% (所得税15% + 復興0.315% + 住民税5%)
    public const double NetProfitRate = 1.0 - TaxRate;  // 課税後手取り率: 79.685%

    /// <summary>
    /// 計算結果モデル
    /// </summary>
    [Serializable]
    public struct Result
    {
        public long PrincipalAmount;   // 積立元本総額（1万円単位）
        public long NetProfitAmount;   // 課税後の手取り運用益（79.685%、1万円単位）
        public long TaxAmount;         // 税金で引かれる20.315%相当額（1万円単位）
        public long TotalAmount;       // 元本＋総運用益（NISA口座での受取総額、1万円単位）
        public long GrossProfitAmount; // 総運用益（手取り＋税金、1万円単位）
        public long TaxableTotalAmount;// 課税口座での手取り受取総額 (元本＋手取り運用益)
        public int Years;              // 経過年数
        public long MonthlyDeposit;    // 毎月積立額
        public double AnnualRate;      // 年利 (例: 0.05)
    }

    /// <summary>
    /// 複利計算を行い、1万円単位で各数値を返します。
    /// </summary>
    /// <param name="monthlyDeposit">毎月積立額 (円)</param>
    /// <param name="annualRate">想定年利 (0.05 や 5.0 など)</param>
    /// <param name="years">経過年数 (0〜30)</param>
    /// <param name="maxPrincipal">生涯投資枠上限 (デフォルト 18,000,000円)</param>
    public static Result Calculate(long monthlyDeposit, double annualRate, int years, long maxPrincipal = DefaultMaxPrincipal)
    {
        // 年利のパーセント表記対応 (例: 5.0 -> 0.05)
        double rate = annualRate > 1.0 ? annualRate / 100.0 : annualRate;
        if (rate < 0) rate = 0;
        if (years < 0) years = 0;
        if (monthlyDeposit < 0) monthlyDeposit = 0;

        double monthlyRate = rate / 12.0;
        int totalMonths = years * 12;

        double balance = 0.0;
        long rawPrincipal = 0;

        for (int m = 0; m < totalMonths; m++)
        {
            // 生涯投資枠の上限判定
            if (rawPrincipal + monthlyDeposit <= maxPrincipal)
            {
                rawPrincipal += monthlyDeposit;
                balance += monthlyDeposit;
            }
            else if (rawPrincipal < maxPrincipal)
            {
                long remain = maxPrincipal - rawPrincipal;
                rawPrincipal += remain;
                balance += remain;
            }
            // 投資枠到達後は元本追加なしで既存残高のみ複利運用

            // 1ヶ月分の利回り付与
            balance *= (1.0 + monthlyRate);
        }

        // 経過年数が0の場合は元本も利回りも0
        if (years == 0 || monthlyDeposit == 0)
        {
            return new Result
            {
                PrincipalAmount = 0,
                NetProfitAmount = 0,
                TaxAmount = 0,
                TotalAmount = 0,
                GrossProfitAmount = 0,
                TaxableTotalAmount = 0,
                Years = years,
                MonthlyDeposit = monthlyDeposit,
                AnnualRate = rate
            };
        }

        // 1万円単位への丸め処理
        long principal10k = RoundTo10k(rawPrincipal);
        long rawGrossProfit = (long)Math.Max(0.0, balance - rawPrincipal);

        // 総運用益を1万円単位に丸める
        long grossProfit10k = RoundTo10k(rawGrossProfit);

        // 税金分 (20.315%) と 手取り分 (79.685%)
        long tax10k = RoundTo10k((long)Math.Round(grossProfit10k * TaxRate));
        long netProfit10k = Math.Max(0, grossProfit10k - tax10k);

        // NISA受取総額 = 元本 + 総運用益
        long total10k = principal10k + grossProfit10k;
        // 課税口座受取総額 = 元本 + 手取り運用益
        long taxableTotal10k = principal10k + netProfit10k;

        return new Result
        {
            PrincipalAmount = principal10k,
            NetProfitAmount = netProfit10k,
            TaxAmount = tax10k,
            TotalAmount = total10k,
            GrossProfitAmount = grossProfit10k,
            TaxableTotalAmount = taxableTotal10k,
            Years = years,
            MonthlyDeposit = monthlyDeposit,
            AnnualRate = rate
        };
    }

    /// <summary>
    /// 1万円単位に四捨五入する
    /// </summary>
    public static long RoundTo10k(long value)
    {
        return (long)Math.Round((double)value / 10000.0) * 10000;
    }
}
