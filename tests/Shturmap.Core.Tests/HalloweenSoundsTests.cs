using System.Text;
using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.Core.Tests;

public class HalloweenSoundsTests
{
    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly HalloweenSound Wind = new("wind.wav", InRaid: true);
    private static readonly HalloweenSound Moan = new("moan.wav", InRaid: true);
    private static readonly HalloweenSound Steps = new("steps.wav", InRaid: false);

    // A state whose sound is due now, looked at a moment ago.
    private static HalloweenSoundState DueAt(DateTime now, bool playedThisRaid = false, string? last = null) =>
        new(now, now, playedThisRaid, last);

    private static HalloweenSound? Pick(IReadOnlyList<HalloweenSound> sounds, RaidPhase phase, bool playedThisRaid = false, string? last = null) =>
        HalloweenSounds.Look(DueAt(Noon, playedThisRaid, last), sounds, Noon, phase, new Random(1)).Sound;

    [Fact]
    public void With_an_empty_list_nothing_is_ever_due()
    {
        foreach (var phase in Enum.GetValues<RaidPhase>())
            Assert.Null(Pick([], phase));
    }

    [Theory]
    [InlineData(RaidPhase.Menu)]
    [InlineData(RaidPhase.Loading)]
    [InlineData(RaidPhase.InRaid)]
    public void A_sound_that_is_due_plays_in_the_menus_while_a_raid_loads_and_in_a_raid(RaidPhase phase) =>
        Assert.Equal(Wind, Pick([Wind], phase));

    [Fact]
    public void Nothing_is_due_before_its_time()
    {
        var state = DueAt(Noon + TimeSpan.FromSeconds(1));
        Assert.Null(HalloweenSounds.Look(state with { LookedAt = Noon }, [Wind], Noon, RaidPhase.Menu, new Random(1)).Sound);
    }

    [Fact]
    public void The_first_comes_ten_minutes_after_the_start_at_the_least_at_a_time_that_varies()
    {
        var firsts = Enumerable.Range(0, 2000).Select(i => HalloweenSounds.Start(Noon, new Random(i)).NextAt - Noon).ToList();
        Assert.All(firsts, f => Assert.InRange(f, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(45)));
        Assert.True(firsts.Max() - firsts.Min() > TimeSpan.FromMinutes(30), "the first isn't to be tied to opening the app");
    }

    [Fact]
    public void The_next_comes_a_random_twenty_to_forty_five_minutes_after_the_last()
    {
        var gaps = Enumerable.Range(0, 2000).Select(i => HalloweenSounds.Look(DueAt(Noon), [Wind], Noon, RaidPhase.Menu, new Random(i)).State.NextAt - Noon).ToList();
        Assert.All(gaps, g => Assert.InRange(g, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(45)));
        Assert.True(gaps.Max() - gaps.Min() > TimeSpan.FromMinutes(20));
    }

    [Fact]
    public void No_sound_comes_twice_in_a_row()
    {
        for (var seed = 0; seed < 200; seed++)
            Assert.Equal(Moan, HalloweenSounds.Look(DueAt(Noon, last: Wind.File), [Wind, Moan], Noon, RaidPhase.Menu, new Random(seed)).Sound);
    }

    [Fact]
    public void A_list_of_one_plays_it_once_a_run()
    {
        var random = new Random(1);
        var (state, first) = HalloweenSounds.Look(DueAt(Noon), [Wind], Noon, RaidPhase.Menu, random);
        Assert.Equal(Wind, first);
        Assert.Null(HalloweenSounds.Look(state with { NextAt = Noon, LookedAt = Noon }, [Wind], Noon, RaidPhase.Menu, random).Sound);
    }

    [Fact]
    public void Every_sound_of_the_list_gets_its_turn()
    {
        var picked = Enumerable.Range(0, 200).Select(seed => HalloweenSounds.Look(DueAt(Noon), [Wind, Moan, Steps], Noon, RaidPhase.Menu, new Random(seed)).Sound).ToHashSet();
        Assert.Equal(3, picked.Count);
    }

    [Fact]
    public void One_that_sounds_like_the_games_own_events_never_plays_in_a_raid()
    {
        Assert.Null(Pick([Steps], RaidPhase.InRaid));
        for (var seed = 0; seed < 200; seed++)
            Assert.Equal(Wind, HalloweenSounds.Look(DueAt(Noon), [Steps, Wind], Noon, RaidPhase.InRaid, new Random(seed)).Sound);
        // Outside one it plays: while a raid loads no event of the game's is to be taken for it.
        Assert.Equal(Steps, Pick([Steps], RaidPhase.Menu));
        Assert.Equal(Steps, Pick([Steps], RaidPhase.Loading));
    }

