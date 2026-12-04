using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Threading;
using GitBlameForVs.GitBlame;

namespace GitBlameForVs;
public class Git
{
    private static readonly TimeSpan SingleLineBlameTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WholeFileBlameTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CommitMessageTimeout = TimeSpan.FromSeconds(3);

    public static async Task<BlameEntry?> GetBlameAsync(
        string filePath,
        int lineNumber1Based,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath)) return null;

        var workingDir = Path.GetDirectoryName(filePath);
        var args = $"blame -L {lineNumber1Based},{lineNumber1Based} --porcelain -- \"{Path.GetFileName(filePath)}\"";
        var result = await RunGitAsync(
            CreateGitStartInfo(args, workingDir),
            "git blame",
            SingleLineBlameTimeout,
            cancellationToken);

        if (result.ExitCode != 0)
        {
            if (IsExpectedNoBlameFailure(result.StandardError))
                return null;

            throw new GitCommandException("git blame", result.ExitCode, result.StandardError);
        }

        foreach (var entry in ParsePorcelainWholeFile(result.StandardOutput).Values)
            return entry;

        return null;
    }

    public static async Task<string?> GetFullCommitMessageAsync(
        string workingDir,
        string commitHash,
        CancellationToken cancellationToken = default)
    {
        if (!IsObjectId(commitHash) || IsZeroObjectId(commitHash))
            return null;

        var result = await RunGitAsync(
            CreateGitStartInfo($"log -1 --format=%B {commitHash}", workingDir),
            "git log",
            CommitMessageTimeout,
            cancellationToken);

        if (result.ExitCode != 0)
            throw new GitCommandException("git log", result.ExitCode, result.StandardError);

        return result.StandardOutput.Trim();
    }

    public static async Task<Dictionary<int, BlameEntry>?> GetBlameForWholeFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath)) return null;

        var workingDir = Path.GetDirectoryName(filePath);
        var args = $"blame --porcelain -- \"{Path.GetFileName(filePath)}\"";
        var result = await RunGitAsync(
            CreateGitStartInfo(args, workingDir),
            "git blame",
            WholeFileBlameTimeout,
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            if (IsExpectedNoBlameFailure(result.StandardError))
                return new Dictionary<int, BlameEntry>();

            throw new GitCommandException("git blame", result.ExitCode, result.StandardError);
        }

        return await Task.Run(
            () => ParsePorcelainWholeFile(result.StandardOutput),
            cancellationToken).ConfigureAwait(false);
    }

    private static ProcessStartInfo CreateGitStartInfo(string arguments, string? workingDirectory)
    {
        return new ProcessStartInfo
        {
            FileName = "git",
            Arguments = arguments,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
    }

    private static async Task<GitProcessResult> RunGitAsync(
        ProcessStartInfo startInfo,
        string operation,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true
        };

        if (!process.Start())
            throw new InvalidOperationException($"Could not start {operation}.");

        var standardOutputTask = process.StandardOutput.ReadToEndAsync();
        var standardErrorTask = process.StandardError.ReadToEndAsync();
        var exitTask = WaitForExitAsync(process);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var timeoutTask = Task.Delay(timeout, timeoutSource.Token);
        var completedTask = await Task.WhenAny(exitTask, timeoutTask).ConfigureAwait(false);

        if (completedTask != exitTask && !exitTask.IsCompleted)
        {
            await TerminateProcessAsync(process, exitTask).ConfigureAwait(false);
            await Task.WhenAll(standardOutputTask, standardErrorTask).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"{operation} exceeded the {timeout.TotalSeconds:0}-second timeout.");
        }

        timeoutSource.Cancel();
        await exitTask.ConfigureAwait(false);
        var standardOutput = await standardOutputTask.ConfigureAwait(false);
        var standardError = await standardErrorTask.ConfigureAwait(false);

        return new GitProcessResult(standardOutput, standardError, process.ExitCode);
    }

    private static Task WaitForExitAsync(Process process)
    {
        var completionSource = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        EventHandler exitedHandler = null!;
        exitedHandler = (_, _) =>
        {
            process.Exited -= exitedHandler;
            completionSource.TrySetResult(true);
        };

        process.Exited += exitedHandler;
        if (process.HasExited)
            exitedHandler(process, EventArgs.Empty);

        return completionSource.Task;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Usage",
        "VSTHRD003",
        Justification = "The process exit task is completed by the Process.Exited event and does not capture the UI context.")]
    private static async Task TerminateProcessAsync(Process process, Task exitTask)
    {
        if (!process.HasExited)
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
            }
        }

        await exitTask.ConfigureAwait(false);
    }

    private static bool IsExpectedNoBlameFailure(string standardError)
    {
        var message = standardError.ToLowerInvariant();
        return message.Contains("not a git repository") ||
               message.Contains("no such path") ||
               message.Contains("no such ref: head") ||
               message.Contains("no commits yet");
    }

    private static bool IsZeroObjectId(string objectId) =>
        objectId == BlameEntry.UncommittedHashSha1 ||
        objectId == BlameEntry.UncommittedHashSha256;

    private sealed class GitProcessResult
    {
        public GitProcessResult(string standardOutput, string standardError, int exitCode)
        {
            StandardOutput = standardOutput;
            StandardError = standardError;
            ExitCode = exitCode;
        }

        public string StandardOutput { get; }
        public string StandardError { get; }
        public int ExitCode { get; }
    }

    private static Dictionary<int, BlameEntry> ParsePorcelainWholeFile(string output)
    {
        var result = new Dictionary<int, BlameEntry>();
        if (string.IsNullOrWhiteSpace(output)) return result;

        var commitMetadataByHash = new Dictionary<string, BlameEntry>();
        var lines = output.Split('\n');
        BlameEntry? currentEntry = null;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd('\r');
            if (TryParseHeader(line, out var commitHash, out var sourceCommitLineNumber, out var currentFileLineNumber, out var linesInGroup))
            {
                CompleteBlame(currentEntry, result, commitMetadataByHash);

                currentEntry = new BlameEntry
                {
                    CommitHash = commitHash,
                    SourceCommitLineNumber = sourceCommitLineNumber,
                    CurrentFileLineNumber = currentFileLineNumber,
                    LinesInGroup = linesInGroup
                };

                if (commitMetadataByHash.TryGetValue(commitHash, out var cachedMetadata))
                    CopyCommitMetadata(cachedMetadata, currentEntry);

                continue;
            }

            if (currentEntry == null)
                continue;

            if (line.StartsWith("\t", StringComparison.Ordinal))
            {
                currentEntry.SourceLineText = line.Substring(1);
                CompleteBlame(currentEntry, result, commitMetadataByHash);
                currentEntry = null;
                continue;
            }

            ParseMetadata(currentEntry, line);
        }

        CompleteBlame(currentEntry, result, commitMetadataByHash);
        return result;
    }

    private static bool TryParseHeader(
        string line,
        out string commitHash,
        out int sourceCommitLineNumber,
        out int currentFileLineNumber,
        out int? linesInGroup)
    {
        commitHash = string.Empty;
        sourceCommitLineNumber = 0;
        currentFileLineNumber = 0;
        linesInGroup = null;

        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if ((parts.Length != 3 && parts.Length != 4) ||
            !IsObjectId(parts[0]) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out sourceCommitLineNumber) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out currentFileLineNumber))
        {
            return false;
        }

        if (parts.Length == 4)
        {
            if (!int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var parsedLinesInGroup))
                return false;

            linesInGroup = parsedLinesInGroup;
        }

        commitHash = parts[0];
        return true;
    }

    private static bool IsObjectId(string value)
    {
        if (value.Length != 40 && value.Length != 64)
            return false;

        foreach (char character in value)
        {
            if (!((character >= '0' && character <= '9') ||
                  (character >= 'a' && character <= 'f') ||
                  (character >= 'A' && character <= 'F')))
            {
                return false;
            }
        }

        return true;
    }

    private static void ParseMetadata(BlameEntry entry, string line)
    {
        if (line.StartsWith("author ", StringComparison.Ordinal))
            entry.Author = line.Substring("author ".Length);
        else if (line.StartsWith("author-mail ", StringComparison.Ordinal))
            entry.AuthorMail = line.Substring("author-mail ".Length);
        else if (line.StartsWith("author-time ", StringComparison.Ordinal))
            entry.AuthorTime = ParseUnixTime(line.Substring("author-time ".Length)) ?? entry.AuthorTime;
        else if (line.StartsWith("author-tz ", StringComparison.Ordinal))
            entry.AuthorTimeZone = line.Substring("author-tz ".Length);
        else if (line.StartsWith("committer ", StringComparison.Ordinal))
            entry.Committer = line.Substring("committer ".Length);
        else if (line.StartsWith("committer-mail ", StringComparison.Ordinal))
            entry.CommitterMail = line.Substring("committer-mail ".Length);
        else if (line.StartsWith("committer-time ", StringComparison.Ordinal))
            entry.CommitterTime = ParseUnixTime(line.Substring("committer-time ".Length));
        else if (line.StartsWith("committer-tz ", StringComparison.Ordinal))
            entry.CommitterTimeZone = line.Substring("committer-tz ".Length);
        else if (line.StartsWith("summary ", StringComparison.Ordinal))
            entry.Summary = line.Substring("summary ".Length);
        else if (line.StartsWith("previous ", StringComparison.Ordinal))
            ParsePrevious(entry, line.Substring("previous ".Length));
        else if (line.StartsWith("filename ", StringComparison.Ordinal))
            entry.SourceCommitFileName = line.Substring("filename ".Length);
        else if (line == "boundary")
            entry.IsBoundary = true;
    }

    private static DateTimeOffset? ParseUnixTime(string value)
    {
        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixTime))
            return null;

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(unixTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static void ParsePrevious(BlameEntry entry, string value)
    {
        var separatorIndex = value.IndexOf(' ');
        if (separatorIndex <= 0)
            return;

        var previousCommitHash = value.Substring(0, separatorIndex);
        if (!IsObjectId(previousCommitHash))
            return;

        entry.PreviousCommitHash = previousCommitHash;
        entry.PreviousFileName = value.Substring(separatorIndex + 1);
    }

    private static void CompleteBlame(
        BlameEntry? entry,
        Dictionary<int, BlameEntry> result,
        Dictionary<string, BlameEntry> commitMetadataByHash)
    {
        if (entry == null || entry.CommitHash == null)
            return;

        if (commitMetadataByHash.TryGetValue(entry.CommitHash, out var cachedMetadata))
            CopyCommitMetadata(cachedMetadata, entry);
        else
            commitMetadataByHash[entry.CommitHash] = entry;

        result[entry.CurrentFileLineNumber] = entry;
    }

    private static void CopyCommitMetadata(BlameEntry source, BlameEntry destination)
    {
        destination.Author = source.Author;
        destination.AuthorMail = source.AuthorMail;
        destination.AuthorTime = source.AuthorTime;
        destination.AuthorTimeZone = source.AuthorTimeZone;
        destination.Committer = source.Committer;
        destination.CommitterMail = source.CommitterMail;
        destination.CommitterTime = source.CommitterTime;
        destination.CommitterTimeZone = source.CommitterTimeZone;
        destination.Summary = source.Summary;
        destination.PreviousCommitHash = source.PreviousCommitHash;
        destination.PreviousFileName = source.PreviousFileName;
        destination.SourceCommitFileName = source.SourceCommitFileName;
        destination.IsBoundary = source.IsBoundary;
    }
}

internal sealed class GitCommandException : Exception
{
    public GitCommandException(string operation, int exitCode, string standardError)
        : base($"{operation} exited with code {exitCode}: {standardError.Trim()}")
    {
        ExitCode = exitCode;
        StandardError = standardError;
    }

    public int ExitCode { get; }
    public string StandardError { get; }
}
