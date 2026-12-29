// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Represents an event store or namespace whose event statistics recount could not be started.
/// </summary>
/// <param name="EventStore">The event store.</param>
/// <param name="Namespace">The namespace, or null when the whole event store failed.</param>
/// <param name="Reason">Why it failed.</param>
public record EventStatisticsRecountFailure(EventStoreName EventStore, EventStoreNamespaceName? Namespace, string Reason);
