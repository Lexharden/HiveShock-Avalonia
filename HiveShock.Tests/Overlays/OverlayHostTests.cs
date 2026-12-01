using System.Net;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

public sealed class OverlayHostTests
{
    [Theory]
    [InlineData("hiveshock.yafel.dev", "hiveshock.yafel.dev")]
    [InlineData("  HiveShock.Yafel.DEV.  ", "hiveshock.yafel.dev")]
    [InlineData("https://hiveshock.yafel.dev/overlay/twitch?k=1", "hiveshock.yafel.dev")]
    [InlineData("http://hiveshock.yafel.dev:7878", "hiveshock.yafel.dev")]
    [InlineData("user@overlays.ejemplo.com", "overlays.ejemplo.com")]
    [InlineData("localhost", "localhost")]
    [InlineData("mi-dominio.com", "mi-dominio.com")]
    public void Keeps_only_the_host_name(string given, string expected) =>
        Assert.Equal(expected, OverlayHost.Normalize(given));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("127.0.0.1")]
    [InlineData("192.168.1.20")]
    [InlineData("sinpunto")]
    [InlineData("-malo.com")]
    [InlineData("mal_dominio.com")]
    [InlineData("dos..puntos.com")]
    [InlineData("con espacio.com")]
    public void Rejects_what_is_not_a_domain(string? given) => Assert.Equal("", OverlayHost.Normalize(given));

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
    public void Urls_use_the_custom_domain_and_keep_port_and_key()
    {
        using var server = new WebOverlayServer();
        Assert.True(server.Start(0, allowLan: false, token: null));
        Assert.Equal($"http://hiveshock.yafel.dev:{server.Port}/overlay/twitch", server.UrlFor("twitch", "hiveshock.yafel.dev"));
    }
}
