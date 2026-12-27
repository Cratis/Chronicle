// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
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
        public TimeSpan SlowestWhenCaughtUp;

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

            var outbox = source.GetEventSequence("outbox");
            var inbox = target.GetEventSequence($"inbox-{WrittenName}");
            async Task<TimeSpan> Forward(string value, int expectedCount)
            {
                var elapsed = Stopwatch.StartNew();
                (await outbox.Append("order-42", new SubscriptionHistoryPublished(value))).IsSuccess.ShouldBeTrue();
                StoredEvents = await ReadinessWait.Until(
                    () => inbox.GetFromSequenceNumber(0),
                    events => events.Count >= expectedCount,
                    timeout);
                return elapsed.Elapsed;
            }

            // The first event may be read by the catch-up that follows a new subscription. The next two are appended
            // once the subscription is up to date. A periodic catch-up can bring one of them quickly by chance, but not both.
            var first = await Forward("paid", 1);
            await Task.Delay(TimeSpan.FromSeconds(5));
            var second = await Forward("shipped", 2);
            var third = await Forward("received", 3);
            SlowestWhenCaughtUp = second > third ? second : third;
            Console.WriteLine($"Forwarded in another casing: first event after {first}, second after {second}, third after {third}");
        }
    }

    /// <summary>Gets whether the integration lane uses MongoDB storage.</summary>
    public static bool UsesMongoDB => ChronicleRuntimeOptions.Parse().StorageProvider == ChronicleStorageProvider.MongoDB;

    [Fact]
    void should_have_the_source_registered_in_both_casings()
    {
        SkipWithoutMongoDB();
        Context.RegisteredEventStores.Intersect([Context.RegisteredName, Context.WrittenName]).Count().ShouldEqual(2);
    }

    [Fact]
    void should_forward_the_events_in_order_to_the_inbox_named_by_the_subscription()
    {
        SkipWithoutMongoDB();
        Context.StoredEvents.Select(_ => ((SubscriptionHistoryPublished)_.Content).Value).ShouldEqual(["paid", "shipped", "received"]);
    }

    [Fact]
    void should_forward_live_and_not_by_a_later_catch_up()
    {
        SkipWithoutMongoDB();
        Context.SlowestWhenCaughtUp.ShouldBeLessThan(TimeSpan.FromSeconds(15));
    }

    // The integration matrix only counts facts without arguments, so the skip is in the body.
    static void SkipWithoutMongoDB() => Assert.SkipUnless(UsesMongoDB, "Requires MongoDB storage.");
}
