using System.Runtime.Versioning;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveReplayTests
{
    [TestMethod]
    [Timeout(240_000)]
    public async Task SavedFileIsTheReplaySc2Sent()
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        await LiveGame.AdvanceAsync(game, 3);
        var absolute = folder.Of("absolute.SC2Replay");
        var relative = $"{Guid.NewGuid():N}.SC2Replay";

        try
        {
            await game.SaveReplayAsync(absolute);
            await LiveGame.KillOwnUnitsAsync(player.Client);
            await LiveGame.PlayToResultsAsync(game);
            await game.SaveReplayAsync(relative);

            var sent = player.Sent.Of(RequestCase.SaveReplay)
                .Select(save => save.Response!.SaveReplay.Data.ToByteArray())
                .ToArray();
            Assert.HasCount(2, sent);
            CollectionAssert.AreEqual(sent[0], await File.ReadAllBytesAsync(absolute));
            CollectionAssert.AreEqual(sent[1], await File.ReadAllBytesAsync(relative));
        }
        finally
        {
            File.Delete(relative);
        }
    }

    [TestMethod]
    [Timeout(240_000)]
    public async Task GamesWithoutSaveSendNoSaveRequest()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var left = await LiveGame.CreateAsync(player);
        await left.AdvanceAsync();
        await left.LeaveAsync();
        var ended = await LiveGame.CreateAsync(player);
        await LiveGame.KillOwnUnitsAsync(player.Client);
        await LiveGame.PlayToResultsAsync(ended);
        await ended.LeaveAsync();

        Assert.HasCount(2, player.Sent.Of(RequestCase.LeaveGame));
        Assert.IsEmpty(player.Sent.Of(RequestCase.SaveReplay));
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task ExistingFileIsNotOverwritten()
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        var path = folder.Of("taken.SC2Replay");
        byte[] content = [1, 2, 3, 4];
        await File.WriteAllBytesAsync(path, content);

        var exception = await Assert.ThrowsExactlyAsync<Sc2GameException>(() => game.SaveReplayAsync(path));

        Assert.AreEqual(Sc2GameFailure.ReplayFileExists, exception.Failure);
        CollectionAssert.AreEqual(content, await File.ReadAllBytesAsync(path));
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task MissingFoldersAreCreated()
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        var path = folder.Of("a", "b", "c", "x.SC2Replay");

        await game.SaveReplayAsync(path);

        Assert.IsGreaterThan(0, new FileInfo(path).Length);
    }

    [TestMethod]
    [Timeout(180_000)]
    [SupportedOSPlatform("windows")]
    [DataRow(0, DisplayName = "(1) a folder")]
    [DataRow(1, DisplayName = "(2) under a file")]
    [DataRow(2, DisplayName = "(3) in a folder without write access")]
    public async Task UnwritablePathsAreReported(int place)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        Directory.CreateDirectory(folder.Of("existing"));
        await File.WriteAllBytesAsync(folder.Of("plain"), [1]);
        using var denied = new UnwritableFolder(folder.Of("denied"));
        var path = place switch
        {
            0 => folder.Of("existing"),
            1 => folder.Of("plain", "x.SC2Replay"),
            _ => folder.Of("denied", "x.SC2Replay"),
        };
        var before = Entries(folder);

        var exception = await Assert.ThrowsExactlyAsync<Sc2GameException>(() => game.SaveReplayAsync(path));

        Console.WriteLine(exception.InnerException);
        Assert.AreEqual(Sc2GameFailure.ReplayNotWritten, exception.Failure);
        Assert.IsTrue(exception.InnerException is IOException or UnauthorizedAccessException);
        CollectionAssert.AreEqual(before, Entries(folder));
    }

    [TestMethod]
    [Timeout(300_000)]
    [SupportedOSPlatform("windows")]
    [DataRow(0, DisplayName = "(1) SC2 refuses")]
    [DataRow(1, DisplayName = "(2) SC2 is gone")]
    [DataRow(2, DisplayName = "(3) canceled")]
    [DataRow(3, DisplayName = "(4) no write access")]
    public async Task FailedSaveLeavesNoFileAndCanBeRetried(int cause)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live, relayed: cause == 2);
        var game = await LiveGame.CreateAsync(player);
        var path = folder.Of("saved", "x.SC2Replay");

        // The same game can save again unless its SC2 is what failed.
        async Task RetryOnNewSc2Async()
        {
            Assert.IsFalse(File.Exists(path));
            using var other = await LivePlayer.StartAsync(live);
            await (await LiveGame.CreateAsync(other)).SaveReplayAsync(path);
        }

        switch (cause)
        {
            case 0:
                await player.Client.SendAsync(new Request { Quit = new RequestQuit() });
                await AssertFailsAsync(Sc2ClientFailure.RequestFailed);
                await RetryOnNewSc2Async();
                break;
            case 1:
                using (var process = System.Diagnostics.Process.GetProcessById(player.Sc2.ProcessId))
                {
                    process.Kill();
                    await process.WaitForExitAsync();
                }

                await AssertFailsAsync(Sc2ClientFailure.ConnectionLost);
                await RetryOnNewSc2Async();
                break;
            case 2:
                var hold = player.Relay!.HoldAnswer(RequestCase.SaveReplay);
                using (var cancellation = new CancellationTokenSource())
                {
                    var save = game.SaveReplayAsync(path, cancellation.Token);
                    await hold.Arrived;
                    await cancellation.CancelAsync();
                    await Assert.ThrowsAsync<OperationCanceledException>(() => save);
                }

                Assert.IsFalse(File.Exists(path));
                hold.Release();
                await game.SaveReplayAsync(path);
                break;
            default:
                using (new UnwritableFolder(folder.Of("saved")))
                {
                    var exception = await Assert.ThrowsExactlyAsync<Sc2GameException>(
                        () => game.SaveReplayAsync(path));
                    Assert.AreEqual(Sc2GameFailure.ReplayNotWritten, exception.Failure);
                    Assert.IsFalse(File.Exists(path));
                }

                await game.SaveReplayAsync(path);
                break;
        }

        Assert.IsTrue(File.Exists(path));

        async Task AssertFailsAsync(Sc2ClientFailure failure)
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.SaveReplayAsync(path));
            Console.WriteLine($"{exception.Failure} {string.Join(" | ", exception.Errors)}");
            Assert.AreEqual(failure, exception.Failure);
        }
    }

    private static string[] Entries(TempFolder folder) =>
        [.. Directory.EnumerateFileSystemEntries(folder.FullName, "*", SearchOption.AllDirectories).Order()];
}
