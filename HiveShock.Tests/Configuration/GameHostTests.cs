using HiveShock.Configuration;

namespace HiveShock.Tests.Configuration;

public sealed class GameHostTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData(" localhost ", true)]
    [InlineData("::1", true)]
    [InlineData("192.168.1.50", false)]
    [InlineData("pc-juegos", false)]
    public void Local_hosts_are_recognized(string? host, bool local) =>
        Assert.Equal(local, BridgeOptions.IsLocalHost(host));

    [Fact]
    public void Switching_game_keeps_an_ip_the_user_chose()
    {
        var options = new BridgeOptions { GameHost = "192.168.1.50", GameHostPinned = true };

        options.ApplyProfileEndpoints(new GameProfileInfo { GameHost = "127.0.0.1", GamePort = 45000 }, force: true);

        Assert.Equal("192.168.1.50", options.GameHost);
        Assert.Equal(45000, options.GamePort);
    }

    [Fact]
    public void Without_a_chosen_ip_the_game_profile_decides_the_host()
    {
        var options = new BridgeOptions { GameHost = "127.0.0.1" };

        options.ApplyProfileEndpoints(new GameProfileInfo { GameHost = "10.0.0.7" }, force: true);

        Assert.Equal(OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? "127.0.0.1" : "10.0.0.7", options.GameHost);
    }
}
