using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 新NISA MRシミュレーター専用のプロシージャル音響＆ハプティクス（振動）フィードバックマネージャー
/// 外部音声ファイルに依存せず、AudioClip.Create で澄んだサイン波・和音効果音をリアルタイム生成して再生します。
/// - タイムラプスやスライダーでの年数増加音（＋10/20/30年＆2000万達成時の祝福チャイム）
/// - 特定口座切替時の注意喚起トーン / NISA切替時のポジティブトーン
/// - お札の束を素手またはコントローラーで掴んだ・離した時のキャッチ音＆振動
/// </summary>
public class NisaFeedbackManager : MonoBehaviour
{
    public static NisaFeedbackManager Instance { get; private set; }

    private AudioSource audioSource;

    private AudioClip clipYearTick;
    private AudioClip clipMilestone;
    private AudioClip clipTaxAlert;
    private AudioClip clipNisaPositive;
    private AudioClip clipBankCompare;
    private AudioClip clipGrabBundle;
    private AudioClip clipReleaseBundle;

    private float lastTickTime = -10f;
    private float lastUiSoundTime = -10f;
    private readonly Dictionary<OVRInput.Controller, Coroutine> activeHapticRoutines = new Dictionary<OVRInput.Controller, Coroutine>();

    public static NisaFeedbackManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        var existing = FindFirstObjectByType<NisaFeedbackManager>();
        if (existing != null)
        {
            Instance = existing;
            existing.EnsureInitialized();
            return existing;
        }

