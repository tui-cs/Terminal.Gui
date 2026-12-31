using System.Collections.Concurrent;
using System.Diagnostics;

namespace ApplicationTests;

/// <summary>
///     Regression tests for #5666: stopping must not hang when the input thread is blocked in a read.
/// </summary>
public class MainLoopCoordinatorStopTests
{
    // Claude Code - claude-opus-5-6
    [Fact]
    public async Task Run_WhenCancelledWhilePeekStaysTrue_Exits ()
    {
        using CancellationTokenSource cts = new ();
        using BlockingInput input = new () { BlockReads = false };
        input.Initialize (new ConcurrentQueue<char> ());

        Task run = Task.Run (() => input.Run (cts.Token), TestContext.Current.CancellationToken);
        Assert.True (input.ReadEntered.Wait (TimeSpan.FromSeconds (10), TestContext.Current.CancellationToken));
        await cts.CancelAsync ();

        // Fails with a TimeoutException if the loop ignores cancellation.
        await run.WaitAsync (TimeSpan.FromSeconds (10), TestContext.Current.CancellationToken);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public async Task Stop_WhenFirstWakeIsLost_WakesAgain ()
    {
        using BlockingInput input = new () { WakesToIgnore = 1 };
        MainLoopCoordinator<char> coordinator = await StartAsync (input);
        coordinator.InputStopTimeout = TimeSpan.FromSeconds (30);

        coordinator.Stop ();

        Assert.True (input.Disposed);

        // Stop keeps waking until the input thread ends, so a busy machine can need more than two wakes.
        Assert.True (input.WakeCount >= 2, $"Expected at least 2 wakes, but got {input.WakeCount}.");
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public async Task Stop_WhenReadCannotBeWoken_ReturnsAfterTimeout ()
    {
        using BlockingInput input = new () { WakesToIgnore = int.MaxValue };
        MainLoopCoordinator<char> coordinator = await StartAsync (input);
        coordinator.InputStopTimeout = TimeSpan.FromMilliseconds (200);

        long started = Stopwatch.GetTimestamp ();
        coordinator.Stop ();

        Assert.False (input.Disposed);
        Assert.True (Stopwatch.GetElapsedTime (started) >= coordinator.InputStopTimeout);

        // Let the abandoned input thread finish.
        input.Release ();
    }

    private static async Task<MainLoopCoordinator<char>> StartAsync (BlockingInput input)
    {
        ApplicationMainLoop<char> loop = new ();
        MainLoopCoordinator<char> coordinator = new (new TimedEvents (), new ConcurrentQueue<char> (), loop, new BlockingInputFactory (input));
        await coordinator.StartInputTaskAsync (null);
        Assert.True (input.ReadEntered.Wait (TimeSpan.FromSeconds (10), TestContext.Current.CancellationToken));

        return coordinator;
    }

    private sealed class BlockingInputFactory (BlockingInput input) : AnsiComponentFactory
    {
        public override IInput<char> CreateInput () => input;
    }

    /// <summary>Always reports available input, but blocks in <see cref="Read"/> until it is woken.</summary>
    private sealed class BlockingInput : InputImpl<char>
    {
        private readonly ManualResetEventSlim _wake = new ();
        private int _wakeCount;

        public bool BlockReads { get; init; } = true;
        public int WakesToIgnore { get; init; }
        public int WakeCount => _wakeCount;
        public bool Disposed { get; private set; }
        public ManualResetEventSlim ReadEntered { get; } = new ();

        public override bool Peek () => true;

        public override IEnumerable<char> Read ()
        {
            ReadEntered.Set ();

            if (BlockReads)
            {
                _wake.Wait ();
            }

            return [];
        }

        internal override void CancelPendingRead ()
        {
            if (Interlocked.Increment (ref _wakeCount) <= WakesToIgnore)
            {
                return;
            }

            Release ();
        }

        public void Release () => _wake.Set ();

        public override void Dispose () => Disposed = true;
    }
}
