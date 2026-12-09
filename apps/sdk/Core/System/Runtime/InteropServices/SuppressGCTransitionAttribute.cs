// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.InteropServices;

/// <summary>
/// Makes a <see cref="DllImportAttribute" /> function a plain call: for a function of runtime.c
/// that returns at once and calls nothing of the app.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class SuppressGCTransitionAttribute : Attribute
{
}
