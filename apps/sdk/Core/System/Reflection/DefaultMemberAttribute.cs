// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Reflection;

/// <summary>What the C# compiler marks a type that has an indexer with.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class DefaultMemberAttribute : Attribute
{
    public string MemberName { get; }

    public DefaultMemberAttribute(string memberName)
    {
        MemberName = memberName;
    }
}
