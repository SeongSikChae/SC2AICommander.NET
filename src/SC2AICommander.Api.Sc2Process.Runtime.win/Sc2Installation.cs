using System.Globalization;
using System.Text.RegularExpressions;

namespace SC2AICommander.Api;

/// <summary>An SC2 install folder and the builds in it.</summary>
internal sealed partial class Sc2Installation
{
    private const string VersionsFolderName = "Versions";
    private const string ExecutableName = "SC2_x64.exe";
    private const string ExecutableLinePrefix = "executable = ";
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);
    private static readonly TimeSpan ReadRetryDelay = TimeSpan.FromMilliseconds(50);

    private readonly SortedDictionary<int, string> _executables;

    private Sc2Installation(string folder, SortedDictionary<int, string> executables)
    {
        SupportFolder = Path.Combine(folder, "Support64");
        _executables = executables;
        InstalledBuilds = Array.AsReadOnly(executables.Keys.ToArray());
    }

    /// <summary>The working folder SC2 has to be started in.</summary>
    public string SupportFolder { get; }

    /// <summary>The installed build numbers in ascending order.</summary>
    public IReadOnlyList<int> InstalledBuilds { get; }

    public string? FindExecutable(int baseBuild) => _executables.GetValueOrDefault(baseBuild);

    /// <summary>
    /// Opens the specified folder, or the one <c>ExecuteInfo.txt</c> points at when
    /// <paramref name="installFolder"/> is null.
    /// </summary>
    /// <param name="throwIfStopped">Called while waiting for <c>ExecuteInfo.txt</c> to become readable.</param>
    public static async Task<Sc2Installation> FindAsync(
        string? installFolder, string documentsFolder, Action throwIfStopped)
    {
        var folder = installFolder
            ?? await ReadInstallFolderAsync(documentsFolder, throwIfStopped).ConfigureAwait(false);

        // An empty folder would make Path.Combine look in the current folder.
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(Path.Combine(folder, VersionsFolderName)))
        {
            throw NotFound($"'{folder}' is not an SC2 install folder.");
        }

        folder = Path.GetFullPath(folder);
        return new Sc2Installation(folder, FindExecutables(Path.Combine(folder, VersionsFolderName)));
    }

    private static async Task<string> ReadInstallFolderAsync(string documentsFolder, Action throwIfStopped)
    {
        if (string.IsNullOrWhiteSpace(documentsFolder))
        {
            throw NotFound("There is no documents folder to read ExecuteInfo.txt from.");
        }

        var file = Path.Combine(documentsFolder, "StarCraft II", "ExecuteInfo.txt");
        var text = await ReadWhenUnlockedAsync(file, throwIfStopped).ConfigureAwait(false);

        var line = text.Split('\n').FirstOrDefault(l => l.StartsWith(ExecutableLinePrefix, StringComparison.Ordinal))
            ?? throw NotFound($"'{file}' has no executable line.");
        var executable = line[ExecutableLinePrefix.Length..].TrimEnd('\0', '\r', ' ', '\t');

        for (var folder = Path.GetDirectoryName(executable);
             !string.IsNullOrEmpty(folder);
             folder = Path.GetDirectoryName(folder))
        {
            if (string.Equals(Path.GetFileName(folder), VersionsFolderName, StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(folder) ?? string.Empty;
            }
        }

        throw NotFound($"The executable path in '{file}' has no Versions folder.");
    }

    // SC2 rewrites the file while it starts, and reading it then fails with a sharing violation.
    private static async Task<string> ReadWhenUnlockedAsync(string file, Action throwIfStopped)
    {
        while (true)
        {
            try
            {
                return File.ReadAllText(file);
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                throw NotFound($"'{file}' does not exist.");
            }
            catch (IOException e) when (e.HResult is SharingViolation or LockViolation)
            {
                await Task.Delay(ReadRetryDelay).ConfigureAwait(false);
                throwIfStopped();
            }
        }
    }

    private static SortedDictionary<int, string> FindExecutables(string versionsFolder)
    {
        var executables = new SortedDictionary<int, string>();
        foreach (var folder in Directory.EnumerateDirectories(versionsFolder))
        {
            var match = BuildFolderName().Match(Path.GetFileName(folder));
            if (match.Success
                && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var build)
                && File.Exists(Path.Combine(folder, ExecutableName)))
            {
                executables[build] = Path.Combine(folder, ExecutableName);
            }
        }

        return executables;
    }

    private static Sc2LaunchException NotFound(string message) =>
        new(Sc2LaunchFailure.InstallationNotFound, message);

    [GeneratedRegex("^Base([0-9]+)$")]
    private static partial Regex BuildFolderName();
}
