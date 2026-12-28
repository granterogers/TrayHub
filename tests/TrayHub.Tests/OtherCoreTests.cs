using System.Collections.ObjectModel;
using TrayHub.App.ViewModels;
using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class WifiErrorTests
{
    [Fact]
    public void Codes_match_the_SDK_header_arithmetic()
    {
        Assert.Equal(0x2800Bu, WifiErrors.NetworkNotAvailable);
        Assert.Equal(0x48014u, WifiErrors.PasswordMismatchSuspected);
    }

    [Fact]
    public void A_suspected_wrong_password_says_so() =>
        Assert.Contains("password", WifiErrors.FromReason(WifiErrors.PasswordMismatchSuspected, "Net").Message);

    [Fact]
    public void An_unknown_reason_keeps_its_code_and_offers_settings()
    {
        OperationResult result = WifiErrors.FromReason(12345, "Net");
        Assert.False(result.Succeeded);
        Assert.Equal((12345L, SettingsPage.Wifi), (result.Code, result.Settings));
    }

    [Fact]
    public void Reason_zero_is_success() => Assert.True(WifiErrors.FromReason(0, "Net").Succeeded);
}

public class ListSyncTests
{
    private sealed class Row(string key)
    {
        public string Key { get; } = key;
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("abc", "cab")]
    [InlineData("abc", "bd")]
    [InlineData("", "xyz")]
    [InlineData("abc", "")]
    public void Rows_end_up_matching_and_survivors_are_the_same_objects(string before, string after)
    {
        ObservableCollection<Row> rows = [.. before.Select(c => new Row(c.ToString()))];
        Dictionary<string, Row> original = rows.ToDictionary(r => r.Key);
        ListSync.Apply(rows, [.. after.Select(c => c.ToString())], (r, i) => r.Key == i, i => new Row(i), (_, _) => { });
        Assert.Equal(after, string.Concat(rows.Select(r => r.Key)));
        Assert.All(rows.Where(r => original.ContainsKey(r.Key)), r => Assert.Same(original[r.Key], r));
    }
}

public sealed class SettingsAndLogTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("TrayHubTests").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Settings_round_trip_and_survive_a_damaged_file()
    {
        string path = Path.Combine(_folder, "sub", "settings.json");
        Assert.False(AppSettings.Load(path).StrongestWifi);
        new AppSettings(StrongestWifi: true).Save(path);
        Assert.True(AppSettings.Load(path).StrongestWifi);
        Log.Folder = _folder;
        File.WriteAllText(path, "{ not json");
        Assert.False(AppSettings.Load(path).StrongestWifi);
    }

    [Fact]
    public void Hidden_devices_are_remembered_and_can_be_brought_back()
    {
        string path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, """{"AlsoUseForCalls":false}""");   // A setting that has since gone.
        AppSettings old = AppSettings.Load(path);
        Assert.Equal(80, old.Opacity);
        Assert.False(old.Hides("a"));
        old.WithHidden("a", true).WithHidden("b", true).WithHidden("A", true).Save(path);
        AppSettings saved = AppSettings.Load(path);
        Assert.True(saved.Hides("a") && saved.Hides("b"));
        Assert.Equal(2, saved.Hidden!.Count);
        saved.WithHidden("a", false).Save(path);
        Assert.False(AppSettings.Load(path).Hides("a"));
        Assert.True(AppSettings.Load(path).Hides("b"));
    }

    [Fact]
    public void Custom_names_are_remembered_until_cleared()
    {
        string path = Path.Combine(_folder, "settings.json");
        new AppSettings(Hidden: ["b"]).WithName("a", "Speakers", "  Desk  ").Save(path);
        AppSettings saved = AppSettings.Load(path);
        Assert.Equal("Desk", saved.NameFor("a", "Speakers"));
        Assert.Equal("Other", saved.NameFor("c", "Other"));
        Assert.True(saved.Hides("b"));
        Assert.Equal("Speakers", saved.WithName("a", "Speakers", " ").NameFor("a", "Speakers"));
        Assert.Empty(saved.WithName("a", "Speakers", "Speakers").Names!);
    }

    [Fact]
    public void Headsets_that_take_the_sound_are_remembered()
    {
        string path = Path.Combine(_folder, "settings.json");
        new AppSettings().WithAutoOutput("a", true).WithAutoOutput("b", true).WithAutoOutput("b", false).Save(path);
        AppSettings saved = AppSettings.Load(path);
        Assert.True(saved.TakesOutput("A"));
        Assert.False(saved.TakesOutput("b"));
        Assert.False(saved.Hides("a"));
    }

    [Fact]
    public void Logs_roll_over_and_stay_small()
    {
        Log.Folder = _folder;
        for (int i = 0; i < 1200; i++)
        {
            Log.Info("Test", new string('x', 1000));
        }

        FileInfo[] files = new DirectoryInfo(_folder).GetFiles("*.log");
        Assert.InRange(files.Length, 2, 3);
        Assert.All(files, f => Assert.InRange(f.Length, 1, 300 * 1024));
    }
}

public class SerialWorkerTests
{
    [Fact]
    public async Task Work_runs_in_order_and_one_failure_does_not_stop_the_rest()
    {
        using SerialWorker worker = new("Test");
        List<int> seen = [];
        for (int i = 0; i < 100; i++)
        {
            int n = i;
            worker.Post(() => seen.Add(n));
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => worker.Run<int>(() => throw new InvalidOperationException()));
        Assert.Equal(100, await worker.Run(() => seen.Count));
        Assert.Equal(Enumerable.Range(0, 100), seen);
    }
}
