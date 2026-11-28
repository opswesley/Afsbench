using AfsBench.Core.Hardware;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Tests.Hardware;

namespace AfsBench.Core.Tests.Storage;

public sealed class StoreTests : IDisposable
{
    private readonly AppPaths paths;
    private readonly InventoryStore store;
    private readonly SettingsStore settingsStore;

    public StoreTests()
    {
        paths = new AppPaths(Path.Combine(Path.GetTempPath(), "afsbench-tests", Guid.NewGuid().ToString("N")));
        store = new InventoryStore(paths);
        settingsStore = new SettingsStore(paths);
    }

    public void Dispose()
    {
        if (Directory.Exists(paths.Root))
            Directory.Delete(paths.Root, recursive: true);
    }

    [Fact]
    public void Inventory_RoundTrip()
    {
        store.Save(SampleInventory.Create());
        var loaded = store.Load();
        Assert.NotNull(loaded);
        Assert.Equal(HardwareFingerprint.Compute(SampleInventory.Create()), HardwareFingerprint.Compute(loaded));
        Assert.Equal(new DateOnly(2024, 3, 15), loaded.Board.BiosDate);
    }

    [Fact]
    public void Inventory_Missing_ReturnsNull() => Assert.Null(store.Load());

    [Fact]
    public void Inventory_Corrupted_ReturnsNullAndKeepsCopy()
    {
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.InventoryFile, "{ isso não é json");
        Assert.Null(store.Load());
        Assert.Single(Directory.GetFiles(paths.Root, "inventory.json.corrompido-*"));
        Assert.False(File.Exists(paths.InventoryFile));
    }

    [Fact]
    public void Inventory_ValidJsonMissingMembers_IsQuarantined()
    {
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.InventoryFile, "{}");
        Assert.Null(store.Load());
        Assert.Single(Directory.GetFiles(paths.Root, "inventory.json.corrompido-*"));
    }

    [Fact]
    public void Inventory_NullList_IsQuarantined()
    {
        store.Save(SampleInventory.Create());
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(paths.InventoryFile))!;
        node["Cpus"] = null;
        File.WriteAllText(paths.InventoryFile, node.ToJsonString());
        Assert.Null(store.Load());
    }

    [Fact]
    public void Inventory_LockedFile_ReturnsNullWithoutQuarantine()
    {
        store.Save(SampleInventory.Create());
        using (new FileStream(paths.InventoryFile, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Null(store.Load());
        Assert.Empty(Directory.GetFiles(paths.Root, "inventory.json.corrompido-*"));
        Assert.NotNull(store.Load());
    }

    [Fact]
    public void Settings_LockedFile_ReturnsDefaults()
    {
        var store = new SettingsStore(paths, lockRetries: 0);
        store.Save(new AppSettings { MonitoringIntervalMs = 500 });
        using var _ = new FileStream(paths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(1000, new SettingsStore(paths, lockRetries: 0).Load().MonitoringIntervalMs);
    }

    // Antivírus segurando o arquivo na abertura: a tela recebe os padrões, mas salvar não apaga as configurações da pessoa.
    [Fact]
    public void Settings_LockedAtStart_SaveDoesNotOverwrite()
    {
        new SettingsStore(paths).Save(new AppSettings { MonitoringIntervalMs = 500 });
        var store = new SettingsStore(paths, lockRetries: 0);
        AppSettings seen;
        using (new FileStream(paths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
            seen = store.Load();
        store.Save(seen with { Theme = "claro" });
        Assert.Equal(500, new SettingsStore(paths).Load().MonitoringIntervalMs);
        Assert.Equal(500, store.Load().MonitoringIntervalMs);
    }

    // Antivírus solta o arquivo logo: a leitura espera e pega as configurações certas.
    [Fact]
    public void Settings_BrieflyLocked_WaitsAndReads()
    {
        settingsStore.Save(new AppSettings { MonitoringIntervalMs = 500 });
        var lockFile = new FileStream(paths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None);
        _ = Task.Delay(300).ContinueWith(_ => lockFile.Dispose());
        Assert.Equal(500, settingsStore.Load().MonitoringIntervalMs);
    }

    [Fact]
    public void Inventory_Save_LeavesNoTempFile()
    {
        store.Save(SampleInventory.Create());
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    [Fact]
    public void Settings_OutOfRange_IsClamped()
    {
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.SettingsFile, """{"MonitoringIntervalMs": 5, "Theme": "rosa", "ProtectedComponentIds": null}""");
        var s = settingsStore.Load();
        Assert.Equal(250, s.MonitoringIntervalMs);
        Assert.Equal("escuro", s.Theme);
        Assert.Empty(s.ProtectedComponentIds);
    }

    [Fact]
    public void Settings_TooSlow_IsClamped()
    {
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.SettingsFile, """{"MonitoringIntervalMs": 999999}""");
        Assert.Equal(1000, settingsStore.Load().MonitoringIntervalMs);
    }

    [Fact]
    public void Settings_Corrupted_ReturnsDefaults()
    {
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.SettingsFile, "\0\0\0");
        Assert.Equal(1000, settingsStore.Load().MonitoringIntervalMs);
    }

    [Fact]
    public void Settings_DuplicateAndBlankIds_AreRemoved()
    {
        settingsStore.Save(new AppSettings { ProtectedComponentIds = ["GPU-A", " ", "GPU-A", "GPU-B"] });
        Assert.Equal(["GPU-A", "GPU-B"], settingsStore.Load().ProtectedComponentIds);
    }

    [Fact]
    public void Settings_Missing_ReturnsDefaults()
    {
        var s = settingsStore.Load();
        Assert.Equal(1000, s.MonitoringIntervalMs);
        Assert.Equal("escuro", s.Theme);
    }

    [Fact]
    public void ArquivoCorrompido_VaiParaExtensaoNaoJson_ENaoViraLoop()
    {
        Directory.CreateDirectory(paths.Root);
        var f = paths.SettingsFile;
        File.WriteAllText(f, "{ nao e json");
        settingsStore.Load(); settingsStore.Load();
        Assert.False(File.Exists(f));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f)!, Path.GetFileName(f) + ".corrompido-*"));
    }
}
