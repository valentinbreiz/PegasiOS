// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime;

/// <summary>
/// The compiler looks this method up, to give it a body, whatever the app does. It belongs to
/// stack traces, which an app does not have.
/// </summary>
internal static class PreciseVirtualUnwindInfo
{
    private static nuint GetUnwindInfoViaAbsoluteValueLimit()
    {
        return 0;
    }
}
