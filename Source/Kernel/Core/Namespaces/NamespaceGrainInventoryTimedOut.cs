// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Exception that gets thrown when the cluster inventory of a namespace's grains does not finish within its time budget.
/// </summary>
/// <param name="eventStore">The <see cref="EventStoreName"/> of the event store.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> whose grains were being listed.</param>
/// <param name="budget">The time the inventory was given.</param>
public class NamespaceGrainInventoryTimedOut(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget)
    : TimeoutException($"Listing the grains of namespace '{@namespace}' in event store '{eventStore}' did not finish within {budget}");
