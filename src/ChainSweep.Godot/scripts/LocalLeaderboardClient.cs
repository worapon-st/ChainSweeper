using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using ChainSweep.Core.Replay;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The local, file-backed leaderboard (M8: there is no server): <c>user://leaderboard.json</c>, a JSON list of accepted
/// <see cref="FieldSubmission"/>s, best score first, at most <c>leaderboard.maxEntries</c>. Each submission is
/// re-simulated by Core's <see cref="ReplayValidator"/> first; a rejected one is never written. Written through a temp
/// file and a rename like <see cref="SaveStore"/>; an unreadable file is moved aside to <c>.bad</c>.
/// </summary>
public sealed class LocalLeaderboardClient : ILeaderboardClient
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path;
    private readonly ReplayValidator _validator;
    private readonly int _maxEntries;
    private List<FieldSubmission>? _entries;

    public LocalLeaderboardClient(string path, ReplayValidator validator, int maxEntries)
    {
        _path = path;
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _maxEntries = maxEntries;
    }

    /// <summary>Entries on disk (smoke test).</summary>
    public int Count => Load().Count;

    public Task<LeaderboardSubmitResult> SubmitAsync(FieldSubmission entry)
    {
        var v = _validator.Validate(entry);
        if (!v.IsAccepted) return Task.FromResult(new LeaderboardSubmitResult(v.Verdict, v.Reason, 0));
        var list = Load();
        // The same replay twice (a re-submit) counts once.
        for (int i = 0; i < list.Count; i++)
            if (list[i].Replay == entry.Replay && list[i].Seed == entry.Seed)
                return Task.FromResult(new LeaderboardSubmitResult(v.Verdict, "Already on the leaderboard.", i + 1));
        double key = ScoreKey(entry.Score);
        int at = 0;
        while (at < list.Count && ScoreKey(list[at].Score) >= key) at++;
        list.Insert(at, entry);
        if (list.Count > _maxEntries) list.RemoveRange(_maxEntries, list.Count - _maxEntries);
        Write(list);
        return Task.FromResult(new LeaderboardSubmitResult(v.Verdict, v.Reason, at < _maxEntries ? at + 1 : 0));
    }

    public Task<IReadOnlyList<FieldSubmission>> TopAsync(int count)
    {
        var list = Load();
        return Task.FromResult<IReadOnlyList<FieldSubmission>>(list.GetRange(0, Math.Min(count, list.Count)));
    }

    /// <summary>Exact scores are strings ("123456" or "1.5e42"); this orders them.</summary>
    private static double ScoreKey(string score) =>
        double.TryParse(score, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    public void Delete()
    {
        _entries = null;
        if (FileAccess.FileExists(_path)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(_path));
    }

    private List<FieldSubmission> Load()
    {
        if (_entries is not null) return _entries;
        _entries = new List<FieldSubmission>();
        if (!FileAccess.FileExists(_path)) return _entries;
        try
        {
            _entries = JsonSerializer.Deserialize<List<FieldSubmission>>(FileAccess.GetFileAsString(_path), Json) ?? new List<FieldSubmission>();
        }
        catch (JsonException e)
        {
            GD.PushWarning("Unreadable leaderboard moved to " + _path + ".bad: " + e.Message);
            string bad = ProjectSettings.GlobalizePath(_path + ".bad");
            if (FileAccess.FileExists(_path + ".bad")) DirAccess.RemoveAbsolute(bad);
            DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(_path), bad);
        }
        return _entries;
    }

    private void Write(List<FieldSubmission> list)
    {
        string tmpPath = _path + ".tmp";
        using (var f = FileAccess.Open(tmpPath, FileAccess.ModeFlags.Write))
        {
            if (f is null)
            {
                GD.PushError("Leaderboard save failed: " + FileAccess.GetOpenError());
                return;
            }
            f.StoreString(JsonSerializer.Serialize(list, Json));
        }
        string tmp = ProjectSettings.GlobalizePath(tmpPath), final = ProjectSettings.GlobalizePath(_path);
        if (FileAccess.FileExists(_path)) DirAccess.RemoveAbsolute(final);
        var err = DirAccess.RenameAbsolute(tmp, final);
        if (err != Error.Ok) GD.PushError("Leaderboard rename failed: " + err);
    }
}
