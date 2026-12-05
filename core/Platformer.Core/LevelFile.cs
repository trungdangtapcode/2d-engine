using System.Text.Json;

namespace Platformer.Core;

public static class LevelFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static Level Load(string path)
    {
        using var input = File.OpenRead(path);
        Level level = JsonSerializer.Deserialize<Level>(input, Options)
            ?? throw new InvalidDataException("The level file is empty.");
        level.Validate();
        return level;
    }

    public static void Save(string path, Level level)
    {
        level.Validate();
        string destination = Path.GetFullPath(path);
        string temporary = destination + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew))
                JsonSerializer.Serialize(output, level, Options);
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
