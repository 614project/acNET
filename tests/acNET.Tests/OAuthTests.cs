using System.Net;
using System.Web;
using AcNET.OAuth;
using AcNET.Tests.Infrastructure;

namespace AcNET.Tests;

public class OAuthTests
{
    const string TokenJson = """{ "access_token": "at", "token_type": "Bearer", "expires_in": 3600, "refresh_token": "rt", "scope": "profile solves offline.access" }""";

    [Fact]
    public void Pkce_matches_the_rfc_7636_test_vector()
    {
        SolvedPkce pkce = SolvedPkce.FromVerifier("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk");
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", pkce.CodeChallenge);
        Assert.Equal("S256", pkce.CodeChallengeMethod);
    }

    [Fact]
    public void Created_pkce_and_state_are_random_and_valid()
    {
        SolvedPkce a = SolvedPkce.Create(), b = SolvedPkce.Create();
        Assert.Equal(43, a.CodeVerifier.Length);
        Assert.NotEqual(a.CodeVerifier, b.CodeVerifier);
        Assert.Equal(a.CodeChallenge, SolvedPkce.FromVerifier(a.CodeVerifier).CodeChallenge);
        Assert.NotEqual(SolvedPkce.CreateState(), SolvedPkce.CreateState());
        Assert.Throws<ArgumentException>(() => SolvedPkce.FromVerifier("too-short"));
        Assert.Throws<ArgumentException>(() => SolvedPkce.FromVerifier(new string('a', 42) + "!"));
    }

    [Fact]
    public void Builds_the_authorize_url()
    {
        using SolvedAPI api = new("my-client", "secret");
        SolvedPkce pkce = SolvedPkce.FromVerifier("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk");

        Uri url = api.GetAuthorizeUrl("https://example.com/callback?x=1", [SolvedScope.Solves, SolvedScope.Profile, SolvedScope.OfflineAccess], "state-123", pkce);

        Assert.Equal("https://solved.ac/oauth/authorize", url.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(url.Query);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("my-client", query["client_id"]);
        Assert.Equal("https://example.com/callback?x=1", query["redirect_uri"]);
        Assert.Equal("profile solves offline.access", query["scope"]);
        Assert.Equal("state-123", query["state"]);
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", query["code_challenge"]);
        Assert.Equal("S256", query["code_challenge_method"]);
    }

    [Fact]
    public async Task Exchanges_a_code_with_app_credentials_only()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient(accessToken: "should-not-be-sent");

        DateTimeOffset before = DateTimeOffset.UtcNow;
        SolvedToken token = (await api.ExchangeCodeAsync("the-code", "https://example.com/cb", "the-verifier")).GetResultOrThrow();

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://solved.ac/api/v4/oauth/token", request.Uri.ToString());
        Assert.Equal("application/x-www-form-urlencoded", request.ContentType);
        Assert.False(request.Headers.ContainsKey("authorization"));
        Assert.Equal("client-id", request.Headers["x-client-id"]);
        var form = HttpUtility.ParseQueryString(request.Body!);
        Assert.Equal("authorization_code", form["grant_type"]);
        Assert.Equal("the-code", form["code"]);
        Assert.Equal("https://example.com/cb", form["redirect_uri"]);
        Assert.Equal("the-verifier", form["code_verifier"]);

        Assert.Equal("at", token.AccessToken);
        Assert.Equal("rt", token.RefreshToken);
        Assert.Equal(["profile", "solves", "offline.access"], token.Scopes);
        Assert.True(token.HasScope(SolvedScope.Solves));
        Assert.False(token.HasScope(SolvedScope.Wallet));
        Assert.InRange(token.ExpiresAt, before.AddSeconds(3599), DateTimeOffset.UtcNow.AddSeconds(3601));
        Assert.DoesNotContain("at", token.ToString().Replace("ExpiresAt", "").Replace("HasRefreshToken", ""));
        Assert.Contains("\"access_token\":\"at\"", token.ToJson());
    }

    [Fact]
    public async Task Refreshes_with_optional_narrower_scope()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient();

        await api.RefreshTokenAsync("old-refresh");
        await api.RefreshTokenAsync("old-refresh", [SolvedScope.Profile]);

