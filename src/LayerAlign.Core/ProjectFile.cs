using System.Text.Json;
using System.Text.Json.Serialization;

namespace LayerAlign.Core;

public static class ProjectFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static AlignmentProject Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var project = JsonSerializer.Deserialize<AlignmentProject>(File.ReadAllText(fullPath), Options)
            ?? throw new InvalidDataException("Пустой файл проекта.");
        if (project.Layers is null) throw new InvalidDataException("В проекте отсутствует список слоёв.");
        foreach (var layer in project.Layers)
        {
            if (layer is null || string.IsNullOrWhiteSpace(layer.FilePath))
                throw new InvalidDataException("У слоя отсутствует путь к изображению.");
            layer.FilePath = Path.GetFullPath(layer.FilePath, Path.GetDirectoryName(fullPath)!);
            if (!File.Exists(layer.FilePath))
                throw new FileNotFoundException($"Не найден исходник «{layer.FilePath}».");
        }
        return project;
    }

    public static void Save(AlignmentProject project, string path)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        var copy = new AlignmentProject();
        foreach (var layer in project.Layers)
        {
            copy.Layers.Add(new ImageLayer
            {
                FilePath = Path.GetRelativePath(directory, layer.FilePath),
                Opacity = layer.Opacity,
                Point1 = layer.Point1,
                Point2 = layer.Point2
            });
        }
        var temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(copy, Options));
            File.Move(temporaryPath, fullPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
