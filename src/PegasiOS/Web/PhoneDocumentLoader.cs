// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using Cosmos.Network.Http;
using Meziantou.Framework.WebPlatform.Dom;
using PegasiOS.Network;

namespace PegasiOS.Web;

/// <summary>
/// What a web page downloads its documents, styles, scripts and images with: the phone's
/// network, through Cosmos's HTTP client. That client follows no redirect, decodes no
/// compressed body and lists no header it was not asked for, so this does the three: it
/// follows a redirect as the page asks, decodes gzip, deflate and Brotli, and gives the page
/// the headers a page reads.
/// <para>
/// The downloads are made one after the other on a thread of the loader's own, which it starts
/// at the first one. Neither the shell nor the page waits for one: the page's other tasks go on,
/// and the engine queues the task that takes a download once it is whole. The engine's cookie
/// jar, which a download reads and fills, takes calls from any thread.
/// </para>
/// </summary>
internal sealed class PhoneDocumentLoader : DocumentLoader
{
    private const int MaxRedirects = 20;

    /// <summary>The stack of the download thread, as large as the boot stack downloads ran on before.</summary>
    private const int StackBytes = 1024 * 1024;

    /// <summary>
    /// How long the download thread waits for a download before it looks again: a download asked
    /// for wakes it at once, and this bounds a wake that was missed.
    /// </summary>
    private const int IdleMilliseconds = 100;

    /// <summary>The largest body a page is given, decoded: a bigger one is not loaded.</summary>
    private const int MaxBodyBytes = 32 * 1024 * 1024;

    private const int CopyBytes = 16 * 1024;

    /// <summary>
    /// The headers of an answer a page is given, when the server sends them. Cosmos's client
    /// only answers for a header it is asked by name.
    /// </summary>
    private static readonly string[] s_answerHeaders =
    [
        "Content-Type", "Content-Language", "Content-Disposition", "Content-Location",
        "Content-Security-Policy", "Content-Security-Policy-Report-Only", "Cache-Control",
        "Expires", "Last-Modified", "ETag", "Date", "Age", "Vary", "Location", "Refresh",
        "Link", "Referrer-Policy", "X-Frame-Options", "X-Content-Type-Options",
        "Access-Control-Allow-Origin", "Access-Control-Allow-Credentials",
        "Access-Control-Allow-Headers", "Access-Control-Allow-Methods",
        "Access-Control-Expose-Headers", "Timing-Allow-Origin", "Cross-Origin-Resource-Policy",
        "Cross-Origin-Opener-Policy", "Cross-Origin-Embedder-Policy", "Permissions-Policy",
        "Strict-Transport-Security", "Accept-CH", "Server", "Set-Cookie"
    ];

    private readonly INetwork _network;
    private readonly string _userAgent;
    private readonly Action<string> _log;
    private readonly object _gate = new();

    /// <summary>The downloads asked for and not started, in the order they were. Under the lock.</summary>
    private readonly List<PendingDownload> _waiting = [];

    private Thread? _thread;
    private volatile bool _stopping;
    private int _requests;
    private long _receivedBytes;

    /// <summary>How many downloads were made, redirects counted.</summary>
    public int Requests => Volatile.Read(ref _requests);

    /// <summary>How many bytes came over the network, before they were decoded.</summary>
    public long ReceivedBytes => Interlocked.Read(ref _receivedBytes);

    /// <summary>Called on the download thread once a download was handed to the page: the page may sleep, waiting for it.</summary>
    public Action? Downloaded { get; set; }

    /// <param name="network">The phone's network.</param>
    /// <param name="userAgent">What the server is told the browser is, when the page does not say.</param>
    /// <param name="log">Takes a line for each download that failed, from the download thread.</param>
    public PhoneDocumentLoader(INetwork network, string userAgent, Action<string> log)
    {
        _network = network;
        _userAgent = userAgent;
        _log = log;
    }

    public override ValueTask<DocumentResource?> LoadAsync(DocumentRequest request, CancellationToken cancellationToken)
    {
        PendingDownload download = new(request, cancellationToken);
        lock (_gate)
        {
            if (_stopping)
            {
                return ValueTask.FromResult<DocumentResource?>(null);
            }

            _waiting.Add(download);
            if (_thread is null)
            {
                _thread = new Thread(Run, StackBytes);
                _thread.Start();
            }

            Monitor.Pulse(_gate);
        }

        return new ValueTask<DocumentResource?>(download.Done.Task);
    }

