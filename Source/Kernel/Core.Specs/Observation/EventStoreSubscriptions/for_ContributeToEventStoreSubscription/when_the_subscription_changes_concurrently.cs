// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription;

[PerFactSpecificationLifecycle]
public class when_the_subscription_changes_concurrently : a_service_that_can_add
{
    const string Owner = "owner";
    static readonly EventStoreSubscriptionId _id = new("subscription");
    static readonly EventType _first = new("first", 1);
    static readonly EventType _second = new("second", 1);
    readonly IOptions<ChronicleOptions> _options = Options.Create(new ChronicleOptions { Observers = new() { SubscriptionReadyTimeout = 0 } });
    readonly ICurrentPrincipalAccessor _principal = Substitute.For<ICurrentPrincipalAccessor>();
    readonly IServiceProvider _services = Substitute.For<IServiceProvider>();
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();

    void Establish() => _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SubscriptionContributions, 1)], 0, 0));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_withdraw_from_a_different_source_even_after_a_retry(bool source_changes_on_retry)
    {
        var position = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, source_changes_on_retry ? Source : "other", [_first]));
        _eventSequence.AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ =>
            {
                _committed.Commit(_id, new EventStoreSubscriptionRemoved());
                var replacement = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, "other", [_first]));
                return new AppendManyResult { ConcurrencyViolations = [new(_id.Value, position, replacement)] };
            });

        var outcome = await Withdraw(Source, Target);

        outcome.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
        await _eventSequence.Received(source_changes_on_retry ? 1 : 0).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
    }

    [Theory]
    [InlineData("sYsTeM+physical", Target)]
    [InlineData(Source, "sYsTeM+physical")]
    public async Task should_refuse_reserved_stores_before_reading_pinned_schemas(string source, string target)
    {
        _storage.ClearReceivedCalls();

        var contribution = await Contribute(source, target, EventGenerationDelivery.Pinned);
        var withdrawal = await Withdraw(source, target);

        contribution.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore);
        withdrawal.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.KernelOwnedEventStore);
        _storage.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task should_check_the_submitted_policy_at_its_commit_position(bool removed, bool legacy_wildcard)
    {
        if (legacy_wildcard)
        {
            _committed.Commit(_id, new EventStoreSubscriptionAdded(Source, []));
        }

        _eventSequence.AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ =>
            {
                var position = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, Source, [_first]));
                _committed.Commit(_id, removed ? new EventStoreSubscriptionRemoved() : new EventStoreSubscriptionContributed("another-owner", null, Source, [_second]));
                return new AppendManyResult { ConcurrencyCheckPerformed = true, SequenceNumbers = [position] };
            });

        var outcome = await Contribute(Source, Target, EventGenerationDelivery.Compatibility);

        outcome.Accepted.ShouldBeTrue();
        outcome.Ready.ShouldEqual(!removed);
    }

    Task<EventStoreSubscriptionContributionOutcome> Contribute(string source, string target, EventGenerationDelivery generationDelivery) =>
        new ContributeToEventStoreSubscription(source, target, _id.Value, Owner, [new() { Id = _first.Id.Value, Generation = 1 }], generationDelivery, [])
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);

    Task<EventStoreSubscriptionContributionOutcome> Withdraw(string source, string target) =>
        new WithdrawEventStoreSubscriptionContribution(source, target, _id.Value, Owner)
            .Handle(_grainFactory, _storage, _committed.Serializer, _options, _principal, _releases, _services);
}
