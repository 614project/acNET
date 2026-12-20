using System.Net;
using AcNET.OAuth;

namespace AcNET;

public partial class SolvedAPI
{
    #region OAuth
    /// <summary>
    /// 사용자를 보낼 OAuth 인가 페이지 주소를 만듭니다. (Authorization Code + PKCE S256)
    /// </summary>
    /// <param name="redirectUri">돌아올 주소. Backstage 콘솔에 등록한 주소 중 하나와 정확히 같아야 합니다.</param>
    /// <param name="scopes">요청할 권한 목록 (<see cref="SolvedScope"/>). <see cref="SolvedScope.Profile"/> 은 항상 포함됩니다.</param>
    /// <param name="state">CSRF 방지용 값. 돌아왔을 때 같은지 확인하세요. (<see cref="SolvedPkce.CreateState"/>)</param>
    /// <param name="pkce">이번 인가에 사용할 PKCE 쌍 (<see cref="SolvedPkce.Create"/>). verifier 는 토큰 교환 때까지 보관하세요.</param>
    /// <returns>인가 페이지 주소</returns>
    public Uri GetAuthorizeUrl(string redirectUri, IEnumerable<string> scopes, string state, SolvedPkce pkce)
    {
        Guard.NotNullOrEmpty(redirectUri);
        Guard.NotNull(scopes);
        Guard.NotNullOrEmpty(state);
        Guard.NotNull(pkce);

        string query = new SolvedQuery()
            .Add("response_type", "code")
            .Add("client_id", options.ClientId)
            .Add("redirect_uri", redirectUri)
            .Add("scope", string.Join(' ', scopes.Prepend(SolvedScope.Profile).Distinct(StringComparer.Ordinal)))
            .Add("state", state)
            .Add("code_challenge", pkce.CodeChallenge)
            .Add("code_challenge_method", pkce.CodeChallengeMethod)
            .ToString();
        return new UriBuilder(options.AuthorizeEndpoint) { Query = query[1..] }.Uri;
    }

