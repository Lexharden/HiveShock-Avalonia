using System.Net;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

public sealed class OverlayHostTests
{
    [Fact]
    public void The_domain_is_the_same_for_everyone() => Assert.Equal("hiveshock.yafel.dev", OverlayHost.Domain);

    [Fact]
    public void Loopback_is_this_machine()
    {
        Assert.True(OverlayHost.IsThisMachine(IPAddress.Loopback));
        Assert.True(OverlayHost.IsThisMachine(IPAddress.IPv6Loopback));
        Assert.False(OverlayHost.IsThisMachine(IPAddress.Parse("8.8.8.8")));
    }

    [Fact]
    public async Task Localhost_resolves_to_this_machine()
    {
        var (result, addresses) = await OverlayHost.CheckAsync("localhost");
        Assert.Equal(OverlayHost.Check.ThisMachine, result);
        Assert.NotEmpty(addresses);
    }

    [Fact]
    public async Task An_unknown_domain_is_not_found()
    {
        var (result, _) = await OverlayHost.CheckAsync("no-existe-" + Guid.NewGuid().ToString("N") + ".invalid");
        Assert.Equal(OverlayHost.Check.NotFound, result);
    }

    [Fact]
    public void Urls_use_the_domain_and_keep_the_port()
    {
        using var server = new WebOverlayServer();
        Assert.True(server.Start(0, allowLan: false, token: null));
        Assert.Equal($"http://{OverlayHost.Domain}:{server.Port}/overlay/twitch", server.UrlFor("twitch", OverlayHost.Domain));
    }
}
