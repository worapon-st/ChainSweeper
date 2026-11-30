using System;
using ChainSweep.Core.Meta;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The meta profile file (M7): <c>user://profile.json</c>, the JSON from <see cref="ProfileCodec"/>. Core owns the
/// format; this only stores the text, through a temp file and a rename like <see cref="SaveStore"/>, so a crash
/// mid-write keeps the old profile.
/// </summary>
public static class ProfileStore
{
    /// <summary>The smoke test points this at its own file so it never touches the player's profile.</summary>
    public static string Path { get; set; } = "user://profile.json";
    private static string TempPath => Path + ".tmp";
    private static string BadPath => Path + ".bad";

    public static bool Exists() => FileAccess.FileExists(Path);

    public static void Write(Profile profile)
    {
        string json = ProfileCodec.ToJson(profile);
        using (var f = FileAccess.Open(TempPath, FileAccess.ModeFlags.Write))
        {
            if (f is null)
            {
                GD.PushError("Profile save failed: " + FileAccess.GetOpenError());
                return;
            }
            f.StoreString(json);
        }
        string tmp = ProjectSettings.GlobalizePath(TempPath), final = ProjectSettings.GlobalizePath(Path);
        if (FileAccess.FileExists(Path)) DirAccess.RemoveAbsolute(final);
        var err = DirAccess.RenameAbsolute(tmp, final);
        if (err != Error.Ok) GD.PushError("Profile rename failed: " + err);
    }

    /// <summary>
    /// The stored profile, or a new one. An unreadable file (broken, or from a newer build) is moved aside to
    /// <c>profile.json.bad</c> so it is never overwritten silently.
    /// </summary>
    public static Profile Read()
    {
        if (!Exists()) return new Profile();
        try
        {
            return ProfileCodec.FromJson(FileAccess.GetFileAsString(Path));
        }
        catch (FormatException e)
        {
            GD.PushWarning("Unreadable profile moved to " + BadPath + ": " + e.Message);
            string bad = ProjectSettings.GlobalizePath(BadPath);
            if (FileAccess.FileExists(BadPath)) DirAccess.RemoveAbsolute(bad);
            DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(Path), bad);
            return new Profile();
        }
    }

    public static void Delete()
    {
        if (Exists()) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
    }
}
