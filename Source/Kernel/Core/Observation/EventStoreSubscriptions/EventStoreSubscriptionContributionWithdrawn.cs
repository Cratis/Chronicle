// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the event for one owner withdrawing its contribution to an event store subscription.
/// </summary>
/// <param name="Owner">The opaque identifier of the owner whose contribution is withdrawn.</param>
/// <param name="Contributor">The authenticated principal that contributed, or null when store entitlements are not enforced.</param>
[EventType, AllEventStores]
public record EventStoreSubscriptionContributionWithdrawn(string Owner, PrincipalKey? Contributor);
