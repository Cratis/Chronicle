// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Identifies who made a contribution: the authenticated principal, when known, and the owner it chose.
/// </summary>
/// <param name="Principal">The authenticated principal, or null when store entitlements are not enforced.</param>
/// <param name="Owner">The opaque owner identifier.</param>
internal readonly record struct EventStoreSubscriptionContributor(PrincipalKey? Principal, string Owner);
