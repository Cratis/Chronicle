// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents the transport that sends contributions to the kernel. It is the only place that depends on the generated contract.
/// </summary>
internal interface IContributionGateway
{
    /// <summary>
    /// Contributes the event types an owner needs to a subscription.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="definition">The subscription the owner needs.</param>
    /// <returns>The <see cref="ContributionResult"/>.</returns>
    Task<ContributionResult> Contribute(string owner, EventStoreSubscriptionDefinition definition);

    /// <summary>
    /// Withdraws an owner's contribution.
    /// </summary>
    /// <param name="sourceEventStore">The source event store, which is also the subscription identifier.</param>
    /// <param name="owner">The owner.</param>
    /// <returns>A task representing the withdrawal.</returns>
    Task Withdraw(string sourceEventStore, string owner);
}
