using static DeskMate.App.Desktop.Native;

namespace DeskMate.App.Desktop;

/// <summary>Calls back at a steady rate from its own thread, which sleeps in between. Stopped, it uses nothing.</summary>
internal sealed class FrameClock : IDisposable
{
    private const uint HighResolution = 2, AllAccess = 0x1F0003;
    private readonly Action beat;
    private readonly ManualResetEventSlim running = new(false);
    private readonly Thread thread;
    private volatile int rate = 24;
    private volatile bool ended;

    public FrameClock(Action beat)
    {
        this.beat = beat;
        thread = new(Run) { IsBackground = true, Name = "Frame clock" };
        thread.Start();
    }

    public int Rate { get => rate; set => rate = Math.Clamp(value, 1, 120); }
    public bool IsRunning { get => running.IsSet; set { if (value) running.Set(); else running.Reset(); } }

    private void Run()
    {
        // The ordinary system timer is too coarse for 60 pictures a second.
        var timer = CreateWaitableTimerEx(0, 0, HighResolution, AllAccess);
        if (timer == 0) timer = CreateWaitableTimerEx(0, 0, 0, AllAccess);
        while (true)
        {
            running.Wait();
            if (ended) break;
            beat();
            var due = -10_000_000L / rate;
            if (timer != 0 && SetWaitableTimer(timer, due, 0, 0, 0, false)) WaitForSingleObject(timer, 1000); else Thread.Sleep(1000 / rate);
        }
        if (timer != 0) CloseHandle(timer);
    }

    public void Dispose() { ended = true; running.Set(); thread.Join(2000); running.Dispose(); }
}
