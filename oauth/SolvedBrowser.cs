using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AcNET.OAuth;

/// <summary>
/// 시스템 기본 브라우저를 여는 도우미입니다.
/// </summary>
public static class SolvedBrowser
{
    /// <summary>
    /// 주소를 시스템 기본 브라우저로 엽니다. (Windows: 셸 실행, macOS: <c>open</c>, Linux 등: <c>xdg-open</c>)
    /// </summary>
    /// <param name="url">열 주소 (http 또는 https)</param>
    public static void Open(Uri url)
    {
        Guard.NotNull(url);
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("http 또는 https 주소만 열 수 있습니다.", nameof(url));

        ProcessStartInfo start;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            start = new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true };
        }
        else
        {
            start = new ProcessStartInfo(RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "open" : "xdg-open") { UseShellExecute = false };
            start.ArgumentList.Add(url.AbsoluteUri);
        }
        using Process? process = Process.Start(start);
    }
}
