// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Namespaces;

/// <summary>Literal, version-stable namespace failure codes carried by result envelopes, never transport statuses.</summary>
public static class NamespaceErrorCodes
{
    /// <summary>The namespace is closing.</summary>
    public const string Closing = "NamespaceClosing";

    /// <summary>The namespace is being initialized.</summary>
    public const string Initializing = "NamespaceInitializing";

    /// <summary>Operator recovery is required.</summary>
    public const string RecoveryRequired = "NamespaceRecoveryRequired";

    /// <summary>The supplied identity differs from the installed identity.</summary>
    public const string IncarnationMismatch = "NamespaceIncarnationMismatch";

    /// <summary>The supplied incarnation no longer admits writes.</summary>
    public const string IncarnationClosed = "NamespaceIncarnationClosed";

    /// <summary>The namespace identity or provider capability is unavailable.</summary>
    public const string IncarnationUnavailable = "NamespaceIncarnationUnavailable";

    /// <summary>
    /// The namespace is absent or never had a lifecycle. Always carried together with <see cref="IncarnationUnavailable"/>.
    /// </summary>
    public const string LifecycleNotFound = "NamespaceLifecycleNotFound";

    /// <summary>
    /// Incarnation fencing is unavailable: the feature is off, or the provider keeps no lifecycles or transactions.
    /// Always carried together with <see cref="IncarnationUnavailable"/>.
    /// </summary>
    public const string IncarnationFencingUnavailable = "NamespaceIncarnationFencingUnavailable";

    /// <summary>The calling activation must reload its state.</summary>
    public const string IncarnationRequiresReactivation = "NamespaceIncarnationRequiresReactivation";

    /// <summary>A conditional namespace write conflicted.</summary>
    public const string WriteConflict = "NamespaceWriteConflict";

    /// <summary>Removal cannot safely be aborted.</summary>
    public const string RemovalCannotBeAborted = "NamespaceRemovalCannotBeAborted";

    /// <summary>Storage did not verify the terminal outcome of the outstanding removal checkpoint.</summary>
    public const string RemovalOutcomeUnverified = "NamespaceRemovalOutcomeUnverified";

    /// <summary>The operation has no outstanding Cleanup, Drop or DeleteListing recovery attempt.</summary>
    public const string RemovalNotReconcilable = "NamespaceRemovalNotReconcilable";
}
