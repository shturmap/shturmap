using System.Text;
using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.Core.Tests;

public class HalloweenSoundsTests
{
    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly HalloweenSound Wind = new("wind.wav");
    private static readonly HalloweenSound Moan = new("moan.wav");
    private static readonly HalloweenSound Call = new("call.wav", ShortCall: true);

    private static RaidState Menu => new();
    private static RaidState Loading => new() { Phase = RaidPhase.Loading };
    private static RaidState RaidFrom(DateTime started) => new() { Phase = RaidPhase.InRaid, RaidStartedAt = started };

    private static TimeSpan Minutes(double minutes) => TimeSpan.FromMinutes(minutes);

    // Well into a raid that began at noon, a sound owed and the raid's moment passed, looked at a moment ago.
    private static readonly DateTime Later = Noon + Minutes(15);

    private static HalloweenSoundState Owed(bool playedThisRaid = false, string? last = null) => new(Later, Later, playedThisRaid, last, Noon, Later);

    private static HalloweenSound? Pick(IReadOnlyList<HalloweenSound> sounds, RaidState? raid = null, bool playedThisRaid = false, string? last = null, int seed = 1) =>
        HalloweenSounds.Look(Owed(playedThisRaid, last), sounds, Later, raid ?? RaidFrom(Noon), Later, new Random(seed)).Sound;

    // A session on made-up times: a look every 30 s through its parts, the logs last written as each part began. What
    // played: when, in which part, and how far into it.
    private static List<(DateTime At, int Part, TimeSpan Into)> Play(int seed, params (RaidPhase Phase, double Minutes)[] parts)
    {
        var random = new Random(seed);
        var now = Noon;
        var state = HalloweenSounds.Start(now, random);
        var played = new List<(DateTime, int, TimeSpan)>();
        for (var part = 0; part < parts.Length; part++)
        {
            var from = now;
            var raid = parts[part].Phase switch { RaidPhase.InRaid => RaidFrom(from), RaidPhase.Loading => Loading, _ => Menu };
            for (; now < from + Minutes(parts[part].Minutes); now += HalloweenSounds.LookEvery)
            {
                (state, var sound) = HalloweenSounds.Look(state, [Wind, Moan, Call], now, raid, from, random);
                if (sound is not null)
                    played.Add((now, part, now - from));
            }
        }
        return played;
    }

    private static readonly (RaidPhase, double)[] AnEvening =
    [
        (RaidPhase.Menu, 12), (RaidPhase.Loading, 2), (RaidPhase.InRaid, 40), (RaidPhase.Menu, 5), (RaidPhase.Loading, 2), (RaidPhase.InRaid, 35),
        (RaidPhase.Menu, 3), (RaidPhase.Loading, 2), (RaidPhase.InRaid, 45), (RaidPhase.Menu, 8), (RaidPhase.Loading, 2), (RaidPhase.InRaid, 20),
    ];

    [Fact]
    public void With_an_empty_list_nothing_is_ever_due() => Assert.Null(Pick([]));

    [Fact]
    public void A_sound_that_is_due_plays_in_a_raid() => Assert.Equal(Wind, Pick([Wind]));

    [Fact]
    public void Never_in_the_menus_and_never_while_a_raid_loads()
    {
        Assert.Null(Pick([Wind], Menu));
        Assert.Null(Pick([Wind], Loading));
        for (var seed = 0; seed < 200; seed++)
            Assert.All(Play(seed, AnEvening), p => Assert.Equal(RaidPhase.InRaid, AnEvening[p.Part].Item1));
    }

    [Fact]
    public void Nothing_is_due_before_its_time()
    {
        var state = Owed() with { NextAt = Later + TimeSpan.FromSeconds(1) };
        Assert.Null(HalloweenSounds.Look(state, [Wind], Later, RaidFrom(Noon), Later, new Random(1)).Sound);
    }