    [Fact]
    public void A_raid_has_one_at_most_and_the_next_waits_until_it_ends()
    {
        var random = new Random(1);
        var (state, first) = HalloweenSounds.Look(DueAt(Noon), [Wind, Moan], Noon, RaidPhase.InRaid, random);
        Assert.NotNull(first);
        Assert.True(state.PlayedThisRaid);

        // Due again long into the raid: nothing, look after look.
        var later = state.NextAt + TimeSpan.FromMinutes(1);
        var (waiting, second) = HalloweenSounds.Look(state with { LookedAt = later }, [Wind, Moan], later, RaidPhase.InRaid, random);
        Assert.Null(second);
        Assert.True(waiting.PlayedThisRaid);
        Assert.Equal(state.NextAt, waiting.NextAt);

        // The raid over, it comes at the next look.
        var (after, third) = HalloweenSounds.Look(waiting, [Wind, Moan], later, RaidPhase.Menu, random);
        Assert.NotNull(third);
        Assert.NotEqual(first, third);
        Assert.False(after.PlayedThisRaid);
    }

    [Fact]
    public void A_transits_loading_is_still_the_same_raid()
    {
        var (state, sound) = HalloweenSounds.Look(DueAt(Noon, playedThisRaid: true), [Wind], Noon, RaidPhase.Loading, new Random(1));
        Assert.Null(sound);
        Assert.True(state.PlayedThisRaid);
    }

    [Fact]
    public void One_played_while_a_raid_loads_isnt_the_raids_one()
    {
        var (state, sound) = HalloweenSounds.Look(DueAt(Noon), [Wind], Noon, RaidPhase.Loading, new Random(1));
        Assert.NotNull(sound);
        Assert.False(state.PlayedThisRaid);
    }

    [Fact]
    public void Back_from_sleep_a_new_gap_is_drawn_so_no_sound_is_tied_to_the_wake_up()
    {
        var woke = Noon + TimeSpan.FromHours(8);
        var (state, sound) = HalloweenSounds.Look(new HalloweenSoundState(Noon, Noon), [Wind], woke, RaidPhase.Menu, new Random(1));
        Assert.Null(sound);
        Assert.InRange(state.NextAt - woke, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(45));

        // A look that comes a little late is no sleep.
        var late = Noon + TimeSpan.FromSeconds(90);
        Assert.NotNull(HalloweenSounds.Look(new HalloweenSoundState(Noon, Noon), [Wind], late, RaidPhase.Menu, new Random(1)).Sound);
    }

    [Theory]
    [InlineData("--snapshot", "folder", "--halloween")]
    [InlineData("--fake-game", "folder", "--demo")]
    [InlineData("--demo", "quest", "--halloween")]
    [InlineData("--fake-game", "folder", "--halloween")]
    public void A_run_for_pictures_or_with_a_fake_game_plays_nothing_by_itself_halloween_or_not(params string[] commandLine) =>
        Assert.False(HalloweenSounds.RunPlays(commandLine));

    [Theory]
    [InlineData("Shturmap.exe")]
    [InlineData("Shturmap.exe", "--halloween")]
    public void A_players_run_plays(params string[] commandLine) => Assert.True(HalloweenSounds.RunPlays(commandLine));

    // ---- how it is built: nothing of it speaks up ----

