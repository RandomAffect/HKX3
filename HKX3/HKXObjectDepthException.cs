using System;
using System.Runtime.CompilerServices;

namespace HKX3;

/// \brief Indicates that following an HKX object reference exceeded the depth or stack limit.
public sealed class HKXObjectDepthException : NotSupportedException
{
    /// \brief The attempted object depth, counting the root as level one.
    public int Depth { get; }

    /// \brief Identifies the object that the operation could not enter.
    public string ObjectDescription { get; }

    internal HKXObjectDepthException(int depth, string objectDescription)
        : base(depth > HKXGraphDepth.MaximumDepth
            ? $"HKX object depth {depth} exceeds the maximum of {HKXGraphDepth.MaximumDepth} at {objectDescription}."
            : $"Insufficient execution stack at HKX object depth {depth} for {objectDescription} "
                + $"(configured maximum {HKXGraphDepth.MaximumDepth}).")
    {
        Depth = depth;
        ObjectDescription = objectDescription;
    }
}

/// \brief Limits first-visit recursion and checks the current thread's stack reserve.
internal static class HKXGraphDepth
{
    internal const int MaximumDepth = 10_000;

    internal static bool CanEnter(int depth) =>
        depth <= MaximumDepth && RuntimeHelpers.TryEnsureSufficientExecutionStack();
}