    [Fact]
    public void The_first_comes_ten_minutes_after_the_start_at_the_least_at_a_time_that_varies()
    {
        var firsts = Enumerable.Range(0, 2000).Select(i => HalloweenSounds.Start(Noon, new Random(i)).NextAt - Noon).ToList();
        Assert.All(firsts, f => Assert.InRange(f, Minutes(10), Minutes(45)));
        Assert.True(firsts.Max() - firsts.Min() > Minutes(30), "the first isn't to be tied to opening the app");
    }

    [Fact]
    public void The_next_comes_a_random_twenty_to_forty_five_minutes_after_the_last()
    {
        var gaps = Enumerable.Range(0, 2000).Select(i => HalloweenSounds.Look(Owed(), [Wind], Later, RaidFrom(Noon), Later, new Random(i)).State.NextAt - Later).ToList();
        Assert.All(gaps, g => Assert.InRange(g, Minutes(20), Minutes(45)));
        Assert.True(gaps.Max() - gaps.Min() > Minutes(20));
    }

    [Fact]
    public void Across_a_session_of_raids_never_near_the_start_one_per_raid_and_twenty_minutes_apart()
    {
        var all = 0;
        for (var seed = 0; seed < 300; seed++)
        {
            var played = Play(seed, AnEvening);
            all += played.Count;
            Assert.All(played, p => Assert.True(p.Into >= Minutes(2), $"{p.Into} into the raid"));
            Assert.Equal(played.Count, played.Select(p => p.Part).Distinct().Count());
            foreach (var (first, second) in played.Zip(played.Skip(1)))
                Assert.True(second.At - first.At >= Minutes(20), $"{second.At - first.At} apart");
        }
        Assert.True(all > 300, "the session has to play for this to say anything");
    }

    [Fact]
    public void One_owed_since_the_menus_doesnt_come_as_the_raid_starts_but_at_a_random_moment_of_it()
    {
        var firsts = new List<TimeSpan>();
        for (var seed = 0; seed < 500; seed++)
        {
            // The menus take long enough for one to fall due whatever was drawn at the start.
            var played = Play(seed, (RaidPhase.Menu, 50), (RaidPhase.InRaid, 20));
            firsts.Add(Assert.Single(played).Into);
        }
        Assert.All(firsts, f => Assert.InRange(f, Minutes(2), Minutes(12.5)));
        Assert.True(firsts.Max() - firsts.Min() > Minutes(8), "players would learn a fixed moment");
    }

    [Fact]
    public void The_earliest_moment_is_the_later_of_the_raids_and_the_gaps()
    {
        // The gap has half an hour to run: past the raid's own moment, it decides.
        var random = new Random(1);
        var state = new HalloweenSoundState(Noon + Minutes(30), Noon);
        for (var now = Noon; now < Noon + Minutes(30); now += HalloweenSounds.LookEvery)
        {
            (state, var early) = HalloweenSounds.Look(state, [Wind], now, RaidFrom(Noon), Noon, random);
            Assert.Null(early);
        }
        Assert.Equal(Wind, HalloweenSounds.Look(state, [Wind], Noon + Minutes(30), RaidFrom(Noon), Noon, random).Sound);
    }

