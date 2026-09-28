namespace BountyForge.Application;

public sealed record RepositoryCleanupResult(bool CanRemoveWorkItem, bool RepositoryDeleted, string Message);

public sealed class ManagedRepositoryCleaner(string managedRepositoriesRoot)
{
    private readonly string _root = NormalizeRoot(managedRepositoriesRoot);

    public RepositoryCleanupResult Delete(string? workingDirectory)
    {
        if (string.IsNullOrWhiteSpace(workingDirectory))
            return new(true, false, "No managed repository was attached to this work item.");

        string repositoryPath;
        try
        {
            repositoryPath = Path.GetFullPath(workingDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new(false, false, "The recorded repository path is invalid. The work item was not removed.");
        }

        if (!IsChildOfRoot(repositoryPath))
            return new(false, false, "The recorded repository is outside BountyForge's managed repository directory. Nothing was deleted.");

        if (!Directory.Exists(repositoryPath))
            return new(true, false, "The managed repository directory no longer exists.");
        try
        {
            if (ContainsSymbolicLink(repositoryPath))
                return new(false, false, "The managed repository path contains a symbolic link. Nothing was deleted.");
            Directory.Delete(repositoryPath, recursive: true);
            return new(true, true, "The managed repository clone was permanently deleted.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(false, false, "The managed repository could not be deleted. The work item was not removed.");
        }
    }

    private bool IsChildOfRoot(string path)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var rootWithSeparator = _root.EndsWith(Path.DirectorySeparatorChar)
            ? _root
            : _root + Path.DirectorySeparatorChar;
        return path.StartsWith(rootWithSeparator, comparison);
    }

    private bool ContainsSymbolicLink(string path)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        for (var current = new DirectoryInfo(path); current is not null && !string.Equals(current.FullName, _root, comparison); current = current.Parent)
        {
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) return true;
        }
        return false;
    }

    private static string NormalizeRoot(string root)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException("A managed repository root is required.", nameof(root));
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (string.Equals(normalized, Path.GetPathRoot(normalized), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ArgumentException("The filesystem root cannot be used as the managed repository directory.", nameof(root));
        return normalized;
    }
}
