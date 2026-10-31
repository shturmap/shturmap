using System.Runtime.InteropServices;
using Shturmap.Session;

namespace Shturmap.App;

/// <summary>
/// Plays Halloween's sounds, one at a time, from the WAVs beside the app (docs/DESIGN.md, "Halloween"), with Windows' own
/// PlaySound and no package. Without SND_SYSTEM a sound goes to the app's own audio session, so the volume mixer has the
/// app apart from Windows' sounds, and the mixer is the way out: the owner chose no setting. Checked 2026-10-31 on pure
/// silence: a session of the app's process, not the system sounds', active while it plays and inactive after.
/// It waits for the sound on a thread of the pool: with SND_ASYNC PlaySound says yes at once to a file that is missing or
/// no WAV (checked the same day), so a failure could never be told; and the window's thread has no business waiting on the
/// audio stack. A failure is one WARN line, never a crash or a report of its own.
/// </summary>
public sealed class HalloweenSoundPlayer
{
    private const uint SndNoDefault = 0x0002;
    private const uint SndFileName = 0x0002_0000;

    /// <summary>Where the sounds are installed.</summary>
    public static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");

    private int _playing;

    /// <summary>Plays a file of <see cref="Folder"/> (a full path goes as given) and returns at once; nothing, while
    /// another one still plays.</summary>
    public void Play(string file)
    {
        if (Interlocked.CompareExchange(ref _playing, 1, 0) != 0)
            return;
        _ = Task.Run(() =>
        {
            var name = Path.GetFileName(file);
            try
            {
                var path = Path.Combine(Folder, file);
                if (!File.Exists(path))
                    AppLog.Warn($"Halloween's sound {name} wasn't played: the file isn't there");
                else if (PlaySound(path, 0, SndFileName | SndNoDefault))
                    AppLog.Debug($"Halloween's sound {name} played");
                else
                    AppLog.Warn($"Halloween's sound {name} wasn't played: Windows couldn't (no audio device, or no WAV it can read)");
            }
            catch (Exception e)
            {
                // Whatever it is (a Windows without winmm, say), a sound is no reason for a crash record.
                AppLog.Warn($"Halloween's sound {name} wasn't played", e);
            }
            finally
            {
                Volatile.Write(ref _playing, 0);
            }
        });
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string sound, nint module, uint flags);
}
