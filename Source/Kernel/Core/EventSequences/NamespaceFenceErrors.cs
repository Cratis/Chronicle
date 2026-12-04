// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Finds the typed namespace fence exceptions that Orleans' storage bridge wraps in an <see cref="OrleansException"/>.
/// </summary>
internal static class NamespaceFenceErrors
{
    const int MaximumDepth = 8;

    /// <summary>
    /// Finds a fence exception in an error or in its inner errors.
    /// </summary>
    /// <param name="error">The error to inspect.</param>
    /// <param name="fenceError">The original typed instance when found.</param>
    /// <returns>True when a fence exception was found; false otherwise.</returns>
    internal static bool TryFind(Exception error, out Exception fenceError)
    {
        var current = error;
        for (var depth = 0; depth < MaximumDepth && current is not null; depth++)
        {
            if (current is NamespaceCommitRejected or NamespaceCommitOutcomeUnknown or NamespaceIncarnationRequiresReactivation or NamespaceCommitNotSupported)
            {
                fenceError = current;
                return true;
            }

            current = current is AggregateException { InnerExceptions.Count: 1 } aggregate ? aggregate.InnerExceptions[0] : current.InnerException!;
        }

        fenceError = null!;
        return false;
    }
}
