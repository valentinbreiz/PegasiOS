// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Lets a member of a struct return a span over the struct's own fields: the C# compiler then
/// holds the caller to keeping the struct for as long as the span.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class UnscopedRefAttribute : Attribute
{
}