    // Owner, 2026-10-31: no setting, the way out is Windows' volume mixer; What's New keeps quiet; nothing on screen when
    // one plays, no focus taken, and nothing for the study log or the reports.
    [Fact]
    public void The_sounds_show_nothing_ask_nothing_and_tell_nobody()
    {
        var app = Path.Combine(SafetyTests.RepositoryRoot(), "src", "Shturmap.App");
        string[] silent = ["Study.", "ShowNotice", "ShowCue", "ViewModel", "Activate(", "Visibility", "GetSetting", "SetSetting", "Reporter", "AppLog.Info"];
        var violations = new[] { "MainWindow.HalloweenSounds.cs", "HalloweenSoundPlayer.cs" }
            .SelectMany(file => File.ReadLines(Path.Combine(app, file))
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(line => silent.Where(token => line.Contains(token, StringComparison.Ordinal)).Select(token => $"{file} uses {token}")))
            .ToList();
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    // ---- what ships: the promise that nothing jumps (owner, 2026-10-31: "not be jump-scary") ----

    private static string SoundsFolder => Path.Combine(SafetyTests.RepositoryRoot(), "src", "Shturmap.App", "Assets", "Sounds");

    // Every file in Assets\Sounds\ against the promise, whatever folder or extension it came in as. THIRD-PARTY-NOTICES.md
    // must name each file, so that a sound can't ship without its source and licence line (docs/DESIGN.md §3): that line
    // is what makes it ours to pass on. An empty folder, or none, passes: the list starts empty.
    [Fact]
    public void Every_shipped_sound_has_its_entry_and_its_notice_and_nothing_in_it_jumps()
    {
        var folder = SoundsFolder;
        var files = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f)).ToList()
            : [];
        var notices = File.ReadAllText(Path.Combine(SafetyTests.RepositoryRoot(), "THIRD-PARTY-NOTICES.md"));
        var problems = SoundFiles.ListProblems(HalloweenSounds.All, files, notices);
        foreach (var file in files)
        {
            var shortCall = HalloweenSounds.All.FirstOrDefault(s => s.File.Equals(file, StringComparison.OrdinalIgnoreCase))?.ShortCall ?? false;
            problems.AddRange(SoundFiles.Problems(File.ReadAllBytes(Path.Combine(folder, file)), shortCall).Select(p => $"{file}: {p}"));
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_list_check_passes_when_there_is_nothing()
    {
        Assert.Empty(SoundFiles.ListProblems([], [], ""));
    }

    [Fact]
    public void The_list_check_passes_when_list_files_and_notices_agree()
    {
        Assert.Empty(SoundFiles.ListProblems([Wind, Moan], ["wind.wav", "MOAN.wav"], "| wind.wav, moan.wav | CC0 | Someone |"));
    }

    [Fact]
    public void The_list_check_finds_an_entry_without_a_file() =>
        Assert.Contains(SoundFiles.ListProblems([Wind], [], "wind.wav"), p => p.Contains("wind.wav") && p.Contains("no file"));

    [Fact]
    public void The_list_check_finds_a_file_without_an_entry() =>
        Assert.Contains(SoundFiles.ListProblems([], ["wind.wav"], "wind.wav"), p => p.Contains("wind.wav") && p.Contains("no entry"));

    [Fact]
    public void The_list_check_finds_a_file_the_notices_dont_name() =>
        Assert.Contains(SoundFiles.ListProblems([Wind], ["wind.wav"], "something else"), p => p.Contains("wind.wav") && p.Contains("THIRD-PARTY-NOTICES"));

    // ---- the file check itself, on made-up WAVs ----

    private const int Rate = 44100;

    // Rises evenly to the peak with that attack, then fades back to silence over half a second.
    private static short[] Rising(double attackMs, short peak = 6000)
    {
        // An even rise starts (-40 dB, 0.01 of the peak) and reaches -6 dB (0.5012 of it) that far along.
        var rise = (int)(attackMs / (0.5012 - 0.01) * Rate / 1000);
        var fade = Rate / 2;
        var samples = new short[rise + fade];
        for (var i = 0; i < rise; i++)
            samples[i] = (short)(peak * (i + 1) / (double)rise);
        for (var i = 0; i < fade; i++)
            samples[rise + i] = (short)(peak * (fade - 1 - i) / (double)(fade - 1));
        return samples;
    }

    private static byte[] Wav(short[] samples, short channels = 1, short format = 1, short bits = 16, int rate = Rate, byte[]? extraChunk = null)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        var bytes = samples.Length * (bits / 8);
        var extra = extraChunk is null ? 0 : 8 + extraChunk.Length + extraChunk.Length % 2;
        w.Write("RIFF"u8);
        w.Write(36 + extra + bytes);
        w.Write("WAVE"u8);
        if (extraChunk is not null)
        {
            w.Write("LIST"u8);
            w.Write(extraChunk.Length);
            w.Write(extraChunk);
            if (extraChunk.Length % 2 == 1)
                w.Write((byte)0);
        }
        w.Write("fmt "u8);
        w.Write(16);
        w.Write(format);
        w.Write(channels);
        w.Write(rate);
        w.Write(rate * channels * bits / 8);
        w.Write((short)(channels * bits / 8));
        w.Write(bits);
        w.Write("data"u8);
        w.Write(bytes);
        foreach (var s in samples)
        {
            if (bits == 16)
                w.Write(s);
            else
                for (var b = 0; b < bits / 8; b++)
                    w.Write((byte)(s >> (8 * b)));
        }
        w.Flush();
        return stream.ToArray();
    }

