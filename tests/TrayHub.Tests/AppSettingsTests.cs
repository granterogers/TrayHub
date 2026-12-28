using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class AppSettingsTests
{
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
