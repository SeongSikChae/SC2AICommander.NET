using System.Security;

namespace SC2AICommander.Api;

/// <summary>
/// The file one replay is saved to. It appears only with the whole replay in it, and it never replaces a file.
/// </summary>
internal sealed class ReplayFile
{
    private readonly string _path;

    private ReplayFile(string path) => _path = path;

    /// <summary>The file at the path. A relative path is one from the current directory.</summary>
    /// <exception cref="Sc2GameException">There already is a file there, or the path cannot be used.</exception>
    public static ReplayFile At(string path)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            throw NotWritten(path, e);
        }

        return File.Exists(fullPath) ? throw AlreadyExists(fullPath) : new ReplayFile(fullPath);
    }

    /// <summary>Makes the missing directories and the file.</summary>
    /// <exception cref="Sc2GameException">A file has appeared there, or the file could not be written.</exception>
    /// <exception cref="OperationCanceledException">Canceled before the file was there.</exception>
    public async Task WriteAsync(ReadOnlyMemory<byte> replay, CancellationToken cancellationToken)
    {
        try
        {
            // Only a root has no directory, and a root cannot be written as a file either.
            var directory = Path.GetDirectoryName(_path) ?? _path;
            Directory.CreateDirectory(directory);

            // Written beside its place first, so that putting it there is a single move.
            var temporary = Path.Combine(directory, Path.GetRandomFileName());
            var moved = false;
            try
            {
                await File.WriteAllBytesAsync(temporary, replay, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporary, _path);
                moved = true;
            }
            finally
            {
                if (!moved)
                {
                    Delete(temporary);
                }
            }
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            throw File.Exists(_path) ? AlreadyExists(_path) : NotWritten(_path, e);
        }
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            // What kept the replay from being saved is the failure to report.
        }
    }

    private static bool IsFileFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
            or SecurityException;

    private static Sc2GameException AlreadyExists(string path) =>
        new(Sc2GameFailure.ReplayFileExists, $"There already is a file at {path}.");

    private static Sc2GameException NotWritten(string path, Exception cause) =>
        new(Sc2GameFailure.ReplayNotWritten, $"The replay could not be written to {path}.", cause);
}