    private static void Fails(byte[] wav, string word, bool shortCall = false)
    {
        var problems = SoundFiles.Problems(wav, shortCall);
        Assert.True(problems.Exists(p => p.Contains(word, StringComparison.Ordinal)), $"expected \"{word}\" in: {string.Join("; ", problems)}");
    }

    [Fact]
    public void A_quiet_slow_sound_that_ends_in_silence_passes() => Assert.Empty(SoundFiles.Problems(Wav(Rising(400)), shortCall: false));

    [Fact]
    public void Chunks_before_the_format_and_stereo_are_read_as_they_are()
    {
        Assert.Empty(SoundFiles.Problems(Wav(Rising(400), extraChunk: Encoding.ASCII.GetBytes("odd")), shortCall: false));
        // Two channels, the second half as loud: the attack is counted in frames, not in samples.
        var mono = Rising(400);
        var stereo = mono.SelectMany(s => new[] { s, (short)(s / 2) }).ToArray();
        Assert.Empty(SoundFiles.Problems(Wav(stereo, channels: 2), shortCall: false));
    }

    [Fact]
    public void Eight_bit_fails() => Fails(Wav(Rising(400), bits: 8), "16-bit");

    [Fact]
    public void Twenty_four_bit_fails() => Fails(Wav(Rising(400), bits: 24), "16-bit");

    [Fact]
    public void Not_pcm_fails() => Fails(Wav(Rising(400), format: 3), "PCM");

    [Fact]
    public void Not_a_wav_fails() => Fails(Encoding.ASCII.GetBytes("this is not a wav file at all"), "RIFF");

    [Fact]
    public void A_file_cut_short_fails()
    {
        var wav = Wav(Rising(400));
        Fails(wav[..(wav.Length / 2)], "past the file's end");
    }

    [Fact]
    public void A_file_without_sound_data_fails() => Fails(Wav([]), "no sound");

    [Fact]
    public void A_file_of_pure_silence_fails() => Fails(Wav(new short[Rate]), "no sound");

    [Fact]
    public void A_peak_of_minus_fourteen_dbfs_passes_and_a_step_above_it_fails()
    {
        // -14 dBFS of 32768 is 6538.
        Assert.Empty(SoundFiles.Problems(Wav(Rising(400, peak: 6538)), shortCall: false));
        Fails(Wav(Rising(400, peak: 6540)), "dBFS");
    }

    [Fact]
    public void A_negative_peak_counts_as_much_as_a_positive_one()
    {
        var samples = Rising(400).Select(s => (short)-s).ToArray();
        Assert.Empty(SoundFiles.Problems(Wav(samples), shortCall: false));
        Fails(Wav(Rising(400, peak: 12000).Select(s => (short)-s).ToArray()), "dBFS");
    }

    [Fact]
    public void An_attack_under_300_ms_fails_and_one_of_300_passes()
    {
        Fails(Wav(Rising(299)), "attack");
        Assert.Empty(SoundFiles.Problems(Wav(Rising(301)), shortCall: false));
    }

    [Fact]
    public void A_short_call_may_rise_in_80_ms_but_no_quicker()
    {
        Assert.Empty(SoundFiles.Problems(Wav(Rising(81)), shortCall: true));
        Fails(Wav(Rising(79)), "attack", shortCall: true);
        Fails(Wav(Rising(81)), "attack");
    }

    [Fact]
    public void A_sudden_start_fails_though_it_comes_after_a_silent_lead_in()
    {
        // Measured from the file's first sample this reaches its peak after a second, and the jump would pass for a slow rise.
        var lead = new short[Rate];
        var fade = Rate / 2;
        var tail = Enumerable.Range(0, fade).Select(i => (short)(6000 * (fade - 1 - i) / (fade - 1))).ToArray();
        Fails(Wav([.. lead, .. tail]), "attack");
    }

    [Fact]
    public void A_sound_that_doesnt_end_in_silence_fails()
    {
        var samples = Rising(400);
        samples[^1] = 40;
        Fails(Wav(samples), "last sample");
    }

    [Fact]
    public void In_stereo_the_last_sample_is_silent_on_both_channels()
    {
        var stereo = Rising(400).SelectMany(s => new[] { s, s }).ToArray();
        stereo[^1] = 40;
        Fails(Wav(stereo, channels: 2), "last sample");
    }
}

