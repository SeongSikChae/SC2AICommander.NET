namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2InstallationTests
{
    [TestMethod]
    public async Task SpecifiedFolderAloneDecidesTheResult()
    {
        using var specified = FakeSc2.Create().AddExitingBuild(100);
        using var other = FakeSc2.Create().AddExitingBuild(200);
        var documents = other.WriteExecuteInfo(FakeSc2.ExecuteInfoLine(other.ExecutablePath(200)));

        var missing = await LaunchFailsAsync(
            new() { InstallFolder = specified.Folder, BaseBuild = 200 }, documents);
        var launched = await LaunchFailsAsync(new() { InstallFolder = specified.Folder }, documents);

        Assert.AreEqual(Sc2LaunchFailure.BuildNotInstalled, missing.Failure);
        CollectionAssert.AreEqual(new[] { 100 }, missing.InstalledBuilds.ToArray());
        Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, launched.Failure);
        Assert.HasCount(1, specified.Log(100));
        Assert.IsFalse(other.AnyStarted());
    }

    [TestMethod]
    [DataRow("\n", DisplayName = "LF")]
    [DataRow("\r\n", DisplayName = "CRLF")]
    public async Task ExecuteInfoFolderIsLaunched(string lineEnd)
    {
        using var fake = FakeSc2.Create().AddExitingBuild(100);
        var documents = fake.WriteExecuteInfo(FakeSc2.ExecuteInfoLine(fake.ExecutablePath(999), lineEnd));

        var exception = await LaunchFailsAsync(new(), documents);

        Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, exception.Failure);
        Assert.HasCount(1, fake.Log(100));
    }

    [TestMethod]
    [DataRow("missing folder")]
    [DataRow("folder without Versions")]
    [DataRow("file path")]
    [DataRow("empty")]
    [DataRow("blank")]
    [DataRow("no StarCraft II folder")]
    [DataRow("no file")]
    [DataRow("no executable line")]
    [DataRow("path without Versions")]
    [DataRow("folder not on disk")]
    public async Task UnusableInstallationIsReported(string situation)
    {
        using var fake = FakeSc2.Create(withSupport64: false).AddExitingBuild(100);
        using var empty = FakeSc2.Create();
        var validInfo = FakeSc2.ExecuteInfoLine(fake.ExecutablePath(100));
        var documents = fake.WriteExecuteInfo(validInfo);
        var executeInfo = Path.Combine(documents, "StarCraft II", "ExecuteInfo.txt");
        string? installFolder = null;
        var currentFolder = Environment.CurrentDirectory;
        switch (situation)
        {
            case "missing folder":
                installFolder = Path.Combine(empty.Folder, "missing");
                break;
            case "folder without Versions":
                installFolder = Path.Combine(empty.Folder, "Support64");
                break;
            case "file path":
                installFolder = fake.ExecutablePath(100);
                break;
            case "empty":
            case "blank":
                installFolder = situation == "empty" ? "" : "   ";
                Environment.CurrentDirectory = fake.Folder;
                break;
            case "no StarCraft II folder":
                documents = empty.Folder;
                break;
            case "no file":
                File.Delete(executeInfo);
                break;
            case "no executable line":
                File.WriteAllText(executeInfo, "other = value\n\0");
                break;
            case "path without Versions":
                File.WriteAllText(executeInfo, FakeSc2.ExecuteInfoLine(Path.Combine(fake.Folder, "SC2_x64.exe")));
                break;
            case "folder not on disk":
                File.WriteAllText(executeInfo, FakeSc2.ExecuteInfoLine(
                    Path.Combine(empty.Folder, "missing", "Versions", "Base100", "SC2_x64.exe")));
                break;
            default:
                Assert.Fail(situation);
                break;
        }

        try
        {
            var exception = await LaunchFailsAsync(new() { InstallFolder = installFolder }, documents);

            Assert.AreEqual(Sc2LaunchFailure.InstallationNotFound, exception.Failure);
            Assert.IsFalse(fake.AnyStarted());
        }
        finally
        {
            Environment.CurrentDirectory = currentFolder;
        }
    }

    [TestMethod]
    public async Task SpecifiedBuildIsChosen()
    {
        using var fake = FakeSc2.Create().AddExitingBuild(100).AddExitingBuild(200);

        await LaunchFailsAsync(new() { InstallFolder = fake.Folder, BaseBuild = 100 });

        Assert.HasCount(1, fake.Log(100));
        Assert.IsEmpty(fake.Log(200));
    }

    [TestMethod]
    public async Task HighestInstalledBuildIsChosen()
    {
        using var fake = FakeSc2.Create()
            .AddExitingBuild(9)
            .AddExitingBuild(20)
            .AddExitingBuild(100)
            .AddBuild("Base1000old", "exit 0 0")
            .AddBuild("Old2000", "exit 0 0");
        Directory.CreateDirectory(Path.Combine(fake.Folder, "Versions", "Base300"));

        await LaunchFailsAsync(new() { InstallFolder = fake.Folder });

        Assert.HasCount(1, fake.Log(100));
        foreach (var folder in new[] { "Base9", "Base20", "Base1000old", "Old2000" })
        {
            Assert.IsEmpty(fake.Log(folder), folder);
        }
    }

    [TestMethod]
    [DataRow(true, 999, new[] { 9, 20, 100 })]
    [DataRow(false, null, new int[0])]
    [DataRow(false, 100, new int[0])]
    public async Task MissingBuildIsReportedWithInstalledBuilds(
        bool withBuilds, int? baseBuild, int[] installedBuilds)
    {
        using var fake = FakeSc2.Create(withSupport64: false);
        if (withBuilds)
        {
            fake.AddExitingBuild(9).AddExitingBuild(20).AddExitingBuild(100);
            Directory.CreateDirectory(Path.Combine(fake.Folder, "Versions", "Base300"));
        }

        var exception = await LaunchFailsAsync(new() { InstallFolder = fake.Folder, BaseBuild = baseBuild });

        Assert.AreEqual(Sc2LaunchFailure.BuildNotInstalled, exception.Failure);
        CollectionAssert.AreEqual(installedBuilds, exception.InstalledBuilds.ToArray());
        Assert.IsFalse(fake.AnyStarted());
    }

    private static Task<Sc2LaunchException> LaunchFailsAsync(Sc2LaunchOptions options, string? documents = null)
    {
        var environment = new Sc2LaunchEnvironment();
        if (documents is not null)
        {
            environment = environment with { DocumentsFolder = documents };
        }

        return Assert.ThrowsExactlyAsync<Sc2LaunchException>(
            () => Sc2Launcher.LaunchAsync(options, environment, CancellationToken.None));
    }
}