        var first = HttpUtility.ParseQueryString(handler.Requests[0].Body!);
        Assert.Equal("refresh_token", first["grant_type"]);
        Assert.Equal("old-refresh", first["refresh_token"]);
        Assert.Null(first["scope"]);
        Assert.Equal("profile", HttpUtility.ParseQueryString(handler.Requests[1].Body!)["scope"]);
    }

    [Fact]
    public async Task Revokes_a_token()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, "{}");
        using SolvedAPI api = handler.CreateClient(accessToken: "at");

        var result = await api.RevokeTokenAsync("at");

        Assert.True(result.GetResultOrThrow());
        Assert.Equal("https://solved.ac/api/v4/oauth/revoke", handler.Requests[0].Uri.ToString());
        Assert.Equal("token=at", handler.Requests[0].Body);
        Assert.False(handler.Requests[0].Headers.ContainsKey("authorization"));
    }

    [Fact]
    public async Task Browser_sign_in_receives_the_code_on_loopback_and_exchanges_it_with_pkce()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient();
        string redirect = FakeBrowser.FreeRedirectUri();
        FakeBrowser browser = FakeBrowser.Approving("browser-code");

        SolvedToken token = (await api.SignInWithBrowserAsync(redirect, [SolvedScope.Solves], browser.Open)).GetResultOrThrow();

        Assert.Equal("at", token.AccessToken);
        var authorize = HttpUtility.ParseQueryString(browser.AuthorizeUrl!.Query);
        Assert.Equal(redirect, authorize["redirect_uri"]);
        Assert.Equal("profile solves", authorize["scope"]);
        Assert.Equal("S256", authorize["code_challenge_method"]);

        var form = HttpUtility.ParseQueryString(Assert.Single(handler.Requests).Body!);
        Assert.Equal("authorization_code", form["grant_type"]);
        Assert.Equal("browser-code", form["code"]);
        Assert.Equal(redirect, form["redirect_uri"]);
        Assert.Equal(authorize["code_challenge"], SolvedPkce.FromVerifier(form["code_verifier"]!).CodeChallenge);

        var page = await browser.Callback!;
        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Contains("로그인 완료", page.Body);
    }

    [Fact]
    public async Task Browser_sign_in_ignores_other_paths_and_wrong_state()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient();
        string redirect = FakeBrowser.FreeRedirectUri("/auth/done");
        (HttpStatusCode Status, string Body) favicon = default, forged = default;

        FakeBrowser browser = FakeBrowser.Approving();
        Task? visits = null;

        // 로그인을 기다리는 동안 들어오는 요청들이므로 브라우저를 여는 함수는 기다리지 않고 바로 돌아옵니다.
        var result = await api.SignInWithBrowserAsync(redirect, [], url =>
        {
            visits = Task.Run(async () =>
            {
                favicon = await FakeBrowser.GetAsync($"http://{new Uri(redirect).Authority}/favicon.ico");
                forged = await FakeBrowser.GetAsync($"{redirect}?code=evil&state=not-mine");
                await browser.Open(url);
            });
            return Task.CompletedTask;
        });
        await visits!;

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.NotFound, favicon.Status);
        Assert.Equal(HttpStatusCode.BadRequest, forged.Status);
        Assert.Equal("the-code", HttpUtility.ParseQueryString(Assert.Single(handler.Requests).Body!)["code"]);
    }

    [Fact]
    public async Task Browser_sign_in_reports_a_denied_authorization()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient();
        FakeBrowser browser = new(url => $"error=access_denied&error_description=user+said+no&state={HttpUtility.ParseQueryString(url.Query)["state"]}");

        var result = await api.SignInWithBrowserAsync(FakeBrowser.FreeRedirectUri(), [], browser.Open);

        var exception = Assert.IsType<SolvedAuthorizationException>(result.Exception);
        Assert.Equal(SolvedAuthorizationException.AccessDenied, exception.Error);
        Assert.Equal("user said no", exception.ErrorDescription);
        Assert.Empty(handler.Requests);
        Assert.Contains("거절", (await browser.Callback!).Body);
    }

    [Fact]
    public async Task Browser_sign_in_reports_a_failed_exchange_to_the_browser()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.BadRequest, """{ "error": "invalid_grant" }""");
        using SolvedAPI api = handler.CreateClient();
        FakeBrowser browser = FakeBrowser.Approving();

        var result = await api.SignInWithBrowserAsync(FakeBrowser.FreeRedirectUri(), [], browser.Open);

        Assert.Equal(SolvedErrorCode.InvalidGrant, result.APIException!.ErrorCode);
        Assert.Contains("로그인 실패", (await browser.Callback!).Body);
    }

    [Fact]
    public async Task Browser_sign_in_can_be_cancelled_while_waiting()
    {
        using SolvedAPI api = StubHandler.Json(HttpStatusCode.OK, TokenJson).CreateClient();
        using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => api.SignInWithBrowserAsync(FakeBrowser.FreeRedirectUri(), [], _ => Task.CompletedTask, cts.Token));
    }

    [Fact]
    public async Task Browser_sign_in_reports_a_failed_browser_launch()
    {
        using SolvedAPI api = StubHandler.Json(HttpStatusCode.OK, TokenJson).CreateClient();

        var result = await api.SignInWithBrowserAsync(FakeBrowser.FreeRedirectUri(), [], _ => throw new InvalidOperationException("no browser"));

        Assert.IsType<InvalidOperationException>(result.Exception);
    }

    [Theory]
    [InlineData("https://localhost:5000/callback")]
    [InlineData("http://example.com:5000/callback")]
    [InlineData("http://localhost/callback")]
    [InlineData("http://localhost:5000/callback?x=1")]
    [InlineData("http://localhost:5000/callback#x")]
    [InlineData("not a url")]
    public async Task Browser_sign_in_requires_a_loopback_redirect_with_a_port(string redirect)
    {
        using SolvedAPI api = StubHandler.Json(HttpStatusCode.OK, TokenJson).CreateClient();
        await Assert.ThrowsAsync<ArgumentException>(() => api.SignInWithBrowserAsync(redirect, [], _ => Task.CompletedTask));
    }

    [Fact]
    public async Task Browser_sign_in_accepts_127_0_0_1_and_a_root_path()
    {
        StubHandler handler = StubHandler.Json(HttpStatusCode.OK, TokenJson);
        using SolvedAPI api = handler.CreateClient();
        string redirect = FakeBrowser.FreeRedirectUri("/").Replace("localhost", "127.0.0.1");

        var result = await api.SignInWithBrowserAsync(redirect, [], FakeBrowser.Approving().Open);

        Assert.True(result.IsSuccess);
    }
}