        GameObject go = new GameObject("NisaFeedbackManager");
        Instance = go.AddComponent<NisaFeedbackManager>();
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
        EnsureInitialized();
    }

    void EnsureInitialized()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f; // MR空間のどの位置にいてもクリアに聞こえる2Dフィードバック
            audioSource.volume = 0.85f;
        }

        if (clipYearTick == null)
        {
            CreateAllProceduralClips();
        }
    }

    void CreateAllProceduralClips()
    {
        // 1. 年数増加・札束増加の軽快なポップ＆コイン音 (880Hz -> 1320Hz)
        clipYearTick = CreateSweepClip("SFX_YearTick", 0.075f, 880f, 1320f, 0.22f, true);

        // 2. 節目(10/20/30年)の華やかな4音上昇アルペジオ (C5 - E5 - G5 - C6)
        clipMilestone = CreateArpeggioClip("SFX_Milestone", new float[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.075f, 0.24f);

        // 3. 特定口座切替時の税金注意喚起トーン (440Hz -> 311Hz 少し下がる2音)
        clipTaxAlert = CreateTwoStepClip("SFX_TaxAlert", 440.0f, 311.13f, 0.09f, 0.14f, 0.24f);

        // 4. NISA口座・投資選択時の明るいポジティブチャイム (587Hz -> 880Hz)
        clipNisaPositive = CreateTwoStepClip("SFX_NisaPositive", 587.33f, 880.00f, 0.07f, 0.12f, 0.22f);

        // 5. 銀行預金(0.1%)比較時の落ち着いたフラットトーン (400Hz -> 350Hz)
        clipBankCompare = CreateSweepClip("SFX_BankCompare", 0.18f, 400f, 350f, 0.20f, false);

        // 6. お札の束を掴んだ時のキャッチ音 (660Hz -> 990Hz)
        clipGrabBundle = CreateSweepClip("SFX_GrabBundle", 0.08f, 660f, 990f, 0.26f, true);

        // 7. お札の束を離した時のリリース音 (520Hz -> 390Hz)
        clipReleaseBundle = CreateSweepClip("SFX_ReleaseBundle", 0.065f, 520f, 390f, 0.16f, false);
    }

    AudioClip CreateSweepClip(string clipName, float duration, float startFreq, float endFreq, float volume, bool addHarmonic)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
        float[] samples = new float[sampleCount];

        double phase = 0.0;
        double phase2 = 0.0;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += (2.0 * System.Math.PI * freq) / sampleRate;
            phase2 += (2.0 * System.Math.PI * (freq * 2.0f)) / sampleRate;

            // 滑らかなフェードイン＆指数減衰エンベロープでポップノイズを防止
            float attack = Mathf.Clamp01(t / 0.08f);
            float decay = Mathf.Pow(1f - t, 1.8f);
            float env = attack * decay;

            float wave = Mathf.Sin((float)phase);
            if (addHarmonic)
            {
                wave = wave * 0.8f + Mathf.Sin((float)phase2) * 0.2f;
            }
            samples[i] = Mathf.Clamp(wave * env * volume, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    AudioClip CreateTwoStepClip(string clipName, float freq1, float freq2, float step1Dur, float step2Dur, float volume)
    {
        const int sampleRate = 44100;
        float totalDur = step1Dur + step2Dur;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(totalDur * sampleRate));
        int splitSample = Mathf.RoundToInt(step1Dur * sampleRate);
        float[] samples = new float[sampleCount];

        double phase = 0.0;
        for (int i = 0; i < sampleCount; i++)
        {
            bool isFirst = i < splitSample;
            float localT = isFirst
                ? (i / (float)Mathf.Max(1, splitSample))
                : ((i - splitSample) / (float)Mathf.Max(1, sampleCount - splitSample));

            float freq = isFirst ? freq1 : freq2;
            phase += (2.0 * System.Math.PI * freq) / sampleRate;

            float attack = Mathf.Clamp01(localT / 0.08f);
            float decay = Mathf.Pow(1f - localT, 1.5f);
            float wave = Mathf.Sin((float)phase) * 0.82f + Mathf.Sin((float)(phase * 1.5)) * 0.18f;

            samples[i] = Mathf.Clamp(wave * attack * decay * volume, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    AudioClip CreateArpeggioClip(string clipName, float[] notes, float noteSpacing, float volume)
    {
        const int sampleRate = 44100;
        float noteDur = 0.26f;
        float totalDur = (notes.Length - 1) * noteSpacing + noteDur;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(totalDur * sampleRate));
        float[] samples = new float[sampleCount];

        for (int n = 0; n < notes.Length; n++)
        {
            int startIdx = Mathf.RoundToInt(n * noteSpacing * sampleRate);
            int noteSamples = Mathf.RoundToInt(noteDur * sampleRate);
            float freq = notes[n];

            for (int j = 0; j < noteSamples && (startIdx + j) < sampleCount; j++)
            {
                float t = j / (float)noteSamples;
                float attack = Mathf.Clamp01(t / 0.05f);
                float decay = Mathf.Pow(1f - t, 2.2f);
                double p = 2.0 * System.Math.PI * freq * (j / (double)sampleRate);
                float w = Mathf.Sin((float)p) * 0.85f + Mathf.Sin((float)(p * 2.0)) * 0.15f;
                samples[startIdx + j] += w * attack * decay * (volume * 0.55f);
            }
        }

        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = Mathf.Clamp(samples[i], -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public void PlayYearTick(int year)
    {
        EnsureInitialized();
        if (audioSource == null) return;

        bool isMilestone = (year == 10 || year == 20 || year == 30);
        if (!isMilestone && (Time.unscaledTime - lastTickTime) < 0.05f) return;
        lastTickTime = Time.unscaledTime;

        if (clipYearTick != null)
        {
            // 年数に応じて少しだけピッチを上げて成長感を演出
            audioSource.pitch = Mathf.Lerp(0.95f, 1.25f, Mathf.Clamp01(year / 30f));
            audioSource.PlayOneShot(clipYearTick, 0.65f);
        }

        if (isMilestone && clipMilestone != null)
        {
            audioSource.pitch = 1.0f;
            audioSource.PlayOneShot(clipMilestone, 0.95f);
            TriggerHapticPulse(0.35f, 0.14f, OVRInput.Controller.Active);
        }
    }

    public void PlayAccountSwitch(bool isNisa)
    {
        EnsureInitialized();
        if (audioSource == null) return;

        audioSource.pitch = 1.0f;
        if (isNisa)
        {
            if (clipNisaPositive != null) audioSource.PlayOneShot(clipNisaPositive, 0.85f);
            TriggerHapticPulse(0.25f, 0.08f, OVRInput.Controller.Active);
        }
        else
        {
            if (clipTaxAlert != null) audioSource.PlayOneShot(clipTaxAlert, 0.90f);
            TriggerHapticPulse(0.45f, 0.12f, OVRInput.Controller.Active);
        }
    }

    public void PlayRateSwitch(double rate)
    {
        EnsureInitialized();
        if (audioSource == null) return;
        if ((Time.unscaledTime - lastUiSoundTime) < 0.04f) return;
        lastUiSoundTime = Time.unscaledTime;

        audioSource.pitch = 1.0f;
        if (rate <= 0.005)
        {
            if (clipBankCompare != null) audioSource.PlayOneShot(clipBankCompare, 0.85f);
            TriggerHapticPulse(0.30f, 0.09f, OVRInput.Controller.Active);
        }
        else
        {
            if (clipNisaPositive != null) audioSource.PlayOneShot(clipNisaPositive, 0.70f);
            TriggerHapticPulse(0.20f, 0.06f, OVRInput.Controller.Active);
        }
    }

    public void PlayMoneyGrab(bool isRightHand)
    {
        EnsureInitialized();
        if (audioSource != null && clipGrabBundle != null)
        {
            audioSource.pitch = 1.0f;
            audioSource.PlayOneShot(clipGrabBundle, 0.9f);
        }

        var ctrl = isRightHand ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        TriggerHapticPulse(0.40f, 0.09f, ctrl);
    }

    public void PlayMoneyRelease(bool isRightHand)
    {
        EnsureInitialized();
        if (audioSource != null && clipReleaseBundle != null)
        {
            audioSource.pitch = 1.0f;
            audioSource.PlayOneShot(clipReleaseBundle, 0.75f);
        }

        var ctrl = isRightHand ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        TriggerHapticPulse(0.18f, 0.05f, ctrl);
    }

    public void TriggerHapticPulse(float amplitude, float duration, OVRInput.Controller controller = OVRInput.Controller.Active)
    {
        try
        {
            if (!gameObject.activeInHierarchy) return;
            OVRInput.SetControllerVibration(amplitude, amplitude, controller);
            if (activeHapticRoutines.TryGetValue(controller, out Coroutine running) && running != null)
            {
                StopCoroutine(running);
            }
            activeHapticRoutines[controller] = StartCoroutine(StopVibrationAfterDelay(duration, controller));
        }
        catch { }
    }

    IEnumerator StopVibrationAfterDelay(float delay, OVRInput.Controller controller)
    {
        yield return new WaitForSecondsRealtime(delay);
        try
        {
            OVRInput.SetControllerVibration(0f, 0f, controller);
        }
        catch { }
        activeHapticRoutines[controller] = null;
    }
}
