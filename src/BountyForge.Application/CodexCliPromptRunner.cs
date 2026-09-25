using System.Diagnostics;

namespace BountyForge.Application;

public sealed record CodexCliPromptResult(bool Success, string Output, string Generator, string? Error = null);

public interface ICodexCliPromptRunner
{
    bool IsAvailable { get; }
    Task<CodexCliPromptResult> GenerateAsync(string prompt, CancellationToken cancellationToken);
}

public sealed class CodexCliPromptRunner(AiPromptOptions options) : ICodexCliPromptRunner
{
    private readonly string _workingDirectory = CreateWorkingDirectory();

    public bool IsAvailable => ResolveExecutable(options.CodexExecutable) is not null;

    public async Task<CodexCliPromptResult> GenerateAsync(string prompt, CancellationToken cancellationToken)
    {
        var executable = ResolveExecutable(options.CodexExecutable);
        if (executable is null)
            return Failure($"Codex CLI was not found at '{options.CodexExecutable}'.");

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = _workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.Environment["NO_COLOR"] = "1";
        AddArguments(startInfo.ArgumentList);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            return Failure("Codex CLI could not be started.");

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(prompt.AsMemory(), cancellationToken);
        process.StandardInput.Close();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 30, 600)));

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            return Failure($"Codex CLI timed out after {Math.Clamp(options.TimeoutSeconds, 30, 600)} seconds.");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        var output = (await outputTask).Trim();
        var error = (await errorTask).Trim();
        if (process.ExitCode != 0)
        {
            var guidance = error.Contains("login", StringComparison.OrdinalIgnoreCase) ||
                           error.Contains("auth", StringComparison.OrdinalIgnoreCase)
                ? " Codex CLI is not authenticated; run 'codex login' for local use or the documented Docker login command."
                : string.Empty;
            return Failure($"Codex CLI exited with code {process.ExitCode}.{guidance}");
        }

        return new CodexCliPromptResult(true, output, GeneratorName());
    }

    private void AddArguments(ICollection<string> arguments)
    {
        arguments.Add("exec");
        arguments.Add("--ephemeral");
        arguments.Add("--sandbox");
        arguments.Add("read-only");
        arguments.Add("--skip-git-repo-check");
        arguments.Add("--ignore-user-config");
        arguments.Add("--ignore-rules");
        arguments.Add("--color");
        arguments.Add("never");
        if (!string.IsNullOrWhiteSpace(options.Model))
        {
            arguments.Add("--model");
            arguments.Add(options.Model);
        }
        arguments.Add("-");
    }

    private CodexCliPromptResult Failure(string error) => new(false, string.Empty, GeneratorName(), error);

    private string GeneratorName() => string.IsNullOrWhiteSpace(options.Model)
        ? "Codex CLI (subscription)"
        : $"Codex CLI (subscription, {options.Model})";

    private static string CreateWorkingDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "bountyforge-codex");
        Directory.CreateDirectory(path);
        return path;
    }

    private static string? ResolveExecutable(string configured)
    {
        if (string.IsNullOrWhiteSpace(configured)) return null;
        if (Path.IsPathFullyQualified(configured)) return File.Exists(configured) ? configured : null;

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(directory, configured);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process exited between the check and the kill request.
        }
    }
}
