using TradingPlatform.Api.Services;

namespace TradingPlatform.Tests;

public sealed class DigestAuthHelperTests
{
    [Fact]
    public void ParseDigestChallenge_ValidHeader_ExtractsAllFields()
    {
        var header = "Digest realm=\"ActTrader API\", nonce=\"dcd98b7102dd2f0e8b11d0f600bfb0c093\", qop=\"auth\", opaque=\"5ccc069c403ebaf9f0171e9517f40e41\", algorithm=MD5";

        var challenge = DigestAuthHelper.ParseDigestChallenge(header);

        Assert.NotNull(challenge);
        Assert.Equal("ActTrader API", challenge!.Realm);
        Assert.Equal("dcd98b7102dd2f0e8b11d0f600bfb0c093", challenge.Nonce);
        Assert.Equal("auth", challenge.Qop);
        Assert.Equal("5ccc069c403ebaf9f0171e9517f40e41", challenge.Opaque);
        Assert.Equal("MD5", challenge.Algorithm);
    }

    [Fact]
    public void BuildDigestHeader_Rfc2617Vector_MatchesExpectedResponseHash()
    {
        // RFC 2617 Section 3.5 example vector
        var challenge = new DigestAuthHelper.DigestChallenge(
            Realm: "testrealm@host.com",
            Nonce: "dcd98b7102dd2f0e8b11d0f600bfb0c093",
            Qop: "auth",
            Opaque: "5ccc069c403ebaf9f0171e9517f40e41",
            Algorithm: "MD5");

        var header = DigestAuthHelper.BuildDigestHeader(
            challenge,
            username: "Mufasa",
            password: "Circle Of Life",
            method: "GET",
            uriPathAndQuery: "/dir/index.html",
            cnonce: "0a4f113b",
            nc: "00000001");

        Assert.Contains("response=\"6629fae49393a05397450978507c4ef1\"", header);
        Assert.Contains("qop=\"auth\"", header);
        Assert.Contains("nc=00000001", header);
        Assert.Contains("cnonce=\"0a4f113b\"", header);
    }

    [Fact]
    public void ExtractTokenFromResponse_ActTraderSuccessJson_ReturnsResultToken()
    {
        var json = """{"success":true,"message":"token","result":"cW6gzixF"}""";
        var token = ActTraderAuthService.ExtractTokenFromResponse(json);
        Assert.Equal("cW6gzixF", token);
    }

    [Fact]
    public void ExtractTokenFromResponse_FailureJson_ThrowsInvalidOperationException()
    {
        var json = """{"success":false,"message":"Invalid username or password"}""";
        Assert.Throws<InvalidOperationException>(() => ActTraderAuthService.ExtractTokenFromResponse(json));
    }
}
