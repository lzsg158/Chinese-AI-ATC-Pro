using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// Real Windows microphone capture via winmm waveIn, producing the PCM format
/// the speech contract expects: 16 kHz, 16-bit, mono. <see cref="Begin"/>
/// throws when no recording device exists or the device cannot be opened, so
/// the caller can stay in text mode (fail-closed); it never fabricates audio.
/// Only one capture turn may be active at a time. A turn keeps at most
/// 120 seconds of PCM (3,840,000 bytes); anything recorded beyond that cap is
/// truncated (discarded) rather than growing memory without bound, and
/// <see cref="IHostSpeechCaptureTurn.StopAsync"/> returns the first
/// 120 seconds. This code has not been verified on real Windows hardware yet.
/// </summary>
public sealed class WindowsSpeechCapture : IHostSpeechCapture
{
    private readonly object _gate = new();
    private CaptureTurn? _active;

    public IHostSpeechCaptureTurn Begin()
    {
        lock (_gate)
        {
            if (_active is { } previous)
            {
                if (previous.IsRecording)
                    throw new InvalidOperationException("已有录音进行中，不能同时开始第二次采集。");
                // Previous turn is stopping/cancelled: give its device
                // cleanup a brief chance to finish so a quick PTT re-press
                // does not fail just because the handle is still closing.
                previous.WaitClosed(TimeSpan.FromSeconds(1));
                if (!previous.IsClosed)
                    throw new InvalidOperationException("上一次录音的设备尚未关闭完成，请稍后再试。");
                _active = null;
            }

            var turn = new CaptureTurn(closed =>
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_active, closed)) _active = null;
                }
            });
            _active = turn;
            try
            {
                turn.Start();
            }
            catch
            {
                if (ReferenceEquals(_active, turn)) _active = null;
                throw;
            }
            return turn;
        }
    }

    private sealed class CaptureTurn : IHostSpeechCaptureTurn
    {
        private const int SampleRate = 16000;
        private const int BytesPerSample = 2;
        private const int BufferBytes = SampleRate * BytesPerSample / 10; // 100 ms
        private const int BufferCount = 8;
        private const int MaxPcmBytes = SampleRate * BytesPerSample * 120; // 120 s cap

        private sealed class Buffer
        {
            public IntPtr Data;
            public IntPtr Header;
            public bool Prepared;
        }

        private readonly object _gate = new();
        private readonly MemoryStream _pcm = new();
        private readonly List<Buffer> _buffers = new();
        private readonly Dictionary<IntPtr, Buffer> _byHeader = new();
        private readonly Queue<Buffer> _requeue = new();
        private readonly AutoResetEvent _workerWake = new(false);
        private readonly ManualResetEventSlim _drained = new(false);
        private readonly ManualResetEventSlim _closedEvent = new(false);
        private readonly Action<CaptureTurn> _onClosed;
        // Rooted for the whole lifetime of the open device (until close in
        // cleanup, or forever via WinMm.RootAbandoned if the device hangs),
        // so the native callback thunk can never be collected early.
        private readonly WinMm.WaveCallback _callback;

        private IntPtr _handle;
        private Thread? _worker;
        private int _outstanding; // buffers currently owned by the device
        private bool _recording;
        private bool _stopping;
        private bool _cancelled;
        private bool _workerStop;
        private bool _cleanupDone;
        private string? _deviceError;
        private Task<ReadOnlyMemory<byte>>? _stopTask;

        public CaptureTurn(Action<CaptureTurn> onClosed)
        {
            _onClosed = onClosed;
            _callback = OnWaveIn;
        }

        public bool IsRecording
        {
            get { lock (_gate) return _recording && !_stopping; }
        }

        public bool IsClosed => _closedEvent.IsSet;

        public void WaitClosed(TimeSpan timeout) => _closedEvent.Wait(timeout);

        public void Start()
        {
            if (WinMm.waveInGetNumDevs() == 0)
                throw new InvalidOperationException("未检测到录音设备，语音采集不可用。");

            var format = WinMm.PcmFormat(SampleRate);
            var result = WinMm.waveInOpen(out _handle, WinMm.WaveMapper, ref format,
                _callback, IntPtr.Zero, WinMm.CallbackFunction);
            if (result != 0)
            {
                _handle = IntPtr.Zero;
                throw new InvalidOperationException(
                    $"打开录音设备失败：{WinMm.InError(result)}");
            }

            try
            {
                for (var i = 0; i < BufferCount; i++)
                {
                    var buffer = new Buffer
                    {
                        Data = Marshal.AllocHGlobal(BufferBytes),
                        Header = Marshal.AllocHGlobal(WinMm.WaveHdrSize),
                    };
                    _buffers.Add(buffer);
                    Marshal.StructureToPtr(new WinMm.WaveHdr
                    {
                        lpData = buffer.Data,
                        dwBufferLength = BufferBytes,
                    }, buffer.Header, false);
                    _byHeader[buffer.Header] = buffer;

                    result = WinMm.waveInPrepareHeader(_handle, buffer.Header,
                        (uint)WinMm.WaveHdrSize);
                    if (result != 0)
                        throw new InvalidOperationException(
                            $"准备录音缓冲失败：{WinMm.InError(result)}");
                    buffer.Prepared = true;

                    result = WinMm.waveInAddBuffer(_handle, buffer.Header,
                        (uint)WinMm.WaveHdrSize);
                    if (result != 0)
                        throw new InvalidOperationException(
                            $"提交录音缓冲失败：{WinMm.InError(result)}");
                    lock (_gate) _outstanding++;
                }

                // Re-queueing returned buffers happens on this worker, not in
                // the native callback (waveInAddBuffer is not on the list of
                // functions documented as safe to call from a wave callback).
                _worker = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "WindowsSpeechCapture.Requeue",
                };
                _worker.Start();

                lock (_gate) _recording = true;
                result = WinMm.waveInStart(_handle);
                if (result != 0)
                    throw new InvalidOperationException(
                        $"启动录音失败：{WinMm.InError(result)}");
            }
            catch
            {
                // StopCore performs the full device cleanup and then rethrows
                // via the task; here we only need the cleanup side effect.
                lock (_gate)
                {
                    _cancelled = true;
                    _stopTask ??= Task.Run(StopCore);
                }
                // Wait on the closed event, not the task: Begin holds the
                // capture gate and cleanup's owner callback needs that gate,
                // so waiting for full task completion here would deadlock
                // until the timeout. The event is set before that callback.
                _closedEvent.Wait(TimeSpan.FromSeconds(6));
                throw;
            }
        }

        public async Task<ReadOnlyMemory<byte>> StopAsync(CancellationToken token)
        {
            Task<ReadOnlyMemory<byte>> task;
            lock (_gate)
            {
                // The device is stopped exactly once, in the background, even
                // if this caller's token is already cancelled: cancelling the
                // wait must not leave the microphone running.
                _stopTask ??= Task.Run(StopCore);
                task = _stopTask;
            }
            return await task.WaitAsync(token).ConfigureAwait(false);
        }

        public void Cancel()
        {
            try
            {
                lock (_gate)
                {
                    if (_cleanupDone) return;
                    // Cancel after a successful StopAsync is a no-op: the
                    // caller already owns the returned PCM copy.
                    if (_stopTask is { IsCompletedSuccessfully: true }) return;
                    _cancelled = true;
                    _stopTask ??= Task.Run(StopCore);
                }
            }
            catch
            {
                // Cancel must never throw into UI/teardown paths.
            }
        }

        private void OnWaveIn(IntPtr handle, uint message, IntPtr instance,
            IntPtr param1, IntPtr param2)
        {
            if (message != WinMm.WimData) return;
            lock (_gate)
            {
                if (!_byHeader.TryGetValue(param1, out var buffer)) return;
                var header = Marshal.PtrToStructure<WinMm.WaveHdr>(param1);
                // Clamp to the buffer size: never trust a driver-reported
                // length beyond the allocation it was given.
                var count = (int)Math.Min(header.dwBytesRecorded, (uint)BufferBytes);
                if (!_cancelled && count > 0)
                {
                    var room = MaxPcmBytes - (int)_pcm.Length;
                    var take = Math.Min(count, Math.Max(room, 0));
                    if (take > 0)
                    {
                        var chunk = new byte[take];
                        Marshal.Copy(header.lpData, chunk, 0, take);
                        _pcm.Write(chunk, 0, take);
                    }
                    // Beyond MaxPcmBytes the audio is truncated (discarded);
                    // buffers keep cycling so the device never stalls.
                }

                _outstanding--;
                if (_stopping)
                {
                    if (_outstanding == 0) _drained.Set();
                }
                else
                {
                    _requeue.Enqueue(buffer);
                    _workerWake.Set();
                }
            }
        }

        private void WorkerLoop()
        {
            while (true)
            {
                _workerWake.WaitOne();
                while (true)
                {
                    lock (_gate)
                    {
                        if (_workerStop) return;
                        if (_requeue.Count == 0) break;
                        var buffer = _requeue.Dequeue();
                        if (_stopping) continue; // already counted as returned
                        // Add + count under the same lock StopCore uses to set
                        // _stopping, so a buffer can never be handed to the
                        // device after the reset that is supposed to return it.
                        var result = WinMm.waveInAddBuffer(_handle, buffer.Header,
                            (uint)WinMm.WaveHdrSize);
                        if (result == 0)
                            _outstanding++;
                        else
                            _deviceError ??=
                                $"录音缓冲重新提交失败：{WinMm.InError(result)}";
                    }
                }
            }
        }

        private ReadOnlyMemory<byte> StopCore()
        {
            var abandoned = false;
            try
            {
                lock (_gate)
                {
                    _stopping = true;
                    _recording = false;
                    if (_outstanding == 0) _drained.Set();
                }

                if (_handle != IntPtr.Zero)
                {
                    // Stop marks the in-progress buffer done with its real
                    // byte count; Reset returns every still-queued buffer.
                    // Final PCM is only read after all WIM_DATA callbacks
                    // have delivered their buffers back.
                    WinMm.waveInStop(_handle);
                    WinMm.waveInReset(_handle);
                }

                if (!_drained.Wait(TimeSpan.FromSeconds(5)))
                {
                    // The device did not return its buffers. If it also
                    // refuses to close, its buffers/headers/delegate must be
                    // leaked (rooted) rather than freed under a live device.
                    var closeResult = _handle == IntPtr.Zero
                        ? 0
                        : WinMm.waveInClose(_handle);
                    if (closeResult != 0)
                    {
                        abandoned = true;
                        WinMm.RootAbandoned(this);
                        throw new InvalidOperationException(
                            "录音设备未在时限内返回缓冲且拒绝关闭，已放弃该设备句柄；本次采集作废。");
                    }
                    _handle = IntPtr.Zero; // closed: device no longer touches buffers
                    foreach (var buffer in _buffers) buffer.Prepared = false;
                }
                else
                {
                    CloseDrainedDevice();
                }

                lock (_gate)
                {
                    if (_cancelled) throw new OperationCanceledException();
                    if (_deviceError is not null)
                        throw new InvalidOperationException(_deviceError);
                    return _pcm.ToArray();
                }
            }
            finally
            {
                FinishCleanup(abandoned);
            }
        }

        // All buffers are back from the device. Unprepare/close failures at
        // this point cannot corrupt the already-collected PCM, so they only
        // leak the affected native pieces instead of failing the turn.
        private void CloseDrainedDevice()
        {
            foreach (var buffer in _buffers)
            {
                if (!buffer.Prepared) continue;
                if (WinMm.waveInUnprepareHeader(_handle, buffer.Header,
                        (uint)WinMm.WaveHdrSize) == 0)
                    buffer.Prepared = false;
                else
                    WinMm.RootAbandoned(buffer);
            }
            if (_handle != IntPtr.Zero)
            {
                if (WinMm.waveInClose(_handle) == 0)
                    _handle = IntPtr.Zero;
                else
                    WinMm.RootAbandoned(this);
            }
        }

        private void FinishCleanup(bool abandoned)
        {
            lock (_gate)
            {
                _cleanupDone = true;
                _workerStop = true;
                if (!abandoned)
                {
                    // Clearing the lookup under the callback's lock means a
                    // late callback finds nothing and touches no freed memory.
                    _byHeader.Clear();
                    foreach (var buffer in _buffers)
                    {
                        if (buffer.Prepared) continue; // leaked on purpose above
                        if (buffer.Data != IntPtr.Zero) Marshal.FreeHGlobal(buffer.Data);
                        if (buffer.Header != IntPtr.Zero) Marshal.FreeHGlobal(buffer.Header);
                        buffer.Data = IntPtr.Zero;
                        buffer.Header = IntPtr.Zero;
                    }
                }
            }
            _workerWake.Set();
            if (_worker is { } worker && worker != Thread.CurrentThread)
                worker.Join(TimeSpan.FromSeconds(1));
            _closedEvent.Set();
            GC.KeepAlive(_callback);
            try { _onClosed(this); }
            catch { /* owner bookkeeping must not break device cleanup */ }
        }
    }
}

