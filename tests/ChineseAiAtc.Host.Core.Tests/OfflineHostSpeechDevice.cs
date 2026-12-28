using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>Explicit test injection. Never opened or selected by production startup.
/// </summary>
internal sealed class OfflineHostSpeechDevice : IHostSpeechCapture, IHostSpeechCaptureTurn,
    IHostSpeechRecognizer, IHostSpeechSynthesizer, IHostAudioOutput
{
    public HostSpeechAdapters Adapters => new(this, this, this, this, IsOfflineSimulation: true);
    public HostSpeechRecognition Recognition { get; set; } = new(true, "CCA1234，申请推出。", .99);
    public Exception? RecognitionFailure { get; set; }
    public bool FailSynthesis { get; set; }
    public bool ReportStart { get; set; } = true;
    public bool StopRequested { get; private set; }
    public int Captures { get; private set; }
    public int Recognitions { get; private set; }
    public int MaximumConcurrent { get; private set; }
    public List<AudioRequest> SynthesisRequests { get; } = [];
    public TaskCompletionSource<HostSpeechRecognition>? PendingRecognition { get; set; }
    private TaskCompletionSource<HostAudioTerminal>? pendingOutput;
    private int concurrent;
    public bool Playing => pendingOutput is not null;

    public IHostSpeechCaptureTurn Begin() { Captures++; return this; }
    public Task<ReadOnlyMemory<byte>> StopAsync(CancellationToken token) =>
        Task.FromResult<ReadOnlyMemory<byte>>(new byte[] { 1, 0, 2, 0 });
    public void Cancel() { }
    public Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
    {
        Recognitions++;
        return RecognitionFailure is { } failure ? Task.FromException<HostSpeechRecognition>(failure)
            : PendingRecognition?.Task ?? Task.FromResult(Recognition);
    }
    public Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
    {
        SynthesisRequests.Add(exactRequest);
        return Task.FromResult<HostSynthesizedSpeech?>(FailSynthesis ? null : new(new byte[] { 1, 0, 2, 0 }, 24000));
    }
    public async Task<HostAudioTerminal> PlayAsync(HostSynthesizedSpeech speech, Action started, CancellationToken stop)
    {
        if (pendingOutput is not null) throw new InvalidOperationException("overlapping output");
        pendingOutput = new(TaskCreationOptions.RunContinuationsAsynchronously);
        StopRequested = false;
        using var registration = stop.Register(() => StopRequested = true);
        MaximumConcurrent = Math.Max(MaximumConcurrent, ++concurrent);
        if (ReportStart) started();
        try { return await pendingOutput.Task; }
        finally { pendingOutput = null; concurrent--; }
    }
    public void Finish(HostAudioTerminal terminal) =>
        (pendingOutput ?? throw new InvalidOperationException("no output")).SetResult(terminal);
}
