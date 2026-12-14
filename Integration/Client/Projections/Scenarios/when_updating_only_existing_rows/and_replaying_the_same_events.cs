// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Storage;
using context = Cratis.Chronicle.Integration.Projections.Scenarios.when_updating_only_existing_rows.and_replaying_the_same_events.context;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_updating_only_existing_rows;

[Collection(ChronicleCollection.Name)]
public class and_replaying_the_same_events(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        readonly string[] _invoiceIds = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid().ToString()).ToArray();
        readonly string _paymentSource = Guid.NewGuid().ToString();
        public Invoice Hit;
        public Invoice Untargeted;
        public string PaymentMethodId { get; } = Guid.NewGuid().ToString();
        public string PaymentSource => _paymentSource;
        public string[] InvoiceIds => _invoiceIds;
        public Invoice[] Live;
        public Invoice[] Replayed;
        public bool[] MissesCreatedRows;
        public int PendingFutures;

        public override IEnumerable<Type> EventTypes => [typeof(InvoiceRegistered), typeof(PaymentRecorded), typeof(InvoiceRemoved), typeof(PaymentMethodRegistered)];
        public override IEnumerable<Type> Projections => [typeof(InvoiceProjection)];

        protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(new InvoiceProjection());

        async Task Because()
        {
            var handler = EventStore.Projections.GetHandlerFor<InvoiceProjection>();
            await handler.WaitTillSubscribed();
            await handler.WaitTillActive();
            var futures = Services.GetRequiredService<IStorage>()
                .GetEventStore(EventStore.Name.Value).GetNamespace(EventStore.Namespace.Value).ProjectionFutures;
            var last = EventSequenceNumber.First;

            async Task Append(string source, object @event)
            {
                var receipt = await EventStore.EventLog.Append(source, @event);
                receipt.IsSuccess.ShouldBeTrue();
                last = receipt.SequenceNumber;
                await handler.WaitTillReachesEventSequenceNumber(last);
            }

            async Task<bool> PayBeforeCreating(string invoiceId, string paymentSource)
            {
                await Append(paymentSource, new PaymentRecorded(invoiceId, 19));
                var created = await ReadInvoice(invoiceId) is not null;
                PendingFutures += (await futures.GetForProjection(handler.Id.ToString())).Count();
                await Append(invoiceId, new InvoiceRegistered(invoiceId, "registered"));
                return created;
            }

            await Append(_invoiceIds[0], new InvoiceRegistered(_invoiceIds[0], "registered"));
            await Append(_invoiceIds[5], new InvoiceRegistered(_invoiceIds[5], "untargeted"));
            await Append(PaymentMethodId, new PaymentMethodRegistered("bank transfer"));
            await Append(_paymentSource, new PaymentRecorded(_invoiceIds[0], 12, PaymentMethodId));
            Hit = await ReadInvoice(_invoiceIds[0]);
            Untargeted = await ReadInvoice(_invoiceIds[5]);

            var missWithSameSource = await PayBeforeCreating(_invoiceIds[1], _invoiceIds[1]);
            var missWithDifferentSource = await PayBeforeCreating(_invoiceIds[2], _paymentSource);

            foreach (var id in _invoiceIds[3..5])
            {
                await Append(id, new InvoiceRegistered(id, "original"));
                await Append(id, new InvoiceRemoved());
            }
            var removedWithSameSource = await PayBeforeCreating(_invoiceIds[3], _invoiceIds[3]);
            var removedWithDifferentSource = await PayBeforeCreating(_invoiceIds[4], _paymentSource);
            MissesCreatedRows = [missWithSameSource, missWithDifferentSource, removedWithSameSource, removedWithDifferentSource];

            Live = await ReadAll();
            var job = await EventStore.Projections.Replay(handler.Id);
            await EventStore.Jobs.WaitTillJobCompletesOrIsDeleted(job);
            await handler.WaitTillActive();
            await handler.WaitTillReachesEventSequenceNumber(last);
            Replayed = await ReadAll();
        }

        Task<Invoice> ReadInvoice(string id) => EventStore.ReadModels.GetInstanceById<Invoice>(id);

        Task<Invoice[]> ReadAll() => Task.WhenAll(_invoiceIds.Select(ReadInvoice));
    }

    [Fact]
    void should_update_only_the_target_and_keep_every_and_unrelated_join_mappings()
    {
        Context.Hit.ShouldEqual(new Invoice("registered", 12, Context.PaymentSource, Context.PaymentMethodId, "bank transfer"));
        Context.Untargeted.ShouldEqual(new Invoice("untargeted", 0, Context.InvoiceIds[5]));
    }

    [Fact] void should_discard_misses_before_create_without_upserting_or_storing_a_future()
    {
        Context.MissesCreatedRows[..2].ShouldEachConformTo(created => !created);
        Assert.Equal(Context.InvoiceIds[1..3].Select(id => new Invoice("registered", 0, id)), Context.Live[1..3]);
        Context.PendingFutures.ShouldEqual(0);
    }

    [Fact] void should_not_apply_updates_between_removal_and_recreation()
    {
        Context.MissesCreatedRows[2..].ShouldEachConformTo(created => !created);
        Assert.Equal(Context.InvoiceIds[3..5].Select(id => new Invoice("registered", 0, id)), Context.Live[3..5]);
    }

    [Fact] void should_replay_to_the_same_rows() => Assert.Equal(Context.Live, Context.Replayed);
}
