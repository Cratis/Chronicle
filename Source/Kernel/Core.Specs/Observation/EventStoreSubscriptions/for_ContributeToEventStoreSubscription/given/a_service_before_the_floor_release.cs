// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

public abstract class a_service_before_the_floor_release : Specification
{
    protected const string Owner = "owner";
    const string Source = "source";
    const string Target = "target";
    static readonly EventStoreSubscriptionId _id = new(Source);
    static readonly EventType _first = new("first", 1);
    readonly IStorage _storage = Substitute.For<IStorage>();
    readonly IOptions<ChronicleOptions> _options = Options.Create(new ChronicleOptions());
    readonly ICurrentPrincipalAccessor _principal = Substitute.For<ICurrentPrincipalAccessor>();
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    readonly IServiceProvider _services = Substitute.For<IServiceProvider>();
    protected readonly IGrainFactory _grainFactory = Substitute.For<IGrainFactory>();
    CommittedSubscriptionEvents _committed;

    void Establish()
    {
        _releases.Summarize().Returns(new ClusterReleaseSummary([], 1, 0));
        _committed = new(_storage.GetEventStore(Target), Target);
    }

    protected void CommitContribution(string owner) => _committed.Commit(_id, new EventStoreSubscriptionContributed(owner, null, Source, [_first]));

    protected Task<EventStoreSubscriptionContributionOutcome> Contribute() =>
        new ContributeToEventStoreSubscription(Source, Target, _id.Value, Owner, [new() { Id = _first.Id.Value, Generation = 1 }], EventGenerationDelivery.Compatibility, [])
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);

    protected Task<EventStoreSubscriptionContributionOutcome> Withdraw() =>
        new WithdrawEventStoreSubscriptionContribution(Source, Target, _id.Value, Owner)
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);
}
