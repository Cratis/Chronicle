// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Recognizes typed namespace failures before an envelope loses their structure.</summary>
public static class NamespaceExceptionCodes
{
    /// <summary>
    /// Gets every stable code for a failure. A refusal with the generic <see cref="NamespaceErrorCodes.IncarnationUnavailable"/> code
    /// also carries a second, specific code that tells an absent lifecycle from unavailable fencing. The generic code stays first,
    /// so consumers that match on it keep working.
    /// </summary>
    /// <param name="exception">The failure, possibly inside a recognized invocation or Orleans wrapper.</param>
    /// <returns>The literal codes, or an empty list for an unrelated, ambiguous, or unknown-outcome failure.</returns>
    public static IReadOnlyList<string> CodesFor(Exception exception) => exception switch
    {
        NamespaceIncarnationUnavailable { IsLifecycleNotFound: true } when exception.GetType() == typeof(NamespaceIncarnationUnavailable) =>
            [NamespaceErrorCodes.IncarnationUnavailable, NamespaceErrorCodes.LifecycleNotFound],
        NamespaceCommitNotSupported => [NamespaceErrorCodes.IncarnationUnavailable, NamespaceErrorCodes.IncarnationFencingUnavailable],
        NamespaceIncarnationUnavailable when exception.GetType() == typeof(NamespaceIncarnationUnavailable) =>
            [NamespaceErrorCodes.IncarnationUnavailable, NamespaceErrorCodes.IncarnationFencingUnavailable],
        AggregateException { InnerExceptions.Count: 1 } aggregate => CodesFor(aggregate.InnerExceptions[0]),
        TargetInvocationException { InnerException: { } inner } => CodesFor(inner),
        OrleansException { InnerException: { } inner } => CodesFor(inner),
        _ => For(exception) is { } code ? [code] : []
    };

    /// <summary>Gets a stable code without parsing messages or exception type names.</summary>
    /// <param name="exception">The failure, possibly inside a recognized invocation or Orleans wrapper.</param>
    /// <returns>The literal code, or null for an unrelated, ambiguous, or unknown-outcome failure.</returns>
    public static string? For(Exception exception) => exception switch
    {
        NamespaceClosing => NamespaceErrorCodes.Closing,
        NamespaceInitializing => NamespaceErrorCodes.Initializing,
        NamespaceRecoveryRequired => NamespaceErrorCodes.RecoveryRequired,
        NamespaceIncarnationUnavailable or NamespaceCommitNotSupported => NamespaceErrorCodes.IncarnationUnavailable,
        NamespaceIncarnationRequiresReactivation => NamespaceErrorCodes.IncarnationRequiresReactivation,
        NamespaceLifecycleChanged => NamespaceErrorCodes.WriteConflict,
        NamespaceRemovalCannotBeAborted => NamespaceErrorCodes.RemovalCannotBeAborted,
        NamespaceRemovalOutcomeUnverified => NamespaceErrorCodes.RemovalOutcomeUnverified,
        NamespaceRemovalNotReconcilable => NamespaceErrorCodes.RemovalNotReconcilable,
        NamespaceCommitRejected { Reason: NamespaceCommitRejectionReason.IncarnationMismatch } => NamespaceErrorCodes.IncarnationMismatch,
        NamespaceCommitRejected { Reason: NamespaceCommitRejectionReason.Closing } => NamespaceErrorCodes.IncarnationClosed,
        NamespaceCommitRejected { Reason: NamespaceCommitRejectionReason.Unavailable } => NamespaceErrorCodes.IncarnationUnavailable,
        AggregateException { InnerExceptions.Count: 1 } aggregate => For(aggregate.InnerExceptions[0]),
        TargetInvocationException { InnerException: { } inner } => For(inner),
        OrleansException { InnerException: { } inner } => For(inner),
        _ => null
    };
}
