namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ArgumentTests
{
    [TestMethod]
    [DataRow(0, null)]
    [DataRow(-1, null)]
    [DataRow(null, 0)]
    [DataRow(null, -1)]
    [DataRow(null, -1000)]
    public async Task InvalidArgumentsAreRejectedWithoutLaunching(int? baseBuild, int? readyTimeoutMilliseconds)
    {
        using var fake = FakeSc2.Create(withSupport64: false).AddExitingBuild(100);
        var options = new Sc2LaunchOptions { InstallFolder = fake.Folder, BaseBuild = baseBuild };
        if (readyTimeoutMilliseconds is { } milliseconds)
        {
            options = options with { ReadyTimeout = TimeSpan.FromMilliseconds(milliseconds) };
        }

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => Sc2Process.StartAsync(options));

        Assert.IsFalse(fake.AnyStarted());
    }

    [TestMethod]
    public async Task HugeReadyTimeoutIsAccepted()
    {
        using var fake = FakeSc2.Create().AddExitingBuild(100);

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => Sc2Process.StartAsync(
            new() { InstallFolder = fake.Folder, ReadyTimeout = TimeSpan.MaxValue }));

        Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, exception.Failure);
    }

    [TestMethod]
    public void DefaultReadyTimeoutIsTwoMinutes() =>
        Assert.AreEqual(TimeSpan.FromSeconds(120), new Sc2LaunchOptions().ReadyTimeout);
}
