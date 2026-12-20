using System.Net;
using System.Net.Sockets;
using System.Web;

namespace AcNET.Tests.Infrastructure;

/// <summary>
/// 브라우저 로그인 테스트용 가짜 브라우저입니다. 인가 페이지 주소를 받으면 사용자가 로그인을 마친 것처럼 redirect_uri 로 돌아갑니다.
/// </summary>
public sealed class FakeBrowser(Func<Uri, string> callbackQuery)
{
    public Uri? AuthorizeUrl { get; private set; }
    public Task<(HttpStatusCode Status, string Body)>? Callback { get; private set; }

    /// <summary>
    /// 인가 페이지에서 code 와 state 를 그대로 돌려받은 것처럼 동작합니다.
    /// </summary>
    public static FakeBrowser Approving(string code = "the-code")
        => new(url => $"code={code}&state={Uri.EscapeDataString(HttpUtility.ParseQueryString(url.Query)["state"]!)}");

    public Task Open(Uri url)
    {
        AuthorizeUrl = url;
        string redirect = HttpUtility.ParseQueryString(url.Query)["redirect_uri"]!;
        Callback = GetAsync($"{redirect}?{callbackQuery(url)}");
        return Task.CompletedTask;
    }

    public static async Task<(HttpStatusCode Status, string Body)> GetAsync(string url)
    {
        using HttpClient http = new();
        using HttpResponseMessage response = await http.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public static string FreeRedirectUri(string path = "/callback")
    {
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return $"http://localhost:{port}{path}";
    }
}
