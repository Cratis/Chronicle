// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_activating;

public class with_a_batch_of_committed_subscriptions : given.a_manager_over_several_namespaces
{
    int _readsBefore;

    void Establish()
    {
        for (var index = 2; index <= 16; index++)
        {
            _history.Commit(DefinitionFor() with { Identifier = new($"subscription-{index}") });
        }

        _readsBefore = _history.SystemSequenceReads;
    }

    async Task Because() => await _manager.OnActivateAsync(CancellationToken.None);

    [Fact] void should_scan_the_sequence_once_to_discover_committed_subscriptions() =>
        _history.HistoryReadScopes.Count(scope => scope is null).ShouldEqual(1);

    [Fact] void should_read_each_subscription_history_once_by_id() =>
        _history.HistoryReadScopes.Count(scope => scope is not null).ShouldEqual(16);

    [Fact] void should_only_make_the_reads_needed_for_discovery_and_reconciliation() =>
        (_history.SystemSequenceReads - _readsBefore).ShouldEqual(82);

    [Fact] void should_discover_by_registration_types_only() =>
        (_history.HistoryReadTypes.Single(read => read.Source is null).Types?.Select(type => type.Id).ToHashSet().SetEquals(
            [typeof(EventStoreSubscriptionAdded).GetEventType().Id, typeof(EventStoreSubscriptionRemoved).GetEventType().Id]) == true).ShouldBeTrue();

    [Fact] void should_read_each_history_with_redaction_markers() =>
        _history.HistoryReadTypes.Where(read => read.Source is not null)
            .All(read => read.Types?.Any(type => type.Id == GlobalEventTypes.Redaction) == true).ShouldBeTrue();
}
