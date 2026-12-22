// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents the <see cref="IContributionGateway"/> over the generated <see cref="IEventStoreSubscriptionContributions"/> contract.
/// </summary>
/// <remarks>
/// The only file that depends on the generated contract names: the service, the two request messages and the contribute response
/// with its Accepted, Refusal (an enum mirroring <see cref="ContributionRefusal"/>), Constraints and Ready members.
/// </remarks>
/// <param name="servicesAccessor">The <see cref="IChronicleServicesAccessor"/>.</param>
/// <param name="targetEventStore">The name of the event store that owns the subscriptions.</param>
internal class ContributionGateway(IChronicleServicesAccessor servicesAccessor, string targetEventStore) : IContributionGateway
{
    /// <inheritdoc/>
    public async Task<ContributionResult> Contribute(string owner, EventStoreSubscriptionDefinition definition)
    {
        var response = (await servicesAccessor.Services.EventStoreSubscriptionContributions.ContributeToEventStoreSubscription(new()
        {
            EventStore = definition.SourceEventStore,
            TargetEventStore = targetEventStore,
            SubscriptionId = definition.Id.Value,
            Owner = owner,
            EventTypes = definition.GenerationDelivery == EventGenerationDelivery.Pinned
                ? [.. definition.EventTypePins.Select(et => new Contracts.Events.EventType { Id = et.Id.Value, Generation = et.Generation.Value })]
                : [.. definition.EventTypes.Select(et => new Contracts.Events.EventType { Id = et.Value, Generation = 1 })],
            GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)definition.GenerationDelivery,
            NamedTags = [.. definition.NamedTags.Select(tag => new Contracts.Events.NamedTag { Name = tag.Name.Value, Value = tag.Value })]
        })).EnsureSuccess();

        return new(response.Accepted, (ContributionRefusal)(int)response.Refusal, [.. response.Constraints.Select(constraint => constraint.ToString())], response.Ready);
    }

    /// <inheritdoc/>
    public async Task Withdraw(string sourceEventStore, string owner)
    {
        var request = new WithdrawEventStoreSubscriptionContributionRequest
        {
            EventStore = sourceEventStore,
            TargetEventStore = targetEventStore,
            SubscriptionId = sourceEventStore,
            Owner = owner
        };

        for (var attempt = 0; ; attempt++)
        {
            var response = (await servicesAccessor.Services.EventStoreSubscriptionContributions.WithdrawEventStoreSubscriptionContribution(request)).EnsureSuccess();
            if (response.Accepted) return;

            var refusal = (ContributionRefusal)(int)response.Refusal;
            if (refusal == ContributionRefusal.NotYetAvailable) return;
            if (refusal != ContributionRefusal.Contended || attempt > 0)
            {
                throw new ImplicitSubscriptionRefused(sourceEventStore, refusal, [.. response.Constraints.Select(constraint => constraint.ToString())]);
            }
        }
    }
}
