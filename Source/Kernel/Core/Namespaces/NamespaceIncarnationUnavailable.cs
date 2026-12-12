// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Namespace incarnation coordination is disabled or unsupported by the provider, or the namespace has no lifecycle.</summary>
/// <remarks>
/// This is the only exception type that crosses silos for this failure, because a silo that predates a new type cannot load it.
/// The absent-lifecycle detail travels as a marker in the message, which every silo preserves.
/// </remarks>
public class NamespaceIncarnationUnavailable : Exception
{
    /// <summary>The marker in the message that tells an absent lifecycle from unavailable fencing.</summary>
    internal const string LifecycleNotFoundMarker = "[NamespaceLifecycleNotFound]";

    /// <summary>
    /// Initializes a new instance of the <see cref="NamespaceIncarnationUnavailable"/> class.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    public NamespaceIncarnationUnavailable(EventStoreName eventStore)
        : base($"Namespace incarnation coordination is unavailable for event store '{eventStore}'.")
    {
    }

    NamespaceIncarnationUnavailable(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Gets whether the failure is an absent lifecycle, as opposed to fencing being unavailable.
    /// </summary>
    /// <remarks>
    /// Only a leading marker counts: the message embeds caller-chosen names, which could otherwise carry the marker.
    /// </remarks>
    public bool IsLifecycleNotFound => Message.StartsWith($"{LifecycleNotFoundMarker} ", StringComparison.Ordinal);

    /// <summary>
    /// Creates the failure for a namespace that is absent or never had a lifecycle.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>The exception to throw.</returns>
    public static NamespaceIncarnationUnavailable ForAbsentLifecycle(EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        new($"{LifecycleNotFoundMarker} Namespace '{@namespace}' in event store '{eventStore}' has no lifecycle.");
}
