// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>The observer identity safe to retain on a pending subscriber call.</summary>
/// <param name="ObserverId">The observer making the call.</param>
/// <param name="ObserverType">The type of observer.</param>
/// <param name="EventStore">The observer's event store.</param>
/// <param name="Namespace">The observer's namespace.</param>
internal sealed record PendingCallSubject(ObserverId ObserverId, ObserverType ObserverType, EventStoreName EventStore, EventStoreNamespaceName Namespace)
{
    /// <summary>Creates the subject from an observer's key and registered type.</summary>
    /// <param name="key">The observer key.</param>
    /// <param name="type">The type of observer.</param>
    internal PendingCallSubject(ObserverKey key, ObserverType type)
        : this(key.ObserverId, type, key.EventStore, key.Namespace)
    {
    }

    /// <summary>Gets the identity used to decide whether the oldest call belongs to a different observer.</summary>
    internal (ObserverId Id, EventStoreName Store, EventStoreNamespaceName Namespace) ObserverKey => (ObserverId, EventStore, Namespace);

    /// <summary>Gets the identity message for a recorded subscriber failure.</summary>
    internal string FailureMessage => $"Observer {ObserverType} '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}'";
}
