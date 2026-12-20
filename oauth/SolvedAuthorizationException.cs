namespace AcNET.OAuth;

/// <summary>
/// 브라우저 로그인(<see cref="SolvedAPI.SignInWithBrowserAsync"/>)에서 인가 페이지가 코드 대신 에러를 돌려줬을 때의 예외입니다.
/// </summary>
/// <remarks>
/// 사용자가 권한 요청을 거절하면 <see cref="Error"/> 가 <c>access_denied</c> 가 됩니다. (RFC 6749 §4.1.2.1)
/// 토큰 교환 단계의 실패는 이 예외가 아니라 <see cref="SolvedAPIException"/> 입니다.
/// </remarks>
public sealed class SolvedAuthorizationException : Exception
{
    /// <summary>
    /// 사용자가 권한 요청을 거절했을 때의 에러 코드입니다.
    /// </summary>
    public const string AccessDenied = "access_denied";

    /// <summary>
    /// 인가 페이지가 돌려준 에러 코드입니다. (<c>error</c>)
    /// </summary>
    public string Error { get; }
    /// <summary>
    /// 인가 페이지가 돌려준 에러 설명입니다. (<c>error_description</c>)
    /// </summary>
    public string? ErrorDescription { get; }

    /// <summary>
    /// 예외를 만듭니다.
    /// </summary>
    /// <param name="error">에러 코드</param>
    /// <param name="errorDescription">에러 설명</param>
    public SolvedAuthorizationException(string error, string? errorDescription = null)
        : base(errorDescription is null ? $"OAuth 인가 실패: {error}" : $"OAuth 인가 실패: {error} ({errorDescription})")
    {
        Error = error;
        ErrorDescription = errorDescription;
    }
}