/// <summary>
/// Real Windows playback via winmm waveOut. The PCM contract is 16-bit mono
/// at <see cref="HostSynthesizedSpeech.SampleRate"/> (24 kHz for the current
/// TTS). The returned task completes only from the device's WOM_DONE
/// callbacks: <see cref="HostAudioTerminal.Completed"/> after every buffer
/// finished, <see cref="HostAudioTerminal.Cancelled"/> after a stop request
/// reset the device and its buffers came back, and
/// <see cref="HostAudioTerminal.Failed"/> for device/format errors. No timer
/// ever substitutes for the device terminal state, and cancellation does not
/// complete the task before the device has actually stopped. Only one
/// playback may run at a time; a concurrent call fails closed. This code has
/// not been verified on real Windows hardware yet.
/// </summary>
public sealed class WindowsAudioOutput : IHostAudioOutput
{
    private const int MaxPcmBytes = 32 * 1024 * 1024;
    private int _playing;

    public async Task<HostAudioTerminal> PlayAsync(
        HostSynthesizedSpeech speech, Action outputStarted, CancellationToken stop)
    {
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(outputStarted);

        if (stop.IsCancellationRequested) return HostAudioTerminal.Cancelled;
        if (speech.Pcm.IsEmpty || speech.Pcm.Length % 2 != 0 ||
            speech.Pcm.Length > MaxPcmBytes ||
            speech.SampleRate is < 8000 or > 192000)
            return HostAudioTerminal.Failed;
        if (Interlocked.Exchange(ref _playing, 1) == 1)
            return HostAudioTerminal.Failed;

        var session = new Playback(speech);
        try
        {
            return await session.RunAsync(outputStarted, stop).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _playing, 0);
        }
    }

    private sealed class Playback
    {
        private sealed class Chunk
        {
            public IntPtr Data;
            public IntPtr Header;
            public bool Prepared;
        }

        private readonly HostSynthesizedSpeech _speech;
        private readonly List<Chunk> _chunks = new();
        private readonly TaskCompletionSource<bool> _done =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        // Rooted until the device is closed (or forever via
        // WinMm.RootAbandoned if cleanup fails), so the native callback
        // thunk can never be collected while the device may still call it.
        private readonly WinMm.WaveCallback _callback;

        private IntPtr _handle;
        private int _remaining; // chunks not yet returned via WOM_DONE
        private int _cancelRequested;
        private int _written; // 1 once at least one buffer reached the device

        public Playback(HostSynthesizedSpeech speech)
        {
            _speech = speech;
            _callback = OnWaveOut;
        }

        public async Task<HostAudioTerminal> RunAsync(
            Action outputStarted, CancellationToken stop)
        {
            // Registered before opening so a stop that arrives at any point
            // is either seen before writing (nothing is played) or resets
            // the device after writing (buffers return via WOM_DONE).
            var registration = stop.Register(OnStopRequested);
            var queued = 0;
            var failed = false;
            try
            {
                if (WinMm.waveOutGetNumDevs() == 0) return HostAudioTerminal.Failed;
                if (Volatile.Read(ref _cancelRequested) == 1)
                    return HostAudioTerminal.Cancelled;

                var format = WinMm.PcmFormat(_speech.SampleRate);
                var result = WinMm.waveOutOpen(out _handle, WinMm.WaveMapper,
                    ref format, _callback, IntPtr.Zero, WinMm.CallbackFunction);
                if (result != 0)
                {
                    _handle = IntPtr.Zero;
                    return HostAudioTerminal.Failed;
                }

                if (!PrepareChunks()) return HostAudioTerminal.Failed;
                if (Volatile.Read(ref _cancelRequested) == 1)
                    return HostAudioTerminal.Cancelled;

                // Count every chunk up front: a fast device may return the
                // first buffer before later ones are even written, and the
                // terminal signal must wait for all of them.
                Volatile.Write(ref _remaining, _chunks.Count);
                for (var i = 0; i < _chunks.Count; i++)
                {
                    result = WinMm.waveOutWrite(_handle, _chunks[i].Header,
                        (uint)WinMm.WaveHdrSize);
                    if (result != 0)
                    {
                        failed = true;
                        // The failed chunk and everything after it will never
                        // produce WOM_DONE; account for them here. Buffers
                        // already queued still must come back before return.
                        if (Interlocked.Add(ref _remaining, -(_chunks.Count - i)) == 0)
                            _done.TrySetResult(
                                Volatile.Read(ref _cancelRequested) == 1);
                        break;
                    }
                    queued++;
                }

                if (queued == 0)
                    return Volatile.Read(ref _cancelRequested) == 1
                        ? HostAudioTerminal.Cancelled
                        : HostAudioTerminal.Failed;

                Volatile.Write(ref _written, 1);
                if (Volatile.Read(ref _cancelRequested) == 1 || failed)
                    WinMm.waveOutReset(_handle);

                // The device has genuinely started (buffers written and not
                // paused); only now may the owner be told playback began.
                try
                {
                    outputStarted();
                }
                catch
                {
                    failed = true;
                    WinMm.waveOutReset(_handle);
                }

                // Terminal state comes from WOM_DONE callbacks only. Even
                // after a stop request this waits until the reset device has
                // returned every buffer.
                var cancelledAtTerminal = await _done.Task.ConfigureAwait(false);
                if (failed) return HostAudioTerminal.Failed;
                return cancelledAtTerminal
                    ? HostAudioTerminal.Cancelled
                    : HostAudioTerminal.Completed;
            }
            catch
            {
                // Unexpected failure (e.g. allocation) after buffers reached
                // the device: stop it and still wait for its callbacks
                // before reporting, so no second output can overlap this one.
                if (queued > 0 && Volatile.Read(ref _remaining) > 0)
                {
                    try
                    {
                        WinMm.waveOutReset(_handle);
                        await _done.Task.ConfigureAwait(false);
                    }
                    catch { /* terminal state stays Failed below */ }
                }
                return HostAudioTerminal.Failed;
            }
            finally
            {
                // Dispose first (waits out any in-flight stop callback) so a
                // late cancellation can never reset an already-closed handle.
                registration.Dispose();
                Cleanup();
            }
        }

        private bool PrepareChunks()
        {
            var pcm = _speech.Pcm.Span;
            var chunkBytes = Math.Max(2, _speech.SampleRate); // ~0.5 s of 16-bit mono
            chunkBytes -= chunkBytes % 2;
            try
            {
                for (var offset = 0; offset < pcm.Length; offset += chunkBytes)
                {
                    var length = Math.Min(chunkBytes, pcm.Length - offset);
                    var chunk = new Chunk
                    {
                        Data = Marshal.AllocHGlobal(length),
                        Header = Marshal.AllocHGlobal(WinMm.WaveHdrSize),
                    };
                    _chunks.Add(chunk);
                    Marshal.Copy(pcm.Slice(offset, length).ToArray(), 0, chunk.Data, length);
                    Marshal.StructureToPtr(new WinMm.WaveHdr
                    {
                        lpData = chunk.Data,
                        dwBufferLength = (uint)length,
                    }, chunk.Header, false);
                    if (WinMm.waveOutPrepareHeader(_handle, chunk.Header,
                            (uint)WinMm.WaveHdrSize) != 0)
                        return false;
                    chunk.Prepared = true;
                }
                return _chunks.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private void OnStopRequested()
        {
            Interlocked.Exchange(ref _cancelRequested, 1);
            // If buffers are already with the device, reset it now; its
            // WOM_DONE callbacks produce the Cancelled terminal. If nothing
            // is written yet, RunAsync sees the flag and either plays
            // nothing or resets right after writing. The flag/written pair
            // is ordered with Interlocked/Volatile so one side always resets.
            if (Volatile.Read(ref _written) == 1)
            {
                var handle = Volatile.Read(ref _handle);
                if (handle != IntPtr.Zero) WinMm.waveOutReset(handle);
            }
        }

        private void OnWaveOut(IntPtr handle, uint message, IntPtr instance,
            IntPtr param1, IntPtr param2)
        {
            if (message != WinMm.WomDone) return;
            if (Interlocked.Decrement(ref _remaining) == 0)
            {
                // Snapshot cancellation at the device terminal moment: a stop
                // requested after natural completion does not rewrite it.
                _done.TrySetResult(Volatile.Read(ref _cancelRequested) == 1);
            }
        }

        private void Cleanup()
        {
            if (Volatile.Read(ref _remaining) > 0)
            {
                // Buffers are still with the device (only reachable if the
                // wait above was abandoned by an unexpected path). Leak and
                // root everything rather than freeing under a live device.
                WinMm.RootAbandoned(this);
                return;
            }
            foreach (var chunk in _chunks)
            {
                if (chunk.Prepared)
                {
                    if (_handle != IntPtr.Zero &&
                        WinMm.waveOutUnprepareHeader(_handle, chunk.Header,
                            (uint)WinMm.WaveHdrSize) == 0)
                        chunk.Prepared = false;
                    else
                        WinMm.RootAbandoned(chunk);
                }
                if (!chunk.Prepared)
                {
                    if (chunk.Data != IntPtr.Zero) Marshal.FreeHGlobal(chunk.Data);
                    if (chunk.Header != IntPtr.Zero) Marshal.FreeHGlobal(chunk.Header);
                    chunk.Data = IntPtr.Zero;
                    chunk.Header = IntPtr.Zero;
                }
            }
            if (_handle != IntPtr.Zero)
            {
                if (WinMm.waveOutClose(_handle) == 0)
                    _handle = IntPtr.Zero;
                else
                    WinMm.RootAbandoned(this);
            }
            GC.KeepAlive(_callback);
        }
    }
}

/// <summary>winmm waveIn/waveOut interop. Declarations only; the DLL is
/// loaded by the Windows runtime, so this compiles under
/// EnableWindowsTargeting on any OS.</summary>
internal static class WinMm
{
    public const uint WaveMapper = 0xFFFFFFFF;
    public const uint CallbackFunction = 0x00030000;
    public const uint WimData = 0x3C0;
    public const uint WomDone = 0x3BD;

    private static readonly List<object> AbandonedRoots = new();

    /// <summary>Keeps a device session (delegate, buffers, handle) alive
    /// forever when a misbehaving device makes safe cleanup impossible.
    /// Leaking a few buffers is preferable to freeing memory a live device
    /// may still write to or call back into.</summary>
    public static void RootAbandoned(object session)
    {
        lock (AbandonedRoots) AbandonedRoots.Add(session);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WaveFormatEx
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WaveHdr
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    public static readonly int WaveHdrSize = Marshal.SizeOf<WaveHdr>();

    public static WaveFormatEx PcmFormat(int sampleRate) => new()
    {
        wFormatTag = 1, // WAVE_FORMAT_PCM
        nChannels = 1,
        nSamplesPerSec = (uint)sampleRate,
        nAvgBytesPerSec = (uint)(sampleRate * 2),
        nBlockAlign = 2,
        wBitsPerSample = 16,
        cbSize = 0,
    };

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate void WaveCallback(IntPtr handle, uint message,
        IntPtr instance, IntPtr param1, IntPtr param2);

    [DllImport("winmm.dll")]
    public static extern uint waveInGetNumDevs();

    [DllImport("winmm.dll")]
    public static extern uint waveInOpen(out IntPtr handle, uint deviceId,
        ref WaveFormatEx format, WaveCallback callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    public static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveInStart(IntPtr handle);

    [DllImport("winmm.dll")]
    public static extern uint waveInStop(IntPtr handle);

    [DllImport("winmm.dll")]
    public static extern uint waveInReset(IntPtr handle);

    [DllImport("winmm.dll")]
    public static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveInClose(IntPtr handle);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "waveInGetErrorTextW")]
    public static extern uint waveInGetErrorText(uint error, StringBuilder text, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveOutGetNumDevs();

    [DllImport("winmm.dll")]
    public static extern uint waveOutOpen(out IntPtr handle, uint deviceId,
        ref WaveFormatEx format, WaveCallback callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    public static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveOutReset(IntPtr handle);

    [DllImport("winmm.dll")]
    public static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    public static extern uint waveOutClose(IntPtr handle);

    public static string InError(uint code)
    {
        var text = new StringBuilder(256);
        return waveInGetErrorText(code, text, (uint)text.Capacity) == 0 && text.Length > 0
            ? $"{text} (MMRESULT {code})"
            : $"MMRESULT {code}";
    }
}