    [Fact]
    public void A_short_raid_may_simply_get_none_and_the_next_doesnt_pay_for_it_at_its_start()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var played = Play(seed, (RaidPhase.Menu, 50), (RaidPhase.InRaid, 1.5), (RaidPhase.Menu, 1), (RaidPhase.Loading, 1), (RaidPhase.InRaid, 20));
            var one = Assert.Single(played);
            Assert.Equal(4, one.Part);
            Assert.True(one.Into >= Minutes(2));
        }
    }

    [Fact]
    public void A_raid_has_one_at_most_and_the_next_waits_for_the_next_raid()
    {
        var random = new Random(1);
        var (state, first) = HalloweenSounds.Look(Owed(), [Wind, Moan], Later, RaidFrom(Noon), Later, random);
        Assert.NotNull(first);
        Assert.True(state.PlayedThisRaid);

        // Due again long into the raid: nothing.
        var again = state.NextAt + Minutes(1);
        var (waiting, second) = HalloweenSounds.Look(state with { LookedAt = again }, [Wind, Moan], again, RaidFrom(Noon), again, random);
        Assert.Null(second);
        Assert.True(waiting.PlayedThisRaid);

        // Not in the menus either; those end the raid, and the next one has its own.
        (waiting, second) = HalloweenSounds.Look(waiting, [Wind, Moan], again, Menu, again, random);
        Assert.Null(second);
        Assert.False(waiting.PlayedThisRaid);
    }

    // ---- a transit: the same raid (its one stays its one), and nothing comes on arrival ----

    [Fact]
    public void A_transit_is_the_same_raid_so_its_one_stays_its_one()
    {
        var random = new Random(1);
        var (state, first) = HalloweenSounds.Look(Owed(), [Wind, Moan], Later, RaidFrom(Noon), Later, random);
        Assert.NotNull(first);

        var there = state.NextAt + Minutes(5);
        (state, var loading) = HalloweenSounds.Look(state with { LookedAt = there }, [Wind, Moan], there, Loading, there, random);
        Assert.Null(loading);
        Assert.True(state.PlayedThisRaid);

        // On the other map, long past its moment and its gap: still nothing.
        for (var now = there + HalloweenSounds.LookEvery; now < there + Minutes(40); now += HalloweenSounds.LookEvery)
        {
            (state, var sound) = HalloweenSounds.Look(state, [Wind, Moan], now, RaidFrom(there), now, random);
            Assert.Null(sound);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nothing_comes_on_a_transits_arrival_though_a_look_may_miss_its_loading(bool lookSawTheLoading)
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            // No sound yet in this raid, and one owed: its moment passes during the transit.
            var state = new HalloweenSoundState(Noon, Noon, ArrivalOf: Noon, EarliestHere: Later);
            var there = Later - HalloweenSounds.LookEvery;
            if (lookSawTheLoading)
                (state, _) = HalloweenSounds.Look(state with { LookedAt = there }, [Wind], there, Loading, there, random);
            var arrived = Later;
            state = state with { LookedAt = arrived };
            var heard = new List<TimeSpan>();
            for (var now = arrived; now < arrived + Minutes(15); now += HalloweenSounds.LookEvery)
            {
                (state, var sound) = HalloweenSounds.Look(state, [Wind], now, RaidFrom(arrived), arrived, random);
                if (sound is not null)
                    heard.Add(now - arrived);
            }
            Assert.InRange(Assert.Single(heard), Minutes(2), Minutes(12.5));
        }
    }

    // ---- no sound twice ----

    [Fact]
    public void No_sound_comes_twice_in_a_row()
    {
        for (var seed = 0; seed < 200; seed++)
            Assert.Equal(Moan, Pick([Wind, Moan], last: Wind.File, seed: seed));
    }

    [Fact]
    public void A_list_of_one_plays_it_once_a_run() => Assert.Null(Pick([Wind], last: Wind.File));

    [Fact]
    public void Every_sound_of_the_list_gets_its_turn()
    {
        var picked = Enumerable.Range(0, 200).Select(seed => Pick([Wind, Moan, Call], seed: seed)).ToHashSet();
        Assert.Equal(3, picked.Count);
    }

    // ---- quiet once the game has gone quiet ----

    [Fact]
    public void The_logs_silent_for_fifty_five_minutes_nothing_is_due()
    {
        HalloweenSound? WithLogsWritten(TimeSpan ago) => HalloweenSounds.Look(Owed(), [Wind], Later, RaidFrom(Noon), Later - ago, new Random(1)).Sound;
        Assert.Equal(Wind, WithLogsWritten(Minutes(54.9)));
        Assert.Null(WithLogsWritten(Minutes(55)));
        Assert.Null(WithLogsWritten(Minutes(600)));
    }

    [Fact]
    public void With_no_line_since_the_start_the_game_counts_as_quiet() =>
        Assert.Null(HalloweenSounds.Look(Owed(), [Wind], Later, RaidFrom(Noon), null, new Random(1)).Sound);

    [Fact]
    public void A_full_raid_on_the_longest_map_isnt_cut_short_though_its_logs_are_silent_throughout()
    {
        // The logs hardly write in a raid, and the data's longest raid is 50 minutes: one falling due at its very end still comes.
        var end = Noon + Minutes(50);
        var state = new HalloweenSoundState(end, end, ArrivalOf: Noon, EarliestHere: Noon + Minutes(5));
        Assert.Equal(Wind, HalloweenSounds.Look(state, [Wind], end, RaidFrom(Noon), Noon, new Random(1)).Sound);
    }

    [Fact]
    public void A_game_that_crashed_in_a_raid_leaves_the_phase_stuck_and_gets_one_sound_at_most_and_none_past_the_silence()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var state = new HalloweenSoundState(Noon + Minutes(seed % 90), Noon);
            var heard = new List<TimeSpan>();
            for (var now = Noon; now < Noon + Minutes(180); now += HalloweenSounds.LookEvery)
            {
                (state, var sound) = HalloweenSounds.Look(state, [Wind, Moan], now, RaidFrom(Noon), Noon, random);
                if (sound is not null)
                    heard.Add(now - Noon);
            }
            Assert.True(heard.Count <= 1, $"{heard.Count} sounds");
            Assert.All(heard, h => Assert.True(h < Minutes(55)));
        }
    }

    // ---- the PC slept; which runs play ----

    [Fact]
    public void Back_from_sleep_a_new_gap_is_drawn_so_no_sound_is_tied_to_the_wake_up()
    {
        var woke = Later + TimeSpan.FromHours(8);
        var (state, sound) = HalloweenSounds.Look(Owed(), [Wind], woke, RaidFrom(Noon), woke, new Random(1));
        Assert.Null(sound);
        Assert.InRange(state.NextAt - woke, Minutes(20), Minutes(45));

        // A look that comes a little late is no sleep.
        var late = Later + TimeSpan.FromSeconds(90);
        Assert.NotNull(HalloweenSounds.Look(Owed(), [Wind], late, RaidFrom(Noon), late, new Random(1)).Sound);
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

    // ---- what ships: the promise that nothing jumps (owner, 2026-10-31: "spooky but not a jump scare") ----

    private static string SoundsFolder => Path.Combine(SafetyTests.RepositoryRoot(), "src", "Shturmap.App", "Assets", "Sounds");

    // Every file in Assets\Sounds\ against the promise, whatever folder or extension it came in as. THIRD-PARTY-NOTICES.md
    // must name each file, so that a sound can't ship without its source and licence line (docs/DESIGN.md §3): that line
    // is what makes it ours to pass on. An empty folder, or none, passes.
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
    private static short[] Rising(double attackMs, short peak = 5000)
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
    public void A_peak_of_minus_sixteen_dbfs_passes_and_a_step_above_it_fails()
    {
        // Owner, 2026-10-31: "do not make them too loud". -16 dBFS of 32768 is 5193.
        Assert.Empty(SoundFiles.Problems(Wav(Rising(400, peak: 5193)), shortCall: false));
        Fails(Wav(Rising(400, peak: 5195)), "dBFS");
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
        var tail = Enumerable.Range(0, fade).Select(i => (short)(5000 * (fade - 1 - i) / (fade - 1))).ToArray();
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
/// The promise that nothing jumps, as numbers (owner, 2026-10-31: "do not make them too loud, they should be spooky but not
/// a jump scare"; docs/DESIGN.md, "Halloween"): each WAV in Assets\Sounds\ is 16-bit PCM, peaks at -16 dBFS at most, takes
/// 300 ms (a short call 80 ms) to reach -6 dB of its own peak, and ends on a silent sample.
/// </summary>
internal static class SoundFiles
{
    public const double PeakDbfs = -16;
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
