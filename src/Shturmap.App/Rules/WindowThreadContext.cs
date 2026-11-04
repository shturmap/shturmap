using System.Runtime.InteropServices;

namespace Shturmap.App.Rules;

/// <summary>
/// The window's thread's SynchronizationContext: WinUI's own (DispatcherQueueSynchronizationContext) for whatever is posted
/// or sent to the thread, and waits that dispatch no window messages while the thread is blocked.
/// <para>
/// The crash of 2026-11-04 (the owner's dev build 0.7.6-dev.261104184031, in a raid on Customs: Microsoft.UI.Xaml.dll's
/// fail-fast 0xc000027b with E_UNEXPECTED, no managed exception). The user-mode dump showed the window's thread inside
/// XAML's layout of a template (its generated IComponentConnector.Connect), creating the .NET wrapper of a XAML object and
/// waiting for a lock under ComWrappers' wrapper registration: a table behind one Monitor lock for every thread, held at
/// that moment by another (the extract list's reader was decoding the new raid screenshot through WinRT). On a
/// single-threaded apartment the runtime's wait for a lock dispatches window messages (COM's modal loop,
/// CoWaitForMultipleHandles); one was XAML's own, through CoreMessaging, and XAML, entered again in the middle of its
/// layout, ended the process (the raw stack: the runtime's wait, combase, user32's dispatch, CoreMessagingXP, then
/// Microsoft.UI.Xaml.dll at the fault's offset and KERNELBASE's fail-fast). The taps' code wasn't on it.
/// </para>
/// <para>
/// A context that asks for wait notification (<see cref="SynchronizationContext.SetWaitNotificationRequired"/>) is given
/// every alertable wait of its thread, a contended lock's included: the runtime calls <see cref="Wait"/> instead of its
/// own pumping wait. This one waits on the handles alone, as WPF's dispatcher does while it lays out, so nothing enters
/// XAML while it waits. The window's thread waits only for work that runs elsewhere (a map's floors read on the thread
/// pool, the website demo's tasks already done, a lock's holder), never for work that needs the window's thread itself.
/// </para>
/// </summary>
public sealed class WindowThreadContext : SynchronizationContext
{
    private readonly SynchronizationContext _inner;
    private int _waits;

    /// <summary>A context that posts and sends through <paramref name="inner"/>, WinUI's own for the window's thread.</summary>
    public WindowThreadContext(SynchronizationContext inner)
    {
        _inner = inner;
        SetWaitNotificationRequired();
    }

    /// <summary>The waits made through this context (the developer view's check, and the tests').</summary>
    public int Waits => Volatile.Read(ref _waits);

    public override void Post(SendOrPostCallback d, object? state) => _inner.Post(d, state);

    public override void Send(SendOrPostCallback d, object? state) => _inner.Send(d, state);

    public override SynchronizationContext CreateCopy() => new WindowThreadContext(_inner.CreateCopy());

    public override void OperationStarted() => _inner.OperationStarted();

    public override void OperationCompleted() => _inner.OperationCompleted();

    /// <summary>Waits on the handles, dispatching nothing: WaitForMultipleObjectsEx's result, as the runtime takes it.</summary>
    public override int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
    {
        ArgumentNullException.ThrowIfNull(waitHandles);
        Interlocked.Increment(ref _waits);
        return unchecked((int)WaitForMultipleObjectsEx((uint)waitHandles.Length, waitHandles, waitAll, unchecked((uint)millisecondsTimeout), false));
    }

    [DllImport("kernel32.dll")]
    private static extern uint WaitForMultipleObjectsEx(uint nCount, IntPtr[] lpHandles, [MarshalAs(UnmanagedType.Bool)] bool bWaitAll,
        uint dwMilliseconds, [MarshalAs(UnmanagedType.Bool)] bool bAlertable);
}