    /// <summary>
    /// 인가 코드를 토큰으로 교환합니다. (<c>POST /oauth/token</c>, grant_type=authorization_code)
    /// </summary>
    /// <remarks>
    /// 받은 토큰을 사용하려면 <see cref="AccessToken"/> 에 넣거나 <see cref="WithAccessToken"/> 을 사용하세요.
    /// 실패하면 <see cref="SolvedAPIException.ErrorCode"/> 가 <see cref="SolvedErrorCode.InvalidGrant"/> 등 RFC 6749 의 에러 코드가 됩니다.
    /// </remarks>
    /// <param name="code">인가 페이지에서 돌아온 code</param>
    /// <param name="redirectUri">인가 요청 때 보낸 것과 같은 redirect_uri</param>
    /// <param name="codeVerifier">인가 요청 때 사용한 PKCE 의 code verifier</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>토큰</returns>
    public Task<SolvedResult<SolvedToken>> ExchangeCodeAsync(string code, string redirectUri, string codeVerifier, CancellationToken cancellationToken = default)
    {
        Guard.NotNullOrEmpty(code);
        Guard.NotNullOrEmpty(redirectUri);
        Guard.NotNullOrEmpty(codeVerifier);
        return TokenRequestAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["code_verifier"] = codeVerifier,
        }, cancellationToken);
    }

    /// <summary>
    /// 인가 코드를 토큰으로 교환합니다. (<c>POST /oauth/token</c>, grant_type=authorization_code)
    /// </summary>
    /// <param name="code">인가 페이지에서 돌아온 code</param>
    /// <param name="redirectUri">인가 요청 때 보낸 것과 같은 redirect_uri</param>
    /// <param name="pkce">인가 요청 때 사용한 PKCE 쌍</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>토큰</returns>
    public Task<SolvedResult<SolvedToken>> ExchangeCodeAsync(string code, string redirectUri, SolvedPkce pkce, CancellationToken cancellationToken = default)
    {
        Guard.NotNull(pkce);
        return ExchangeCodeAsync(code, redirectUri, pkce.CodeVerifier, cancellationToken);
    }

    /// <summary>
    /// 시스템 브라우저로 solved.ac 로그인 페이지를 열고, 사용자가 인증을 마치면 토큰을 받아옵니다. (데스크톱, 콘솔 앱용)
    /// </summary>
    /// <remarks>
    /// <para>
    /// RFC 8252 (OAuth 2.0 for Native Apps) 의 loopback 방식입니다. 이 컴퓨터의 <paramref name="redirectUri"/> 에서 잠시 요청을 기다리고,
    /// 인가 페이지(<see cref="GetAuthorizeUrl"/>)를 브라우저로 연 뒤, 돌아온 code 를 PKCE 와 함께 토큰으로 교환(<see cref="ExchangeCodeAsync(string, string, SolvedPkce, CancellationToken)"/>)합니다.
    /// state 와 PKCE 는 알아서 만들고 확인합니다. 브라우저에는 완료 페이지가 뜨고, 창을 닫을 수 있으면 잠시 뒤 닫힙니다.
    /// </para>
    /// <para>
    /// <paramref name="redirectUri"/> 는 <c>http://localhost:포트/경로</c> 형식이어야 하며 Backstage 콘솔에 그대로 등록해야 합니다.
    /// (Windows 에서는 관리자 권한 없이 쓸 수 있도록 127.0.0.1 대신 localhost 를 권장합니다.)
    /// </para>
    /// <para>
    /// 토큰 교환에 클라이언트 시크릿이 쓰입니다. 배포하는 앱에 시크릿을 넣으면 사용자가 꺼내볼 수 있다는 점에 주의하세요.
    /// </para>
    /// <para>
    /// 사용자가 로그인하지 않고 브라우저를 닫으면 계속 기다리므로, <paramref name="cancellationToken"/> 에 시간 제한을 걸어주세요.
    /// (예: <c>new CancellationTokenSource(TimeSpan.FromMinutes(5))</c>) 취소하면 <see cref="OperationCanceledException"/> 이 발생합니다.
    /// 사용자가 권한 요청을 거절하면 결과의 예외가 <see cref="SolvedAuthorizationException"/> 이 됩니다.
    /// </para>
    /// </remarks>
    /// <param name="redirectUri">돌아올 주소. 예: <c>http://localhost:5843/callback</c></param>
    /// <param name="scopes">요청할 권한 목록 (<see cref="SolvedScope"/>). <see cref="SolvedScope.Profile"/> 은 항상 포함됩니다.</param>
    /// <param name="openBrowser">인가 페이지 주소를 여는 함수. null 이면 시스템 기본 브라우저(<see cref="SolvedBrowser.Open"/>)로 엽니다.</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>토큰</returns>
    public async Task<SolvedResult<SolvedToken>> SignInWithBrowserAsync(string redirectUri, IEnumerable<string> scopes, Func<Uri, Task>? openBrowser = null, CancellationToken cancellationToken = default)
    {
        Guard.NotNullOrEmpty(redirectUri);
        Guard.NotNull(scopes);
        Uri redirect = LoopbackListener.Validate(redirectUri, nameof(redirectUri));
        cancellationToken.ThrowIfCancellationRequested();

        SolvedPkce pkce = SolvedPkce.Create();
        string state = SolvedPkce.CreateState();
        Uri authorizeUrl = GetAuthorizeUrl(redirectUri, scopes, state, pkce);

        LoopbackListener listener;
        try
        {
            listener = LoopbackListener.Start(redirect);
        }
        catch (Exception e) when (e is HttpListenerException or PlatformNotSupportedException)
        {
            return new(null, e);
        }

        using (listener)
        {
            try
            {
                if (openBrowser is null)
                    SolvedBrowser.Open(authorizeUrl);
                else
                    await openBrowser(authorizeUrl).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return new(null, e);
            }

            while (true)
            {
                LoopbackListener.Callback callback = await listener.WaitAsync(cancellationToken).ConfigureAwait(false);

                // 이번 로그인에서 보낸 state 가 아니면 다른 곳에서 보낸 요청이므로 무시하고 계속 기다립니다.
                if (callback.Get("state") != state)
                {
                    await LoopbackListener.RespondAsync(callback.Context, HttpStatusCode.BadRequest, "잘못된 요청", "이 로그인에서 보낸 요청이 아닙니다.").ConfigureAwait(false);
                    continue;
                }

                string? error = callback.Get("error");
                string? code = callback.Get("code");
                if (error is not null || string.IsNullOrEmpty(code))
                {
                    SolvedAuthorizationException exception = new(error ?? SolvedErrorCode.InvalidRequest, callback.Get("error_description"));
                    await LoopbackListener.RespondAsync(callback.Context, HttpStatusCode.OK, "로그인 실패",
                        exception.Error == SolvedAuthorizationException.AccessDenied ? "권한 요청을 거절했습니다. 이 창을 닫아주세요." : "로그인하지 못했습니다. 이 창을 닫고 다시 시도해주세요.").ConfigureAwait(false);
                    return new(null, exception);
                }

                SolvedResult<SolvedToken> result;
                try
                {
                    result = await ExchangeCodeAsync(code!, redirectUri, pkce, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    await LoopbackListener.RespondAsync(callback.Context, HttpStatusCode.OK, "로그인 취소", "로그인이 취소되었습니다. 이 창을 닫아주세요.").ConfigureAwait(false);
                    throw;
                }

                if (result.IsSuccess)
                    await LoopbackListener.RespondAsync(callback.Context, HttpStatusCode.OK, "로그인 완료", "로그인이 완료되었습니다. 이 창을 닫고 앱으로 돌아가세요.").ConfigureAwait(false);
                else
                    await LoopbackListener.RespondAsync(callback.Context, HttpStatusCode.OK, "로그인 실패", "토큰을 받지 못했습니다. 이 창을 닫고 다시 시도해주세요.").ConfigureAwait(false);
                return result;
            }
        }
    }

    /// <summary>
    /// refresh token 으로 새 토큰을 받습니다. (<c>POST /oauth/token</c>, grant_type=refresh_token)
    /// </summary>
    /// <remarks>
    /// refresh token 은 한 번만 쓸 수 있습니다. 응답의 새 refresh token 을 저장하세요.
    /// 같은 refresh token 을 두 번 쓰면 그 로그인의 모든 토큰이 무효가 됩니다.
    /// </remarks>
    /// <param name="refreshToken">refresh token</param>
    /// <param name="scopes">새 토큰의 권한을 좁히고 싶을 때 지정합니다. null 이면 기존 권한을 유지합니다.</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>새 토큰</returns>
    public Task<SolvedResult<SolvedToken>> RefreshTokenAsync(string refreshToken, IEnumerable<string>? scopes = null, CancellationToken cancellationToken = default)
    {
        Guard.NotNullOrEmpty(refreshToken);
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
        };
        if (scopes is not null)
            form["scope"] = string.Join(' ', scopes);
        return TokenRequestAsync(form, cancellationToken);
    }

    /// <summary>
    /// 토큰을 폐기해서 그 기기에서 사용자를 이 앱에서 로그아웃시킵니다. (<c>POST /oauth/revoke</c>, RFC 7009)
    /// </summary>
    /// <remarks>
    /// access token 과 refresh token 중 무엇을 보내도 같은 로그인의 모든 토큰이 폐기됩니다.
    /// 모르는 토큰이어도 성공으로 응답합니다.
    /// </remarks>
    /// <param name="token">access token 또는 refresh token</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>성공시 true</returns>
    public async Task<SolvedResult<bool>> RevokeTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        Guard.NotNullOrEmpty(token);
        SolvedResult<object> result = await SendAsync<object, object>(
            HttpMethod.Post,
            "oauth/revoke",
            null,
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token }),
            null,
            cancellationToken,
            sendUserToken: false).ConfigureAwait(false);
        return new(result.IsSuccess, result.Exception) { RateLimit = result.RateLimit };
    }

    Task<SolvedResult<SolvedToken>> TokenRequestAsync(Dictionary<string, string> form, CancellationToken cancellationToken)
        => SendAsync<SolvedToken, SolvedToken>(
            HttpMethod.Post,
            "oauth/token",
            null,
            new FormUrlEncodedContent(form),
            static token => token,
            cancellationToken,
            sendUserToken: false);
    #endregion
}
