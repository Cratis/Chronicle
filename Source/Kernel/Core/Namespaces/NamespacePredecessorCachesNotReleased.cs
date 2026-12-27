// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Thrown when not all active silos acknowledge cache release before a namespace is reopened.</summary>
/// <remarks>No replacement lifecycle is written and no wake is installed. The next Ensure call attempts the release again.</remarks>
/// <param name="eventStore">The event store that owns the namespace.</param>
/// <param name="namespace">The namespace being reopened.</param>
public class NamespacePredecessorCachesNotReleased(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    : Exception($"Namespace '{@namespace}' in event store '{eventStore}' was not created because at least one active server did not confirm that it cleared its caches. Try again.");
