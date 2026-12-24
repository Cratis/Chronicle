// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Storage;
using context = Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_registering_implicit_subscriptions.and_the_source_event_store_starts_later.context;
using KernelEventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelEventStoreName = Cratis.Chronicle.Concepts.EventStoreName;
using KernelEventStoreNamespaceName = Cratis.Chronicle.Concepts.EventStoreNamespaceName;
using KernelEventTypeExtensions = Cratis.Chronicle.Concepts.Events.EventTypeExtensions;

namespace Cratis.Chronicle.Integration.for_EventStoreSubscriptions.when_registering_implicit_subscriptions;

[Collection(ChronicleCollection.Name)]
public class and_the_source_event_store_starts_later(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public const string SourceEventStoreName = "late-shipping";
        public const string ConsumerEventStoreName = "early-ordering";
        readonly TaskCompletionSource<string> _received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IEnumerable<string> EventStoresBeforeTheSourceStarted { get; private set; } = [];
        public ulong AnnouncementsBeforeTheSourceStarted { get; private set; }
        public ulong AnnouncementsAfterTheSourceStarted { get; private set; }
        public string ReceivedShipment { get; private set; } = string.Empty;

        public override IEnumerable<Type> EventTypes => [typeof(OrderShipped)];
        public override IEnumerable<Type> Reactors => [typeof(ShipmentReactor)];

        protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(_received);

        async Task Because()
        {
            var timeout = TimeSpanFactory.FromSeconds(120);
            var consumer = await ChronicleClient.GetEventStore(ConsumerEventStoreName);
            await consumer.RegisterAll();
            await ReadinessWait.Until(() => consumer.Subscriptions.GetAll(), stored => stored.Any(), timeout);
            AnnouncementsBeforeTheSourceStarted = await CountAnnouncements();
            EventStoresBeforeTheSourceStarted = (await Services.GetRequiredService<IStorage>().GetEventStores()).Select(_ => _.Value).ToArray();

            var source = await ChronicleClient.GetEventStore(SourceEventStoreName);
            await source.RegisterAll();
            AnnouncementsAfterTheSourceStarted = await CountAnnouncements();

            var appended = await source.GetEventSequence(EventSequenceId.Outbox).Append("order", new OrderShipped("first-shipment"));
            appended.IsSuccess.ShouldBeTrue();
            ReceivedShipment = await _received.Task.WaitAsync(timeout);
        }

        async Task<ulong> CountAnnouncements()
        {
            // The application's client cannot read the System store. Inspect the test host's persisted events instead.
            var sequence = Services.GetRequiredService<IStorage>()
                .GetEventStore(KernelEventStoreName.System)
                .GetNamespace(KernelEventStoreNamespaceName.Default)
                .GetEventSequence(KernelEventSequenceId.System);
            var count = await sequence.GetCountMatching(new(
                EventSourceId: SourceEventStoreName,
                EventTypes: [KernelEventTypeExtensions.GetEventType(typeof(EventStoreAdded))]));
            return count.Value;
        }
    }

    [Fact] void should_not_register_the_source_before_it_starts() => Context.EventStoresBeforeTheSourceStarted.ShouldNotContain(context.SourceEventStoreName);
    [Fact] void should_not_announce_the_source_before_it_starts() => Context.AnnouncementsBeforeTheSourceStarted.ShouldEqual(0UL);
    [Fact] void should_announce_the_source_once_it_starts() => Context.AnnouncementsAfterTheSourceStarted.ShouldEqual(1UL);
    [Fact] void should_deliver_an_event_from_the_outbox_of_the_source() => Context.ReceivedShipment.ShouldEqual("first-shipment");

    [EventType("7c0d0b5e-3f0e-4c1c-9d0a-6a3b1f0c7109")]
    [EventStore(context.SourceEventStoreName)]
    [Public]
    public record OrderShipped(string Shipment);

    [DependencyInjection.IgnoreConvention]
    public class ShipmentReactor(TaskCompletionSource<string> received) : IReactor
    {
        public Task Shipped(OrderShipped @event, EventContext eventContext)
        {
            if (eventContext.EventStore.Value == context.ConsumerEventStoreName)
            {
                received.TrySetResult(@event.Shipment);
            }

            return Task.CompletedTask;
        }
    }
}
