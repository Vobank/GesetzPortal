using GesetzPortal.Infrastructure.Editorial;

namespace GesetzPortal.Infrastructure;

/// <summary>Пути файлов из командной строки служебных программ.</summary>
public static class RepositoryPaths
{
    /// <summary>
    /// Относительный путь — от корня репозитория, если он есть: <c>dotnet run</c> запускает импортёр из папки проекта, и
    /// «data/title-translations.jsonl.gz» из команды в CLAUDE.md попадал в src/GesetzPortal.Importer/data (ночь 06.11.2026).
    /// Без репозитория (контейнер на сервере) — от текущей папки, как раньше. Полный путь не меняется.
    /// </summary>
    public static string Resolve(string path, string? start = null)
    {
        if (Path.IsPathRooted(path)) return path;
        return EditorialStore.FindRepositoryRoot(start ?? Environment.CurrentDirectory) is { } root
            ? Path.GetFullPath(Path.Combine(root, path))
            : Path.GetFullPath(path, start ?? Environment.CurrentDirectory);
    }
}
