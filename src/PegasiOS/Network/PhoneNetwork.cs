// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Security.Authentication;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Network;
using Cosmos.Network.Http;

namespace PegasiOS.Network;

/// <summary>
/// The phone's network: the first network device the kernel found, which takes its address
/// from a DHCP server the first time something is downloaded, and not before.
/// <para>
/// A download is an HTTP GET, through Cosmos.Network.Http. Over https:// the server proves
/// itself with a certificate that leads to one of Mozilla's roots, which that library carries,
/// and that names the host: a server that does not is not listened to.
/// </para>
/// <para>
/// The kernel has one loop, and a download runs on it: the phone waits until the answer is
/// whole, or until the server has been silent for <see cref="s_timeout"/>. The answer comes
/// a part at a time, and the caller is told of each.
/// </para>
/// </summary>
internal sealed class PhoneNetwork : INetwork
{
    private const string UserAgent = "PegasiOS";

    /// <summary>The status of an answer that holds what was asked for.</summary>
    private const int Ok = 200;

    /// <summary>How long a server may stay silent before a download fails.</summary>
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(15);

    public DownloadResult Download(string url, int maxBytes, Action<int, int>? progress, out byte[] body)
    {
        body = [];
        if (!Connect())
        {
            return DownloadResult.NoNetwork;
        }

        // TLS 1.3 and 1.2: the library offers 1.2 alone unless told.
        HttpClient client = new()
        {
            Timeout = s_timeout,
            SslProtocols = SslProtocols.None
        };
        client.DefaultRequestHeaders.Add("User-Agent", UserAgent);

        DownloadResult result = Get(client, url, maxBytes, progress, out body);
        client.Dispose();
        return result;
    }

    /// <summary>
    /// Gives the network device an address, the first time: the whole DHCP exchange, which
    /// waits five seconds for each answer.
    /// </summary>
    /// <returns>False when the phone has no network device, or no server gave it an address.</returns>
    private static bool Connect()
    {
        if (NetworkManager.DeviceCount == 0)
        {
            Report("no device");
            return false;
        }

        if (NetworkManager.Primary.IPConfig is not null)
        {
            return true;
        }

        try
        {
            int waited = new DhcpClient().SendDiscoverPacket();
            IPConfig? config = NetworkManager.Primary.IPConfig;
            if (waited < 0 || config is null)
            {
                Report("no address: no DHCP server answered");
                return false;
            }

            Report($"{NetworkManager.Name}, address {config.Address}");
            return true;
        }
        catch (InvalidOperationException ex)
        {
            // The device went away, or the server's answer names no address.
            Report($"no address: {ex.Message}");
            return false;
        }
    }

    private static DownloadResult Get(HttpClient client, string url, int maxBytes, Action<int, int>? progress, out byte[] body)
    {
        body = [];
        HttpResponseMessage response;
        try
        {
            // The head alone: the body is copied below, into a buffer that has a bound.
            response = client.Get(url, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception ex)
        {
            // Everything a connection fails of comes as an exception, of the library, of the
            // sockets or of TLS: a name that was not found, a server that took no connection,
            // a certificate that was not accepted, an answer that is no HTTP.
            Report($"{url}: {Innermost(ex)}");
            return DownloadResult.Unreachable;
        }

        int status = (int)response.StatusCode;
        if (status != Ok)
        {
            Report($"{url}: {status} {response.ReasonPhrase}");
            response.Dispose();
            return DownloadResult.Refused;
        }

        HttpContent? content = response.Content;
        if (content is null)
        {
            response.Dispose();
            return DownloadResult.Done;
        }

        if (content.Headers.ContentLength > maxBytes)
        {
            Report($"{url}: {content.Headers.ContentLength} bytes, and {maxBytes} are taken at most");
            response.Dispose();
            return DownloadResult.TooLarge;
        }

        // The library copies the body four kilobytes at a time: the buffer tells of each.
        int expected = (int)Math.Clamp(content.Headers.ContentLength, 0, maxBytes);
        BoundedBuffer buffer = new(maxBytes, progress is null ? null : received => progress(received, expected));
        try
        {
            content.CopyTo(buffer);
        }
        catch (Exception ex)
        {
            // The server sent more than it said, or the connection ended before the body did.
            Report(buffer.Overflowed ? $"{url}: more than {maxBytes} bytes" : $"{url}: {Innermost(ex)}");
            response.Dispose();
            return buffer.Overflowed ? DownloadResult.TooLarge : DownloadResult.Unreachable;
        }

        response.Dispose();
        body = buffer.ToArray();
        return DownloadResult.Done;
    }

    /// <summary>What the exception at the bottom of a failure says: the library wraps the cause.</summary>
    private static string Innermost(Exception ex)
    {
        while (ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        return ex.Message;
    }

    private static void Report(string what)
    {
        Log.WriteString("[PegasiOS] network: ");
        Log.WriteString(what);
        Log.WriteString("\n");
    }
}
