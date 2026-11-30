using System;
using ChainSweep.Core.Run.Save;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The run save file (ARCHITECTURE §14): <c>user://run_save.json</c>, the JSON from <see cref="SaveCodec"/>. Core owns the
/// format; this only stores the text. Written through a temp file and a rename so a crash mid-write keeps the old
/// save. (ARCHITECTURE puts SaveService in ChainSweep.App; that layer doesn't exist yet, so the file IO lives here.)
/// </summary>
public static class SaveStore
{
    /// <summary>The smoke test points this at its own file so it never touches the player's save.</summary>
    public static string Path { get; set; } = "user://run_save.json";

    /// <summary>M8: the Endless Field has its own save, so a field never replaces a run (and the other way round).</summary>
    public static string FieldPath { get; set; } = "user://field_save.json";

    public static bool Exists() => FileAccess.FileExists(Path);
    public static bool FieldExists() => FileAccess.FileExists(FieldPath);

    /// <summary>A run save goes to <see cref="Path"/>, a field save (<c>mode: Field</c>) to <see cref="FieldPath"/>.</summary>
    public static void Write(RunSave save) => Write(save, save.Mode == ChainSweep.Core.Run.RunMode.Field ? FieldPath : Path);

    private static void Write(RunSave save, string path)
    {
        string json = SaveCodec.ToJson(save);
        string tempPath = path + ".tmp";
        using (var f = FileAccess.Open(tempPath, FileAccess.ModeFlags.Write))
        {
            if (f is null)
            {
                GD.PushError("Save failed: " + FileAccess.GetOpenError());
                return;
            }
            f.StoreString(json);
        }
        string tmp = ProjectSettings.GlobalizePath(tempPath), final = ProjectSettings.GlobalizePath(path);
        if (FileAccess.FileExists(path)) DirAccess.RemoveAbsolute(final);
        var err = DirAccess.RenameAbsolute(tmp, final);
        if (err != Error.Ok) GD.PushError("Save rename failed: " + err);
    }

    /// <summary>The saved run, or null if there is none or it can't be read (a broken save is reported and ignored).</summary>
    public static RunSave? Read() => Read(Path);

    public static RunSave? ReadField() => Read(FieldPath);

    private static RunSave? Read(string path)
    {
        if (!FileAccess.FileExists(path)) return null;
        try
        {
            return SaveCodec.FromJson(FileAccess.GetFileAsString(path));
        }
        catch (FormatException e)
        {
            GD.PushWarning("Ignoring unreadable save: " + e.Message);
            return null;
        }
    }

    public static void Delete()
    {
        if (Exists()) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
    }

    public static void DeleteField()
    {
        if (FieldExists()) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(FieldPath));
    }
}