/// <summary>
/// The promise that nothing jumps, as numbers (owner, 2026-10-31: "not be jump-scary"; docs/DESIGN.md, "Halloween"): each
/// WAV in Assets\Sounds\ is 16-bit PCM, peaks at -14 dBFS at most, takes 300 ms (a short call 80 ms) to reach -6 dB of its
/// own peak, and ends on a silent sample.
/// </summary>
internal static class SoundFiles
{
    public const double PeakDbfs = -14;
    public const double AttackMs = 300;
    public const double ShortCallAttackMs = 80;

    // The attack is counted from where the sound starts, the first sample above this much under its own peak, not from the
    // file's first sample: a second of silence ahead of a sudden scream would pass for a slow rise.
    private const double StartsDb = -40;
    private const double ReachesDb = -6;

    /// <summary>What ties the list, the folder and the notices together.</summary>
    public static List<string> ListProblems(IReadOnlyList<HalloweenSound> sounds, IReadOnlyList<string> files, string notices)
    {
        var problems = new List<string>();
        foreach (var sound in sounds)
        {
            if (!files.Contains(sound.File, StringComparer.OrdinalIgnoreCase))
                problems.Add($"{sound.File} is in the list, but there is no file of that name in Assets\\Sounds\\");
        }
        foreach (var file in files)
        {
            if (!sounds.Any(s => s.File.Equals(file, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"{file} is in Assets\\Sounds\\, but has no entry in Rules.HalloweenSounds.All");
            if (!notices.Contains(file, StringComparison.OrdinalIgnoreCase))
                problems.Add($"{file} ships, but THIRD-PARTY-NOTICES.md doesn't name it with its source and licence");
        }
        return problems;
    }

    /// <summary>What is wrong with a file; empty when it keeps the promise.</summary>
    public static List<string> Problems(byte[] wav, bool shortCall)
    {
        if (wav.Length < 12 || Tag(wav, 0) != "RIFF" || Tag(wav, 8) != "WAVE")
            return ["not a RIFF WAVE file"];

        (int Format, int Channels, int Rate, int Bits)? format = null;
        (int Start, int Length)? data = null;
        for (var at = 12; at + 8 <= wav.Length;)
        {
            var tag = Tag(wav, at);
            var length = (long)BitConverter.ToUInt32(wav, at + 4);
            if (at + 8 + length > wav.Length)
                return [$"its {tag.Trim()} chunk runs past the file's end"];
            if (tag == "fmt " && length >= 16)
                format = (BitConverter.ToInt16(wav, at + 8), BitConverter.ToInt16(wav, at + 10), BitConverter.ToInt32(wav, at + 12), BitConverter.ToInt16(wav, at + 22));
            else if (tag == "data")
                data = (at + 8, (int)length);
            at += 8 + (int)length + (int)(length & 1);
        }
        if (format is not { } f)
            return ["it has no format chunk"];
        if (f.Format != 1)
            return [$"not PCM (format {f.Format}), which 16-bit PCM is"];
        if (f.Bits != 16)
            return [$"{f.Bits}-bit, not 16-bit PCM"];
        if (f.Channels < 1 || f.Rate < 1)
            return [$"a format that says {f.Channels} channels at {f.Rate} Hz"];
        if (data is not { } d || d.Length < 2)
            return ["no sound in it"];

        var samples = new short[d.Length / 2];
        Buffer.BlockCopy(wav, d.Start, samples, 0, samples.Length * 2);
        var peak = samples.Max(s => Math.Abs((int)s));
        if (peak == 0)
            return ["no sound in it: every sample is silent"];

        var problems = new List<string>();
        var dbfs = 20 * Math.Log10(peak / 32768.0);
        if (dbfs > PeakDbfs)
            problems.Add($"peak {dbfs:0.0} dBFS, above {PeakDbfs} dBFS");

        var starts = peak * Math.Pow(10, StartsDb / 20);
        var reaches = peak * Math.Pow(10, ReachesDb / 20);
        var start = Array.FindIndex(samples, s => Math.Abs((int)s) >= starts) / f.Channels;
        var reached = Array.FindIndex(samples, s => Math.Abs((int)s) >= reaches) / f.Channels;
        var attack = (reached - start) * 1000.0 / f.Rate;
        var wanted = shortCall ? ShortCallAttackMs : AttackMs;
        if (attack < wanted)
            problems.Add($"attack {attack:0} ms to -6 dB of its own peak, under {wanted} ms");

        if (samples.TakeLast(f.Channels).Any(s => s != 0))
            problems.Add("its last sample isn't silent");
        return problems;
    }

    private static string Tag(byte[] wav, int at) => Encoding.ASCII.GetString(wav, at, 4);
}
