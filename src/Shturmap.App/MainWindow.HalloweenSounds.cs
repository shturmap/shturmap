using Microsoft.UI.Dispatching;
using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.App;

// Halloween's sounds, in a raid only (owner, 2026-10-31; docs/DESIGN.md, "Halloween", "The sounds"; Rules.HalloweenSounds
// says when and which). Nothing shows when one plays, nothing takes the focus, and the study log and the reports don't
// hear of it. No setting (the owner's choice): the way out is Windows' volume mixer, where HalloweenSoundPlayer's sounds
// have the app's own name. Outside the season this timer doesn't tick.
public sealed partial class MainWindow
{
    private readonly HalloweenSoundPlayer _soundPlayer = new();
    private DispatcherQueueTimer? _soundLook;
    private HalloweenSoundState? _sounds;

    /// <summary>Whether this run may play by itself (Rules.HalloweenSounds.RunPlays): never a snapshot's or a fake game's.</summary>
    public bool RunPlaysSounds { get; set; }

    private bool SoundsOn =>
#if DEVTOOLS
        DevSoundNow is not null ||
#endif
        RunPlaysSounds && HalloweenNow;

    // From the second's clock: the looks start when the season does, a window left open overnight too, and stop with it.
    private void KeepSoundLook()
    {
        var on = SoundsOn;
        if (on == (_soundLook?.IsRunning ?? false))
            return;
        if (!on)
        {
            _soundLook!.Stop();
            return;
        }
        _soundLook ??= WindowTimer(LookForSound);
        _soundLook.Interval = HalloweenSounds.LookEvery;
#if DEVTOOLS
        if (DevSoundNow is not null)
            _soundLook.Interval = TimeSpan.FromSeconds(1);
#endif
        _sounds = HalloweenSounds.Start(DateTime.UtcNow, Random.Shared);
        _soundLook.Start();
    }

    private void LookForSound()
    {
        // What the logs held at the start is the past: the phase isn't the game's yet.
        if (_session.ReadingLogBack || _sounds is null)
            return;
#if DEVTOOLS
        if (DevSoundNow is { } file)
        {
            DevSoundNow = null;
            _soundLook!.Interval = HalloweenSounds.LookEvery;
            _soundPlayer.Play(file);
            return;
        }
#endif
        var raid = Volatile.Read(ref _snapshot)?.Raid ?? new RaidState();
        var (state, sound) = HalloweenSounds.Look(_sounds, HalloweenSounds.All, DateTime.UtcNow, raid, _session.LogsWrittenAtUtc, Random.Shared);
        _sounds = state;
        if (sound is not null)
            _soundPlayer.Play(sound.File);
    }

#if DEVTOOLS
    /// <summary>"--sound-now &lt;file&gt;" (a developer build; never with a snapshot or the demo): this file through the real
    /// timer and player, as soon as the logs are read back, a name in Assets\Sounds\ or a full path; then as any run.</summary>
    public string? DevSoundNow { get; set; }
#endif
}
