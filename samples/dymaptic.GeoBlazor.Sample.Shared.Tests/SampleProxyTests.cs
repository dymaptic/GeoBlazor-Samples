using System.Net;
using dymaptic.GeoBlazor.Sample.Server;
using Microsoft.AspNetCore.Http;


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The proxy shares an origin with account and staff sessions, so its allow list, its address checks, and its
///     content-type gate are what stop it from becoming a way to reach this host's own network or to run script on this
///     origin. Each is a pure decision, so each is tested directly rather than through a live request.
/// </summary>
[TestClass]
public class SampleProxyTests
{
    [TestMethod]
    public void OnlyTheListedHostsAreReachable()
    {
        SampleProxyOptions options = new();

        Assert.IsTrue(ServerProxy.IsAllowedHost("dservices1.arcgis.com", options));
        Assert.IsTrue(ServerProxy.IsAllowedHost("DServices1.ArcGIS.com", options));

        Assert.IsFalse(ServerProxy.IsAllowedHost("example.com", options));
        Assert.IsFalse(ServerProxy.IsAllowedHost("dservices1.arcgis.com.example.com", options));
        Assert.IsFalse(ServerProxy.IsAllowedHost("127.0.0.1", options));
    }

    [TestMethod]
    public void AMapResponseTypeIsRelayedAndADocumentTypeIsNot()
    {
        Assert.IsTrue(ServerProxy.IsAllowedContentType("application/json"));
        Assert.IsTrue(ServerProxy.IsAllowedContentType("application/geo+json; charset=utf-8"));
        Assert.IsTrue(ServerProxy.IsAllowedContentType("text/xml"));
        Assert.IsTrue(ServerProxy.IsAllowedContentType("application/gml+xml"));
        Assert.IsTrue(ServerProxy.IsAllowedContentType("image/png"));

        // A WMS may answer with SVG, which renders inertly inside an image element; the sandbox header covers a direct
        // visit. A document type is refused outright, because a sample page never needs one.
        Assert.IsTrue(ServerProxy.IsAllowedContentType("image/svg+xml"));

        Assert.IsFalse(ServerProxy.IsAllowedContentType("text/html"));
        Assert.IsFalse(ServerProxy.IsAllowedContentType("application/xhtml+xml"));
    }

    [TestMethod]
    public void PrivateLoopbackAndLinkLocalAddressesAreRefused()
    {
        string[] blocked =
        [
            "127.0.0.1", "127.255.255.254", "0.0.0.0", "10.1.2.3", "172.16.0.1", "172.31.255.254", "192.168.1.1",
            "169.254.1.1", "100.64.0.1", "168.63.129.16", "224.0.0.1", "::1", "::", "fe80::1", "fec0::1", "fc00::1",
            "fd00::1", "ff02::1", "::ffff:10.0.0.1", "64:ff9b::a00:1", "2002:a00:1::"
        ];

        foreach (string address in blocked)
        {
            Assert.IsTrue(ServerProxy.IsPrivateAddress(IPAddress.Parse(address)), address);
        }
    }

    [TestMethod]
    public void ARelayedResponseIsMarkedAsSandboxedData()
    {
        DefaultHttpContext context = new();

        ServerProxy.ApplyRelayedResponseHeaders(context.Response);

        Assert.AreEqual("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.AreEqual("sandbox; default-src 'none'", context.Response.Headers["Content-Security-Policy"].ToString());
        Assert.AreEqual("inline", context.Response.Headers["Content-Disposition"].ToString());
    }

    [TestMethod]
    public void ARefusedUpstreamIsRecognizedThroughTheSocketWrappers()
    {
        // The socket layer wraps whatever the connect callback throws, so the refusal arrives as an inner exception.
        Exception carrier = new HttpRequestException("wrapped", new ServerProxy.BlockedUpstreamException("refused"));

        Assert.IsTrue(ServerProxy.IsBlockedUpstream(carrier));
        Assert.IsFalse(ServerProxy.IsBlockedUpstream(new HttpRequestException("timed out")));
        Assert.IsFalse(ServerProxy.IsBlockedUpstream(null));
    }

    [TestMethod]
    public void PublicAddressesAreAllowed()
    {
        string[] allowed = ["8.8.8.8", "1.1.1.1", "104.16.0.1", "2606:4700::1111", "2001:4860:4860::8888"];

        foreach (string address in allowed)
        {
            Assert.IsFalse(ServerProxy.IsPrivateAddress(IPAddress.Parse(address)), address);
        }
    }
}
