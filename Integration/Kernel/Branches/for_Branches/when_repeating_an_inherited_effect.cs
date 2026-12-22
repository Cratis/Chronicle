// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Transactions;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_repeating_an_inherited_effect.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches;

[Collection(ChronicleCollection.Name)]
public class when_repeating_an_inherited_effect(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        readonly string _product = $"product-{Guid.NewGuid():N}";
        readonly string _branchId = $"run-{Guid.NewGuid():N}";
        IEventStore _origin;
        EffectKey _key;

        public string LookedUpResponse;
        public string RepeatedStatus;
        public string RepeatedResponse;
        public int BranchEvents;
        public int OriginEvents;
        public string RepeatedInOtherSequenceStatus;

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(PriceChanged)];

        async Task Establish()
        {
            await EventStore.DiscoverAll();
            await EventStore.RegisterAll();
            (await EventStore.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await EventStore.Branches.RegisterRehearsal("Staging");
            _origin = await EventStore.Branches.ForRehearsal("Staging");
            var occurrence = new OccurrenceId(Guid.NewGuid().ToString("N"));
            _key = new(occurrence, "change-price", new(occurrence, 1));
            (await AppendEffect(_origin, EventSequenceId.Log, 20)).Receipt.Response!.ToJsonString().ShouldEqual("20");
        }

        async Task Because()
        {
            var branch = await EventStore.Branches.Start("Simulation", _branchId, "Staging", new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
            var simulation = await branch.GetEventStore();
            var lookedUp = await simulation.Occurrences.GetEffectReceipt(_key);
            LookedUpResponse = lookedUp?.Response?.ToJsonString() ?? string.Empty;
            var repeated = await AppendEffect(simulation, EventSequenceId.Log, 30);

            // Both the client and the kernel declare EffectReceiptStatus in the same namespace, so it cannot be named here.
            RepeatedStatus = repeated.Status.ToString();
            RepeatedResponse = repeated.Receipt.Response!.ToJsonString();
            BranchEvents = (await simulation.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _product)).Count;
            OriginEvents = (await _origin.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, _product)).Count;
            RepeatedInOtherSequenceStatus = (await AppendEffect(simulation, "alternative", 40)).Status.ToString();
        }

        async Task<EffectReceiptResult> AppendEffect(IEventStore store, EventSequenceId destination, int price)
        {
            using var unit = new UnitOfWorkManager(store).Begin(CorrelationId.New());
            unit.UseEffectReceipt(_key, JsonValue.Create(price));
            unit.AddEvent(destination, _product, new PriceChanged(price), Causation.Unknown());
            await unit.Commit();
            return unit.EffectReceipt!;
        }
    }

    [Fact] void should_look_up_the_rehearsals_original_response() => Context.LookedUpResponse.ShouldEqual("20");

    [Fact] void should_return_the_original_result_on_retry() => (Context.RepeatedStatus, Context.RepeatedResponse).ShouldEqual(("AlreadyRecorded", "20"));

    [Fact] void should_replay_even_if_the_retry_changes_destination() => Context.RepeatedInOtherSequenceStatus.ShouldEqual("AlreadyRecorded");

    [Fact] void should_not_append_in_the_branch_or_the_rehearsal() => (Context.BranchEvents, Context.OriginEvents).ShouldEqual((1, 1));
}
