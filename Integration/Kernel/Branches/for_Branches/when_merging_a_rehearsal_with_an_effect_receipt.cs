// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Transactions;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_merging_a_rehearsal_with_an_effect_receipt.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches;

[Collection(ChronicleCollection.Name)]
public class when_merging_a_rehearsal_with_an_effect_receipt(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        readonly string _product = $"product-{Guid.NewGuid():N}";
        IEventStore _staging;

        public Exception Refusal;
        public ulong ProductionAddedByRefusedMerge;
        public ulong ProductionAddedAfterSelectiveMerge;
        public bool RehearsalAcceptedAnAppendAfterRefusal;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Staging", allowMerge: true);
            _staging = await EventStore.Branches.ForRehearsal("Staging");

            var occurrence = new OccurrenceId(Guid.NewGuid().ToString("N"));
            using var unit = new UnitOfWorkManager(_staging).Begin(CorrelationId.New());
            unit.UseEffectReceipt(new(occurrence, "change-price", new(occurrence, 1)));
            unit.AddEvent(EventSequenceId.Log, _product, new PriceChanged(20), Causation.Unknown());
            await unit.Commit();

            // Both the client and the kernel declare EffectReceiptStatus in the same namespace, so it cannot be named here.
            unit.EffectReceipt!.Status.ToString().ShouldEqual("Recorded");
        }

        async Task Because()
        {
            var production = ((IChronicleSetupFixture)this).GetEventLogStorage();
            var before = (await production.GetCount()).Value;
            Refusal = await Catch.Exception(() => EventStore.Branches.MergeRehearsal("Staging"));
            ProductionAddedByRefusedMerge = (await production.GetCount()).Value - before;
            if (Refusal is null)
            {
                return;
            }

            var unreceipted = await _staging.EventLog.Append(_product, new PriceChanged(30));
            RehearsalAcceptedAnAppendAfterRefusal = unreceipted.IsSuccess;
            await EventStore.Branches.MergeRehearsal("Staging", [unreceipted.SequenceNumber]);
            ProductionAddedAfterSelectiveMerge = (await production.GetCount()).Value - before;
        }
    }

    [Fact]
    void should_send_the_named_refusal_to_the_client()
    {
        Context.Refusal.ShouldBeOfExactType<CommandFailed>();
        ((CommandFailed)Context.Refusal).Result!.ExceptionMessages
            .Any(message => message.StartsWith("BranchMergeWouldDropEffectReceipts:", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact] void should_append_nothing_to_production_on_refusal() => Context.ProductionAddedByRefusedMerge.ShouldEqual(0UL);
    [Fact] void should_let_the_rehearsal_continue_after_refusal() => Context.RehearsalAcceptedAnAppendAfterRefusal.ShouldBeTrue();
    [Fact] void should_merge_only_the_selected_unreceipted_event() => Context.ProductionAddedAfterSelectiveMerge.ShouldEqual(1UL);
}
