// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Thrown when not all active silos acknowledge cache release before a namespace is reopened.</summary>
/// <remarks>The replacement remains preparing so the durable wake can retry the release.</remarks>
/// <param name="eventStore">The event store that owns the namespace.</param>
/// <param name="namespace">The namespace being reopened.</param>
public class NamespacePredecessorCachesNotReleased(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    : Exception($"Could not release the predecessor caches for namespace '{@namespace}' in event store '{eventStore}' on every active silo.");
