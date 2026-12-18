using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Games;

public sealed class LaunchProfileTests
{
    private static readonly LaunchProfile Full = new() { WinMode = "borderless", Res = "1920x1080", Hz = 144, Extra = "-novid" };

    [Fact]
    public void Build_WritesArgsTheEngineWay()
    {
        Assert.Equal("-windowed -noborder -w 1920 -h 1080 -freq 144 -novid", LaunchArgs.Build(Full, "source"));
        Assert.Equal("-popupwindow -screen-width 1920 -screen-height 1080 -novid", LaunchArgs.Build(Full, "unity"));
        Assert.Equal("-windowed -ResX=1920 -ResY=1080 -novid", LaunchArgs.Build(Full, "unreal"));
        Assert.Equal("", LaunchArgs.Build(new LaunchProfile(), "source"));
    }

    [Theory]
    [InlineData("-novid  +fps_max 0", "-novid +fps_max 0")]
    [InlineData("-ResX=1920 -exec:autoexec.cfg", "-ResX=1920 -exec:autoexec.cfg")]
    [InlineData("-novid & del C:\\x", null)]
    [InlineData("\"-a\" | calc", null)]
    [InlineData("%TEMP%", null)]
    [InlineData("-a\n-b", null)]
    public void SafeExtra_OnlyGameOptions(string extra, string? expected) => Assert.Equal(expected, LaunchProfile.SafeExtra(extra));

    [Fact]
    public void Normalize_FixesBadValues_AndKeepsOnlyExeHelpers()
    {
        var p = new LaunchProfile
        {
            Priority = "realtime", WinMode = "x", Res = "99999x1", Hz = 9000, Style = "?", Extra = "a & b",
            Helpers = [new(@"C:\OBS\obs64.exe"), new(@"c:\obs\OBS64.EXE"), new(@"C:\x\script.bat"), new("  ")],
        }.Normalize();
        Assert.Equal(("normal", "default", "default", 0, "auto", ""), (p.Priority, p.WinMode, p.Res, p.Hz, p.Style, p.Extra));
        Assert.Single(p.Helpers);
        Assert.True(new LaunchProfile { Style = "unity" }.IsDefault); // a engine sozinha não muda nada
        Assert.False(Full.IsDefault);
        Assert.False(new LaunchProfile { Helpers = [new(@"C:\Discord\Discord.exe")] }.IsDefault);
    }

    [Fact]
    public void SteamGetsArgsByRunUri_OtherStoresDoNot()
    {
        Assert.Equal("steam://run/730//-novid%20-high/", LaunchArgs.SteamRunUri("steam://rungameid/730", "-novid -high"));
        Assert.Equal("steam://rungameid/730", LaunchArgs.SteamRunUri("steam://rungameid/730", ""));
        Assert.Null(LaunchArgs.SteamRunUri("com.epicgames.launcher://apps/x?action=launch", "-novid"));
        Assert.Null(LaunchArgs.SteamRunUri("steam://rungameid/730/../x", "-novid"));
    }

    [Fact]
    public void CompatFlags_AddsAndRemovesOnlyOurFlag()
    {
        Assert.Equal("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", LaunchArgs.CompatFlags(null, true));
        Assert.Equal("~ RUNASADMIN DISABLEDXMAXIMIZEDWINDOWEDMODE", LaunchArgs.CompatFlags("~ RUNASADMIN", true));
        Assert.Equal("~ RUNASADMIN", LaunchArgs.CompatFlags("~ RUNASADMIN DISABLEDXMAXIMIZEDWINDOWEDMODE", false));
        Assert.Null(LaunchArgs.CompatFlags("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", false));
    }

    [Fact]
    public void GuessStyle_ByGameFolder()
    {
        Assert.Equal("unity", LaunchArgs.GuessStyle(["Hollow Knight.exe", "UnityPlayer.dll"]));
        Assert.Equal("unreal", LaunchArgs.GuessStyle(["Fortnite.exe", @"FortniteGame\Binaries\Win64\FortniteClient.exe"]));
        Assert.Equal("source", LaunchArgs.GuessStyle([@"game\bin\win64\cs2.exe"]));
        Assert.Equal("generic", LaunchArgs.GuessStyle(["Game.exe", "data.bin"]));
        Assert.Empty(LaunchArgs.GroupsFor("generic"));
        Assert.Contains(LaunchArgs.GroupsFor("unity"), g => g.Title == "Unity");
        Assert.DoesNotContain(LaunchArgs.GroupsFor("unity"), g => g.Title.StartsWith("Valve"));
    }

    [Fact]
    public void Presets_DoNotRepeat() =>
        Assert.Equal("-novid -high", LaunchArgs.AddToken(LaunchArgs.AddToken("-novid", "-high"), "-HIGH"));

    [Fact]
    public void Settings_KeepProfiles_DropDefaults_AndSurviveTheFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "afsbench-launch", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(new AppPaths(root));
            store.Save(new AppSettings
            {
                LaunchProfiles = new Dictionary<string, LaunchProfile>
                {
                    ["steam://rungameid/730"] = Full with { Priority = "high", Helpers = [new(@"C:\OBS\obs64.exe", false)] },
                    ["steam://rungameid/570"] = new(),
                },
            }.Normalize());
            var back = store.Load().LaunchProfiles;
            var p = Assert.Single(back).Value;
            Assert.Equal(("high", "-novid", 144), (p.Priority, p.Extra, p.Hz));
            Assert.False(Assert.Single(p.Helpers).CloseWithGame);
            Assert.True(back.ContainsKey("STEAM://RUNGAMEID/730"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void AddToken_DoesNotAddVulkanTwice()
    {
        Assert.Equal("-force-vulkan", LaunchArgs.AddToken("-force-vulkan", "-vulkan"));
        Assert.Equal("-novid -vulkan", LaunchArgs.AddToken("-novid -vulkan", "-force-vulkan"));
    }
}
