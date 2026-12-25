using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// The window's thread's context (WindowThreadContext; the crash of 2026-11-04): a contended lock's wait goes through it,
/// not through the runtime's own wait, which on the window's single-threaded apartment dispatches window messages and let
/// XAML in again in the middle of its layout.
/// </summary>
public class WindowThreadContextTests
{
    // Runs on a thread of its own with the context on it, in a single-threaded apartment as the window's thread is.
    private static T OnThread<T>(SynchronizationContext context, Func<T> work)
    {
        T result = default!;
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                result = work();
            }
            catch (Exception e)
            {
                failed = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "the thread didn't end");
        if (failed is not null)
            throw new InvalidOperationException("The thread failed", failed);
        return result;
    }

    [Fact]
    public void A_contended_lock_waits_through_the_context()
    {
        var context = new WindowThreadContext(new SynchronizationContext());
        var gate = new object();
        using var holding = new ManualResetEventSlim();
        using var entering = new ManualResetEventSlim();
        var before = 0;
        var holder = new Thread(() =>
        {
            lock (gate)
            {
                holding.Set();
                // Held until the other thread waits for it, however late a busy PC starts that thread.
                entering.Wait();
                SpinWait.SpinUntil(() => context.Waits > Volatile.Read(ref before), 5000);
            }
        });
        holder.Start();
        holding.Wait();
        var (waits, entered) = OnThread(context, () =>
        {
            Volatile.Write(ref before, context.Waits);
            entering.Set();
            lock (gate)
                return (context.Waits - before, true);
        });
        holder.Join();
        Assert.True(entered);
        Assert.True(waits >= 1, $"the lock's wait went past the context ({waits} waits through it)");
    }

    [Fact]
    public void Its_wait_returns_what_the_handles_did()
    {
        var context = new WindowThreadContext(new SynchronizationContext());
        using var set = new ManualResetEvent(true);
        using var unset = new ManualResetEvent(false);
        var (signalled, timedOut) = OnThread(context, () =>
            (context.Wait([unset.SafeWaitHandle.DangerousGetHandle(), set.SafeWaitHandle.DangerousGetHandle()], false, 1000),
             context.Wait([unset.SafeWaitHandle.DangerousGetHandle()], false, 50)));
        Assert.Equal(1, signalled);
        Assert.Equal(0x102, timedOut); // WAIT_TIMEOUT
    }

    [Fact]
    public void A_wait_for_a_task_finishes_through_it()
    {
        var context = new WindowThreadContext(new SynchronizationContext());
        var value = OnThread(context, () => Task.Run(async () =>
        {
            await Task.Delay(100);
            return 42;
        }).Result);
        Assert.Equal(42, value);
    }

    // Posts and sends go to WinUI's own context, and a copy keeps waiting through itself.
    [Fact]
    public void It_posts_through_the_window_context_and_its_copy_keeps_its_waits()
    {
        var inner = new CountingContext();
        var context = new WindowThreadContext(inner);
        context.Post(_ => { }, null);
        context.Send(_ => { }, null);
        Assert.Equal((1, 1), (inner.Posts, inner.Sends));
        var copy = Assert.IsType<WindowThreadContext>(context.CreateCopy());
        Assert.True(copy.IsWaitNotificationRequired());
        Assert.True(context.IsWaitNotificationRequired());
    }

    private sealed class CountingContext : SynchronizationContext
    {
        public int Posts { get; private set; }
        public int Sends { get; private set; }

        public override void Post(SendOrPostCallback d, object? state) => Posts++;

        public override void Send(SendOrPostCallback d, object? state) => Sends++;

        public override SynchronizationContext CreateCopy() => new CountingContext();
    }
}
