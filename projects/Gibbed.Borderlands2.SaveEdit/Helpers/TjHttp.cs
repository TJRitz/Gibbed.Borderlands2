using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Gibbed.Borderlands2.SaveEdit
{
    // The editor's one HTTP door (modernization, 1.4.4): replaces
    // WebRequest/WebClient. One static client (per-request clients
    // exhaust sockets), gzip/deflate decompression like the old
    // WebRequest paths, per-request timeout + byte cap, and the
    // same plain-words error strings the callers already show.
    // Every await uses ConfigureAwait(false) so the sync wrappers
    // are safe from any thread, including the UI thread.
    internal static class TjHttp
    {
        private static readonly HttpClient _Client = CreateClient();

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler()
            {
                AutomaticDecompression =
                    DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            var client = new HttpClient(handler);
            client.Timeout = Timeout.InfiniteTimeSpan; // per-request CTS below
            return client;
        }

        internal static async Task<byte[]> GetBytesAsync(
            string url, int maxBytes, int timeoutMs,
            string userAgent, string accept, Action<string> setError)
        {
            try
            {
                using (var cts = new CancellationTokenSource(timeoutMs))
                using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (string.IsNullOrEmpty(userAgent) == false)
                    {
                        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                    }
                    if (string.IsNullOrEmpty(accept) == false)
                    {
                        request.Headers.TryAddWithoutValidation("Accept", accept);
                    }

                    using (var response = await _Client
                        .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                        .ConfigureAwait(false))
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            setError("HTTP " + (int)response.StatusCode);
                            return null;
                        }

                        using (var stream = await response.Content
                            .ReadAsStreamAsync().ConfigureAwait(false))
                        using (var memory = new MemoryStream())
                        {
                            var buffer = new byte[65536];
                            int read;
                            while ((read = await stream.ReadAsync(
                                buffer, 0, buffer.Length, cts.Token)
                                .ConfigureAwait(false)) > 0)
                            {
                                memory.Write(buffer, 0, read);
                                if (memory.Length > maxBytes)
                                {
                                    setError("the response was larger than expected.");
                                    return null;
                                }
                            }

                            return memory.ToArray();
                        }
                    }
                }
            }
            catch (TaskCanceledException)
            {
                setError("The operation has timed out.");
                return null;
            }
            catch (Exception ex)
            {
                setError(ex.Message);
                return null;
            }
        }

        internal static byte[] GetBytes(
            string url, int maxBytes, int timeoutMs,
            string userAgent, string accept, out string error)
        {
            string captured = null;
            var bytes = GetBytesAsync(url, maxBytes, timeoutMs, userAgent, accept,
                e => captured = e).GetAwaiter().GetResult();
            error = captured;
            return bytes;
        }

        internal static string GetText(
            string url, int maxBytes, int timeoutMs,
            string userAgent, string accept, out string error)
        {
            var bytes = GetBytes(url, maxBytes, timeoutMs, userAgent, accept, out error);
            return bytes == null ? null : Encoding.UTF8.GetString(bytes);
        }

        internal static async Task<bool> DownloadFileAsync(
            string url, string path, int timeoutMs, string userAgent)
        {
            try
            {
                using (var cts = new CancellationTokenSource(timeoutMs))
                using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (string.IsNullOrEmpty(userAgent) == false)
                    {
                        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                    }

                    using (var response = await _Client
                        .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                        .ConfigureAwait(false))
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            return false;
                        }

                        using (var stream = await response.Content
                            .ReadAsStreamAsync().ConfigureAwait(false))
                        using (var file = new FileStream(
                            path, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            await stream.CopyToAsync(file, 65536, cts.Token)
                                .ConfigureAwait(false);
                        }

                        return true;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool DownloadFile(
            string url, string path, int timeoutMs, string userAgent)
        {
            return DownloadFileAsync(url, path, timeoutMs, userAgent)
                .GetAwaiter().GetResult();
        }
    }
}
