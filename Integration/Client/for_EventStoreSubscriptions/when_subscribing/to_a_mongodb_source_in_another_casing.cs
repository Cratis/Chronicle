// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.Integration.for_EventStoreSubscriptions.given;
using Cratis.Chronicle.Storage;
using context = Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_subscribing.to_a_mongodb_source_in_another_casing.context;

namespace Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_subscribing;

[Collection(ChronicleCollection.Name)]
public class to_a_mongodb_source_in_another_casing(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public string RegisteredName;
        public string WrittenName;
        public IEnumerable<string> RegisteredEventStores = [];
        public IReadOnlyList<AppendedEvent> StoredEvents = [];

        public override IEnumerable<Type> EventTypes => [typeof(SubscriptionHistoryPublished)];

        async Task Because()
        {
            if (!UsesMongoDB)
            {
                return;
            }

            var suffix = Guid.NewGuid().ToString("N")[..8];
            RegisteredName = $"Orders-{suffix}";
            WrittenName = $"orders-{suffix}";
            var source = await ChronicleClient.GetEventStore(RegisteredName, $"orders-{suffix}");
            var target = await ChronicleClient.GetEventStore($"shipping-{suffix}", $"orders-{suffix}");
            await source.RegisterAll();
            await target.RegisterAll();

            // The storage of a running Kernel ignores casing, so a second spelling is only registered by a server that has not
            // opened the first. Register it directly to get the same two names.
            await Services.GetRequiredService<IClusterStorage>().SaveEventStore(WrittenName);
            RegisteredEventStores = (await Services.GetRequiredService<IStorage>().GetEventStores()).Select(_ => _.Value).ToArray();

            await target.Subscriptions.Subscribe("ship-orders", WrittenName, builder => builder.WithEventType<SubscriptionHistoryPublished>());
            var timeout = TimeSpan.FromSeconds(120);
            (await target.Subscriptions.WaitUntilReady("ship-orders", timeout)).ShouldEqual(EventStoreSubscriptionReadiness.Ready);

            var result = await source.GetEventSequence("outbox").Append("order-42", new SubscriptionHistoryPublished("paid"));
            result.IsSuccess.ShouldBeTrue();

            var inbox = target.GetEventSequence($"inbox-{WrittenName}");
            StoredEvents = await ReadinessWait.Until(
                () => inbox.GetFromSequenceNumber(0),
                events => events.Count > 0,
                timeout);
        }
    }

    /// <summary>Gets whether the integration lane uses MongoDB storage.</summary>
    public static bool UsesMongoDB => ChronicleRuntimeOptions.Parse().StorageProvider == ChronicleStorageProvider.MongoDB;

    [Fact(SkipUnless = nameof(UsesMongoDB), Skip = "Requires MongoDB storage.")]
    void should_have_the_source_registered_in_both_casings() =>
        Context.RegisteredEventStores.Intersect([Context.RegisteredName, Context.WrittenName]).Count().ShouldEqual(2);

    [Fact(SkipUnless = nameof(UsesMongoDB), Skip = "Requires MongoDB storage.")]
    void should_forward_the_order_to_the_inbox_named_by_the_subscription() =>
        ((SubscriptionHistoryPublished)Context.StoredEvents.Single().Content).Value.ShouldEqual("paid");
}
