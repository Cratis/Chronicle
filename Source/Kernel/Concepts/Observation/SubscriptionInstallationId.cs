// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Observation;

/// <summary>
/// Identifies one installation of a subscription on an observer.
/// </summary>
/// <param name="Value">The inner value.</param>
public record SubscriptionInstallationId(Guid Value) : ConceptAs<Guid>(Value)
{
    /// <summary>
    /// Gets the identifier of a subscription without an installation.
    /// </summary>
    public static readonly SubscriptionInstallationId NotSet = new(Guid.Empty);

    /// <summary>
    /// Creates a unique identifier for a new installation.
    /// </summary>
    /// <returns>The new installation identifier.</returns>
    public static SubscriptionInstallationId New() => new(Guid.NewGuid());
}
