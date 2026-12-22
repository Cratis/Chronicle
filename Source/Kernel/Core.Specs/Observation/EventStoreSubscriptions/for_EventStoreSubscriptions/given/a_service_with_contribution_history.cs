// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.given;

public abstract class a_service_with_contribution_history : a_service_that_can_add
{
    protected static readonly EventStoreSubscriptionId _id = new("test-subscription-id");
    protected static readonly EventType _x = new("x", 1);
    protected static readonly EventType _y = new("y", 1);
    protected readonly List<object> _withdrawalEvents = [];
    readonly Dictionary<JsonObject, object> _serialized = [];
    readonly Guid _activation = Guid.NewGuid();

    void Establish()
    {
        _subscriptionsManager.GetTouch(_id).Returns((_activation, 0UL));
        _committed.Serializer.Serialize(Arg.Any<object>()).Returns(call =>
        {
            var content = new JsonObject();
            _serialized.Add(content, call.Arg<object>());
            return content;
        });
        _subscriptionsManager.TryAppendWithdrawal(_id, Arg.Any<(EventSequenceNumber, Guid, ulong)>(), Arg.Any<EventToAppend[]>(), Arg.Any<Identity>())
            .Returns(call =>
            {
                foreach (var @event in call.Arg<EventToAppend[]>())
                {
                    var fact = _serialized[@event.Content];
                    _withdrawalEvents.Add(fact);
                    _committed.Commit(_id, fact);
                }

                return true;
            });
    }

    protected static AddEventStoreSubscriptions Registration(params EventType[] types) =>
        Request(Source, [.. types.Select(type => new Contracts.Events.EventType { Id = type.Id.Value, Generation = type.Generation.Value })]);

    protected async Task<EventStoreSubscriptionRevision?> AddWithRevision(params EventType[] types) =>
        (await _service.AddWithRevisions(Registration(types))).Subscriptions.Single().Revision;

    protected Task<WithdrawalResult> Withdraw(EventStoreSubscriptionRevision? revision) =>
        _service.Withdraw(new() { TargetEventStore = Target, Identifier = _id.Value, Revision = revision });

    protected void CommitContribution() => _committed.Commit(_id, new EventStoreSubscriptionContributed("owner-a", null, Source, [_x]));

    protected EventSequenceNumber CommitContributionWithdrawal() => _committed.Commit(_id, new EventStoreSubscriptionContributionWithdrawn("owner-a", null));

    protected async Task<IEnumerable<EventType>> CommittedTypes() => (await ReadHistory()).Definition?.EventTypes ?? [];

    private protected Task<EventStoreSubscriptionHistory.Committed> ReadHistory() =>
        new EventStoreSubscriptionHistory(_storage.GetEventStore(Target), _committed.Serializer, null).Read(_id);
}
