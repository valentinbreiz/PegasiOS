// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Threading;
using System.Threading.Tasks;
using Meziantou.Framework.WebPlatform.Dom;

namespace PegasiOS.Web;

/// <summary>A download a page asked for, which waits for the download thread: the page gets it through <see cref="Done"/>.</summary>
internal sealed class PendingDownload
{
    public DocumentRequest Request { get; }

    /// <summary>Cancelled when the page no longer wants it: it is then not made.</summary>
    public CancellationToken Cancel { get; }

    /// <summary>Takes what was downloaded, or null for nothing.</summary>
    public TaskCompletionSource<DocumentResource?> Done { get; } = new();

    public PendingDownload(DocumentRequest request, CancellationToken cancel)
    {
        Request = request;
        Cancel = cancel;
    }
}
