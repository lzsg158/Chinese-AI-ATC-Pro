using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 无线电 VHF 音效处理器（纯托管 float 采样，无外部音频库依赖）。
/// 行为移植自 StormATC 的 RadioEffectProcessor（MIT）：
/// 300–3000 Hz 带通 → 软压缩 → 轻底噪 → tanh 饱和 → 硬限幅。
/// 处理器有状态（滤波器与包络），同一段通话前调用 <see cref="Reset"/> 可重置；
/// 也可直接使用 <see cref="ProcessIsolated"/> 做一次性处理。
/// </summary>
public sealed class RadioEffectProcessor
{
    /// <summary>通信频带下沿（Hz）。</summary>
    public const float HighPassCutoffHz = 300f;

    /// <summary>通信频带上沿（Hz）。</summary>
    public const float LowPassCutoffHz = 3000f;

    public const float AttackSeconds = 0.005f;
    public const float ReleaseSeconds = 0.080f;

    /// <summary>压缩器起控阈值。</summary>
    public const float CompressorThreshold = 0.25f;

    /// <summary>压缩比 3:1。</summary>
    public const float CompressorRatio = 3f;

    public const float MakeupGainMax = 0.4f;
    public const float StaticNoiseScale = 0.05f;
    public const float LimiterCeiling = 0.98f;

    private readonly RadioEffectOptions _options;
    private readonly float _highPassCoefficient;
    private readonly float _lowPassCoefficient;
    private readonly float _attackCoefficient;
    private readonly float _releaseCoefficient;
    private readonly Random _noise;

    private float _highPassState;
    private float _lowPassState;
    private float _envelope;

    public RadioEffectProcessor(RadioEffectOptions? options = null)
    {
        _options = options ?? new RadioEffectOptions();
        int sampleRate = Math.Max(8000, _options.SampleRateHz);

        _highPassCoefficient = CalculateCoefficient(HighPassCutoffHz, sampleRate);
        _lowPassCoefficient = CalculateCoefficient(LowPassCutoffHz, sampleRate);
        _attackCoefficient = CalculateCoefficient(1f / AttackSeconds, sampleRate);
        _releaseCoefficient = CalculateCoefficient(1f / ReleaseSeconds, sampleRate);
        _noise = _options.NoiseSeed is int seed ? new Random(seed) : new Random();
    }

    public RadioEffectOptions Options => _options;

    /// <summary>纯净语音模式时整条链旁路。</summary>
    public bool IsBypassed => !_options.Enabled;

    /// <summary>清除滤波器与压缩包络状态（新的一次发射前调用）。</summary>
    public void Reset()
    {
        _highPassState = 0f;
        _lowPassState = 0f;
        _envelope = 0f;
    }

    /// <summary>一次性处理并返回新数组，不修改输入。</summary>
    public float[] ProcessIsolated(ReadOnlySpan<float> input)
    {
        var output = new float[input.Length];
        Process(input, output);
        return output;
    }

    /// <summary>处理一整段单声道音频。</summary>
    public float[] Process(ReadOnlySpan<float> input)
    {
        var output = new float[input.Length];
        Process(input, output);
        return output;
    }

    /// <summary>
    /// 处理 <paramref name="source"/> 并写入 <paramref name="destination"/>，返回处理样本数。
    /// 关闭音效时原样拷贝。
    /// </summary>
    public int Process(ReadOnlySpan<float> source, Span<float> destination)
    {
        int count = Math.Min(source.Length, destination.Length);
        if (count == 0)
        {
            return 0;
        }

        if (!_options.Enabled)
        {
            source[..count].CopyTo(destination[..count]);
            return count;
        }

        float strength = (float)Math.Clamp(_options.Strength, 0, 1);
        float staticLevel = (float)Math.Clamp(_options.StaticLevel, 0, 1);

        for (int i = 0; i < count; i++)
        {
            float sample = source[i];

            // 1. 带通：一阶低通 + 一阶高通（同 StormATC 级联方式）。
            _lowPassState += _lowPassCoefficient * (sample - _lowPassState);
            float lowPassed = _lowPassState;
            _highPassState += _highPassCoefficient * (lowPassed - _highPassState);
            float filtered = lowPassed - _highPassState;

            // 2. 软压缩：包络跟随（attack/release），阈值以上按 3:1 衰减。
            float magnitude = MathF.Abs(filtered);
            float coefficient = magnitude > _envelope ? _attackCoefficient : _releaseCoefficient;
            _envelope += coefficient * (magnitude - _envelope);

            float gain = 1f;
            if (_envelope > CompressorThreshold)
            {
                gain = CompressorThreshold / _envelope;
                gain = (1f - 1f / CompressorRatio) + (1f / CompressorRatio) * gain;
            }

            gain = Lerp(1f, gain, strength);

            // 3. 轻底噪。
            float noise = ((float)_noise.NextDouble() * 2f - 1f) * staticLevel * StaticNoiseScale;
            float processed = filtered * gain + noise;

            // 4. 温和饱和。
            float drive = 1f + strength;
            processed = MathF.Tanh(processed * drive) / drive;

            // 5. 输出补偿 + 硬限幅。
            processed *= 1f + MakeupGainMax * strength;
            processed = Math.Clamp(processed, -LimiterCeiling, LimiterCeiling);

            destination[i] = processed;
        }

        return count;
    }

    /// <summary>
    /// 生成发射按键噪声点击（指数衰减噪声），移植自 StormATC 的 TransmissionClickProvider。
    /// </summary>
    public static float[] GenerateTransmissionClick(
        int sampleRateHz,
        TimeSpan duration,
        float amplitude = 0.12f,
        int? seed = null)
    {
        if (sampleRateHz <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz));
        }

        if (duration <= TimeSpan.Zero)
        {
            return Array.Empty<float>();
        }

        int total = (int)Math.Round(sampleRateHz * duration.TotalSeconds, MidpointRounding.AwayFromZero);
        if (total <= 0)
        {
            return Array.Empty<float>();
        }

        var random = seed is int value ? new Random(value) : new Random();
        var buffer = new float[total];
        float amp = MathF.Abs(amplitude);

        for (int i = 0; i < total; i++)
        {
            float progress = (float)i / total;
            float envelope = MathF.Exp(-6f * progress);
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            buffer[i] = noise * envelope * amp;
        }

        return buffer;
    }

    /// <summary>在通话音频前后加发射/收尾点击，返回拼接后的新数组。</summary>
    public static float[] BracketTransmission(
        ReadOnlySpan<float> body,
        int sampleRateHz,
        TimeSpan clickDuration,
        float amplitude = 0.12f,
        int? seed = null)
    {
        float[] click = GenerateTransmissionClick(sampleRateHz, clickDuration, amplitude, seed);
        var output = new float[body.Length + click.Length * 2];

        click.CopyTo(output, 0);
        body.CopyTo(output.AsSpan(click.Length));
        click.CopyTo(output.AsSpan(click.Length + body.Length));

        return output;
    }

    // 一阶滤波系数：y[n] = y[n-1] + k * (x[n] - y[n-1])，k = 1 - exp(-2πfc/fs)。
    private static float CalculateCoefficient(float cutoffHz, int sampleRateHz) =>
        1f - MathF.Exp(-2f * MathF.PI * cutoffHz / sampleRateHz);

    private static float Lerp(float from, float to, float amount) =>
        from + (to - from) * amount;
}