    /// <summary>Ends the download thread once the download it makes is whole: the ones that wait get nothing.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stopping = true;
            Monitor.Pulse(_gate);
        }
    }

    private static bool IsRedirect(int status)
    {
        return status is 301 or 302 or 303 or 307 or 308;
    }

    private static string AcceptFor(RequestDestination destination)
    {
        return destination switch
        {
            RequestDestination.Style => "text/css,*/*;q=0.1",
            RequestDestination.Image => "image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8",
            RequestDestination.Script or RequestDestination.Font => "*/*",
            RequestDestination.Json => "application/json,*/*;q=0.5",
            _ => "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8"
        };
    }

    private static string? ContentEncoding(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues("Content-Encoding", out IEnumerable<string> values) ? First(values)?.Trim().ToLowerInvariant() : null;
    }

    private static string? First(IEnumerable<string> values)
    {
        foreach (string value in values)
        {
            return value;
        }

        return null;
    }

    /// <summary>
    /// The values of a header. Cosmos's client cuts a header's value at every comma, and the
    /// date of a cookie has one (<c>expires=Mon, 14 Dec 2026</c>): such a piece is put back.
    /// </summary>
    private static List<string> Values(HttpResponseMessage response, string name)
    {
        List<string> values = [];
        if (!response.Headers.TryGetValues(name, out IEnumerable<string> found))
        {
            return values;
        }

        foreach (string value in found)
        {
            int last = values.Count - 1;
            if (last >= 0 && EndsWithDay(values[last]))
            {
                values[last] = $"{values[last]},{value}";
            }
            else
            {
                values.Add(value.Trim());
            }
        }

        return values;
    }

    private static bool EndsWithDay(string value)
    {
        int equals = value.LastIndexOf('=');
        return equals >= 7
            && value.Length - equals - 1 == 3
            && value.AsSpan(equals - 7, 7).Equals("expires", StringComparison.OrdinalIgnoreCase);
    }

    private void Run()
    {
        while (!_stopping)
        {
            if (!TryTake(out PendingDownload? next))
            {
                continue;
            }

            // The engine's continuation runs here, on this thread: it queues a task of the page.
            next.Done.SetResult(next.Cancel.IsCancellationRequested ? null : TryLoad(next.Request));
            Downloaded?.Invoke();
        }

        List<PendingDownload> left;
        lock (_gate)
        {
            left = [.. _waiting];
            _waiting.Clear();
        }

        foreach (PendingDownload download in left)
        {
            download.Done.SetResult(null);
        }
    }

    /// <summary>The next download, once one is asked for; none after a wait that ended empty.</summary>
    private bool TryTake([NotNullWhen(true)] out PendingDownload? next)
    {
        lock (_gate)
        {
            if (_waiting.Count == 0 && !_stopping)
            {
                Monitor.Wait(_gate, IdleMilliseconds);
            }

            if (_waiting.Count == 0 || _stopping)
            {
                next = null;
                return false;
            }

            next = _waiting[0];
            _waiting.RemoveAt(0);
            return true;
        }
    }

    /// <summary>A download, or nothing when it failed in a way <see cref="Load"/> does not expect: the thread goes on to the next.</summary>
    private DocumentResource? TryLoad(DocumentRequest request)
    {
        try
        {
            return Load(request);
        }
        catch (Exception ex)
        {
            _log($"{request.Url}: {Innermost(ex)}");
            return null;
        }
    }

    private DocumentResource? Load(DocumentRequest request)
    {
        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out Uri? url) || (url.Scheme != "http" && url.Scheme != "https"))
        {
            return null;
        }

        HttpClient? client = _network.OpenClient();
        if (client is null)
        {
            _log($"{url}: no network");
            return null;
        }

        // A page asks the same servers for many files: the connection stays open for the next
        // one, which Cosmos's client then takes from its pool. Its HttpClient asks the server to
        // close each one after the answer, and every file then cost a TCP and a TLS handshake:
        // Google's page opened 44 connections for 44 files.
        client.DefaultRequestHeaders.ConnectionClose = false;

        try
        {
            return Follow(client, request, url);
        }
        finally
        {
            client.Dispose();
        }
    }

    private DocumentResource? Follow(HttpClient client, DocumentRequest request, Uri url)
    {
        List<string> redirects = [];
        List<string> previous = [.. request.RedirectUrls];
        for (int redirect = 0; redirect <= MaxRedirects; redirect++)
        {
            HttpResponseMessage? response = Send(client, request, url, redirect, previous);
            if (response is null)
            {
                return null;
            }

            int status = (int)response.StatusCode;
            if (request.IncludeCredentials)
            {
                List<string> cookies = Values(response, "Set-Cookie");
                if (cookies.Count > 0)
                {
                    request.StoreCookies(cookies, url.AbsoluteUri, previous);
                }
            }

            if (!request.FollowRedirects || !IsRedirect(status) || !response.Headers.TryGetValues("Location", out IEnumerable<string> location))
            {
                return Answer(response, url, redirects);
            }

            response.Dispose();
            if (redirect > 0)
            {
                redirects.Add(url.AbsoluteUri);
            }

            previous.Add(url.AbsoluteUri);
            url = new Uri(url, First(location) ?? string.Empty);
        }

        _log($"{request.Url}: more than {MaxRedirects} redirects");
        return null;
    }

    private HttpResponseMessage? Send(HttpClient client, DocumentRequest request, Uri url, int redirect, List<string> previous)
    {
        // A redirect is followed with a GET and no body, as a browser does.
        bool withBody = redirect == 0 && request.Body.HasValue;
        HttpRequestMessage message = new(redirect == 0 ? new HttpMethod(request.Method) : HttpMethod.Get, url.AbsoluteUri);
        if (withBody)
        {
            message.Content = new ByteArrayContent(request.Body!.Value.ToArray());
            if (request.BodyContentType is { } type)
            {
                message.Content.Headers.Add("Content-Type", type);
            }
        }

        bool userAgent = false;
        bool accept = false;
        foreach (KeyValuePair<string, string> header in request.Headers)
        {
            string name = header.Key;
            if (name.StartsWith("Content-", StringComparison.OrdinalIgnoreCase) || (redirect > 0 && name.Equals("Referer", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            userAgent |= name.Equals("User-Agent", StringComparison.OrdinalIgnoreCase);
            accept |= name.Equals("Accept", StringComparison.OrdinalIgnoreCase);
            AddHeader(message, name, header.Value);
        }

        if (!userAgent)
        {
            AddHeader(message, "User-Agent", _userAgent);
        }

        if (!accept)
        {
            AddHeader(message, "Accept", AcceptFor(request.Destination));
        }

        AddHeader(message, "Accept-Encoding", "gzip, deflate, br");
        if (redirect == 0 && request.Referrer is { Length: > 0 } referrer)
        {
            AddHeader(message, "Referer", referrer);
        }

        if (request.IncludeCredentials && request.GetCookieHeader(url.AbsoluteUri, previous) is { Length: > 0 } cookie)
        {
            AddHeader(message, "Cookie", cookie);
        }

        Interlocked.Increment(ref _requests);
        try
        {
            return client.Send(message, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception ex)
        {
            // A name not found, a connection refused, a certificate not accepted, no HTTP.
            _log($"{request.Method} {url}: {Innermost(ex)}");
            return null;
        }
    }

    private void AddHeader(HttpRequestMessage message, string name, string value)
    {
        try
        {
            message.Headers.Add(name, value);
        }
        catch (Exception ex)
        {
            // The client sets some headers itself (Host, Connection) and refuses them.
            _log($"header {name} not sent: {ex.Message}");
        }
    }

    private DocumentResource? Answer(HttpResponseMessage response, Uri url, List<string> redirects)
    {
        string? encoding = ContentEncoding(response);
        byte[]? body = Read(response, url, encoding);
        List<KeyValuePair<string, string>> headers = [];
        foreach (string name in s_answerHeaders)
        {
            foreach (string value in Values(response, name))
            {
                headers.Add(new KeyValuePair<string, string>(name, value));
            }
        }

        DocumentResource resource = new(body ?? [])
        {
            Url = url.AbsoluteUri,
            RedirectUrls = redirects,
            StatusCode = (int)response.StatusCode,
            StatusText = response.ReasonPhrase ?? string.Empty,
            Headers = headers
        };
        response.Dispose();
        return body is null ? null : resource;
    }

    private byte[]? Read(HttpResponseMessage response, Uri url, string? encoding)
    {
        MemoryStream received = new();
        try
        {
            Copy(response.Content.ReadAsStream(), received);
            Interlocked.Add(ref _receivedBytes, received.Length);
            received.Position = 0;
            if (encoding is null or "identity")
            {
                return received.ToArray();
            }

            MemoryStream decoded = new();
            Copy(Decoder(received, encoding), decoded);
            return decoded.ToArray();
        }
        catch (Exception ex)
        {
            _log($"{url}: {Innermost(ex)}");
            return null;
        }
    }

    private static Stream Decoder(Stream encoded, string encoding)
    {
        return encoding switch
        {
            "gzip" or "x-gzip" => new GZipStream(encoded, CompressionMode.Decompress),
            "deflate" => new ZLibStream(encoded, CompressionMode.Decompress),
            "br" => new BrotliStream(encoded, CompressionMode.Decompress),
            _ => throw new NotSupportedException($"the body is encoded as {encoding}")
        };
    }

    private static void Copy(Stream from, MemoryStream to)
    {
        byte[] buffer = new byte[CopyBytes];
        int read;
        while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (to.Length + read > MaxBodyBytes)
            {
                throw new IOException($"the body is larger than {MaxBodyBytes} bytes");
            }

            to.Write(buffer, 0, read);
        }
    }

    private static string Innermost(Exception ex)
    {
        while (ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        return $"{ex.GetType().Name}: {ex.Message}";
    }
}
