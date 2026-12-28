using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class AppSettingsTests
{
    [Fact]
    public void A_network_can_share_a_name_with_a_device_and_be_renamed_alone()
    {
        string key = AppSettings.WifiKey("Desk");
        AppSettings settings = new AppSettings().WithName(key, "Desk", "Home");
        Assert.Equal("Home", settings.NameFor(key, "Desk"));
        Assert.Equal("Desk", settings.NameFor("Desk", "Desk"));
        Assert.Equal("Desk", settings.WithName(key, "Desk", "").NameFor(key, "Desk"));
    }

    [Fact]
    public void Live_levels_are_on_until_turned_off_and_that_is_remembered()
    {
        string path = Path.Combine(Path.GetTempPath(), $"trayhub-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"Opacity":63}""");   // Saved by a version without the switch.
            AppSettings old = AppSettings.Load(path);
            Assert.True(old.LiveLevels);
            (old with { LiveLevels = false }).Save(path);
            Assert.Equal((false, 63), (AppSettings.Load(path).LiveLevels, AppSettings.Load(path).Opacity));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
