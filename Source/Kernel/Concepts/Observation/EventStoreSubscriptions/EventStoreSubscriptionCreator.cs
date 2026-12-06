// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the authenticated principal that created an event store subscription.
/// </summary>
/// <param name="Issuer">The normalized issuer of the principal.</param>
/// <param name="Subject">The subject, or the client identifier when there is no subject.</param>
/// <param name="IsClient">Whether <paramref name="Subject"/> is a client identifier rather than a subject.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionCreator")]
public record EventStoreSubscriptionCreator(
    [Id(0)] string Issuer,
    [Id(1)] string Subject,
    [Id(2)] bool IsClient);
