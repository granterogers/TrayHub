using System.Text.Json;
using System.Text.Json.Nodes;
using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class TravelModeConfigTests
{
    private const string Current = """
        {"version":5,"level":4,"profiles":[{"id":"endurance","name":"Power Saving","settings":{"brightness":{"at_most":45},"wifi_radio":{"set":0},"refresh_rate":{"at_most":48}},
        "external_power":true,"efficient_apps":[]}],"rules":[],"left_click":"settings","auto_update":false,"something_new":{"a":1}}
        """;

    private static PowerOption Get(TravelModeConfig config, PowerOptionKind kind) => config.Options.First(o => o.Kind == kind);

    private static JsonNode Settings(TravelModeConfig config) => JsonNode.Parse(config.ToJson())!["profiles"]![0]!["settings"]!;

    [Fact]
    public void Shows_what_is_ticked_and_by_how_much()
    {
        TravelModeConfig config = TravelModeConfig.Parse(Current)!;
        Assert.Equal((true, "to 45%"), (Get(config, PowerOptionKind.DimScreen).IsTicked, Get(config, PowerOptionKind.DimScreen).Detail));
        Assert.True(Get(config, PowerOptionKind.WifiOff).IsTicked);
        Assert.False(Get(config, PowerOptionKind.BluetoothOff).IsTicked);
        Assert.Equal(Enum.GetValues<PowerOptionKind>(), config.Options.Select(o => o.Kind));
    }

    [Fact]
    public void Changes_one_box_and_keeps_everything_else()
    {
        TravelModeConfig config = TravelModeConfig.Parse(Current)!;
        Assert.True(config.Set(PowerOptionKind.WifiOff, false));
        JsonObject expected = (JsonObject)JsonNode.Parse(Current)!;
        ((JsonObject)expected["profiles"]![0]!["settings"]!).Remove("wifi_radio");
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(config.ToJson())));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_box_can_be_unticked_and_ticked_again_after_saving(PowerOptionKind kind)
    {
        TravelModeConfig config = TravelModeConfig.Parse(null)!;
        foreach (bool on in new[] { false, true, false })
        {
            config.Set(kind, on);
            config = TravelModeConfig.Parse(config.ToJson())!;
            Assert.Equal(on, Get(config, kind).IsTicked);
        }
    }

    public static TheoryData<PowerOptionKind> Kinds => [.. Enum.GetValues<PowerOptionKind>()];

    [Fact]
    public void Ticking_what_is_ticked_keeps_its_amount()
    {
        TravelModeConfig config = TravelModeConfig.Parse(Current)!;
        Assert.False(config.Set(PowerOptionKind.DimScreen, true));
        Assert.Equal(45, (int)Settings(config)["brightness"]!["at_most"]!);
    }

    [Fact]
    public void Without_a_file_it_has_travel_modes_usual_choices() =>
        Assert.Equal([PowerOptionKind.Sleep], TravelModeConfig.Parse(null)!.Options.Where(o => !o.IsTicked).Select(o => o.Kind));

    [Fact]
    public void An_older_file_is_upgraded_so_that_unticked_boxes_stay_unticked()
    {
        string old = Current.Replace("\"version\":5", "\"version\":3").Replace(",\"refresh_rate\":{\"at_most\":48}", ",\"lid_action\":{\"set\":2},\"power_mode\":{\"set\":0}")
            .Replace("\"rules\":[]", "\"rules\":[{\"enabled\":true}]");
        TravelModeConfig config = TravelModeConfig.Parse(old)!;
        Assert.True(Get(config, PowerOptionKind.RefreshRate).IsTicked);
        Assert.True(Get(config, PowerOptionKind.SlowApps).IsTicked);
        Assert.Null(Settings(config)["lid_action"]);
        Assert.Equal(4, (int)Settings(config)["scheduling_policy"]!["set"]!);
        config.Set(PowerOptionKind.RefreshRate, false);
        string saved = config.ToJson();
        Assert.False(Get(TravelModeConfig.Parse(saved)!, PowerOptionKind.RefreshRate).IsTicked);
        Assert.Equal(5, TravelModeConfig.FormatOf(saved));
        Assert.False((bool)JsonNode.Parse(saved)!["rules"]![0]!["enabled"]!);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void Leaves_unknown_formats_alone(int version) => Assert.Null(TravelModeConfig.Parse($"{{\"version\":{version}}}"));

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"version\":5,")]
    public void A_damaged_file_is_an_error(string json) => Assert.ThrowsAny<JsonException>(() => TravelModeConfig.Parse(json));
}
