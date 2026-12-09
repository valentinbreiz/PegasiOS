// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>What the C# compiler asks before it accepts a feature that needs more than itself.</summary>
public static class RuntimeFeature
{
    /// <summary>A ref struct can hold a reference: what a span is.</summary>
    public const string ByRefFields = nameof(ByRefFields);
}
