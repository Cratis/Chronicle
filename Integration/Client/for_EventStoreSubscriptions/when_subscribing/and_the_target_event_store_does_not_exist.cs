// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using context = Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_subscribing.and_the_target_event_store_does_not_exist.context;

namespace Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_subscribing;

/// <summary>
/// An operator can add a subscription before any client has connected to the target event store. The client library
/// always creates the store first, so this goes through the service the command line uses.
/// </summary>
/// <param name="context">The test context.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_target_event_store_does_not_exist(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public const string SubscriptionId = "subscription-to-a-new-store";
        readonly string _target = $"new-target-{Guid.NewGuid():N}";
        public IEnumerable<string> StoredSubscriptions { get; private set; } = [];

        async Task Because()
        {
            var subscriptions = ((IChronicleServicesAccessor)EventStore.Connection).Services.EventStoreSubscriptions;
            await subscriptions.Add(new()
            {
                TargetEventStore = _target,
                Subscriptions = [new() { Identifier = SubscriptionId, SourceEventStore = "new-source", EventTypes = [new() { Id = "some-event", Generation = 1 }] }]
            });

            var stored = await subscriptions.GetSubscriptions(new() { TargetEventStore = _target });
            StoredSubscriptions = stored.Select(subscription => subscription.Identifier).ToArray();
        }
    }

    [Fact] void should_list_the_subscription() => Context.StoredSubscriptions.ShouldContainOnly(context.SubscriptionId);
}
