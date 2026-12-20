using System.Net;
using System.Text;

namespace AcNET.OAuth;

/// <summary>
/// 브라우저 로그인에서 인가 페이지가 돌려보내는 요청을 이 컴퓨터(loopback)에서 받습니다.
/// </summary>
internal sealed class LoopbackListener : IDisposable
{
    readonly HttpListener listener = new();
    readonly string path;

    LoopbackListener(Uri redirectUri)
    {
        path = TrimSlashes(redirectUri.AbsolutePath);
        // HttpListener 의 prefix 는 '/' 로 끝나야 합니다.
        string prefix = $"{redirectUri.Scheme}://{redirectUri.Authority}/{(path.Length == 0 ? "" : path + "/")}";
        listener.Prefixes.Add(prefix);
    }

    /// <summary>
    /// redirect_uri 가 이 컴퓨터에서 받을 수 있는 주소인지 확인합니다. (http, loopback 호스트, 포트 지정)
    /// </summary>
    public static Uri Validate(string redirectUri, string paramName)
    {
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttp
            || !uri.IsLoopback
            || uri.Fragment.Length > 0
            || uri.Query.Length > 0
            || !HasExplicitPort(redirectUri))
            throw new ArgumentException("브라우저 로그인의 redirect_uri 는 'http://localhost:포트/경로' 처럼 포트가 있는 loopback 주소여야 합니다. (쿼리, 프래그먼트 없이)", paramName);
        return uri;
    }

    static bool HasExplicitPort(string redirectUri)
    {
        // Uri.Port 는 생략된 포트도 80 으로 채우므로 원래 문자열에서 확인합니다.
        int start = redirectUri.IndexOf("://", StringComparison.Ordinal) + 3;
        int end = redirectUri.IndexOf('/', start);
        string authority = end < 0 ? redirectUri[start..] : redirectUri[start..end];
        int colon = authority.LastIndexOf(':');
        return colon > authority.LastIndexOf(']') && colon < authority.Length - 1;
    }

    public static LoopbackListener Start(Uri redirectUri)
    {
        LoopbackListener receiver = new(redirectUri);
        try
        {
            receiver.listener.Start();
        }
        catch
        {
            receiver.Dispose();
            throw;
        }
        return receiver;
    }

    /// <summary>
    /// redirect_uri 경로로 온 다음 요청을 기다립니다. 다른 경로의 요청(favicon 등)에는 404 로 답하고 계속 기다립니다.
    /// </summary>
    public async Task<Callback> WaitAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            HttpListenerContext context;
            using (cancellationToken.Register(static state => ((HttpListener)state!).Stop(), listener))
            {
                try
                {
                    context = await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (Exception) when (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            if (TrimSlashes(context.Request.Url?.AbsolutePath ?? string.Empty) != path)
            {
                await RespondAsync(context, HttpStatusCode.NotFound, "Not Found", "찾을 수 없는 주소입니다.").ConfigureAwait(false);
                continue;
            }
            return new Callback(context, ParseQuery(context.Request.Url?.Query ?? string.Empty));
        }
    }

    public static async Task RespondAsync(HttpListenerContext context, HttpStatusCode status, string title, string message)
    {
        string html = $$"""
            <!DOCTYPE html>
            <html lang="ko">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{WebUtility.HtmlEncode(title)}}</title>
            <style>
            body { font-family: system-ui, -apple-system, "Segoe UI", sans-serif; display: flex; align-items: center; justify-content: center; min-height: 100vh; margin: 0; background: #f5f5f7; color: #1d1d1f; }
            main { text-align: center; padding: 2rem; }
            h1 { font-size: 1.5rem; margin: 0 0 .5rem; }
            p { margin: 0; color: #6e6e73; }
            </style>
            </head>
            <body>
            <main>
            <h1>{{WebUtility.HtmlEncode(title)}}</h1>
            <p>{{WebUtility.HtmlEncode(message)}}</p>
            </main>
            <script>setTimeout(function () { window.close(); }, 1500);</script>
            </body>
            </html>
            """;
        byte[] body = Encoding.UTF8.GetBytes(html);
        try
        {
            HttpListenerResponse response = context.Response;
            response.StatusCode = (int)status;
            response.ContentType = "text/html; charset=utf-8";
            response.ContentLength64 = body.Length;
            response.Headers["Cache-Control"] = "no-store";
            await response.OutputStream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
            response.Close();
        }
        catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException)
        {
            // 브라우저가 먼저 연결을 끊었으면 무시합니다.
        }
    }

    static Dictionary<string, string> ParseQuery(string query)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            string key = Decode(eq < 0 ? pair : pair[..eq]);
            string value = eq < 0 ? string.Empty : Decode(pair[(eq + 1)..]);
            result.TryAdd(key, value);
        }
        return result;

        static string Decode(string s) => Uri.UnescapeDataString(s.Replace('+', ' '));
    }

    static string TrimSlashes(string path) => path.Trim('/');

    public void Dispose() => ((IDisposable)listener).Dispose();

    public sealed record Callback(HttpListenerContext Context, IReadOnlyDictionary<string, string> Query)
    {
        public string? Get(string key) => Query.TryGetValue(key, out string? value) ? value : null;
    }
}
