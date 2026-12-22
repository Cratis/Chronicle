// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Occurrences;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.Storage.Occurrences;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_recording_an_effect_receipt_in_a_rehearsal.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches;

[Collection(ChronicleCollection.Name)]
public class when_recording_an_effect_receipt_in_a_rehearsal(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification<ChronicleFixture>(fixture)
    {
        const string EffectKey = "review";
        readonly string _trigger = $"review-{Guid.NewGuid():N}";
        IOccurrences _occurrences;
        string _occurrenceId;

        public string RehearsalNamespace;
        public RecordEffectReceiptResponse Recorded;
        public EffectReceiptRecordResponse LookedUp;
        public OccurrenceEffectReceipt Observed;

        public override bool AutoDiscoverArtifacts => false;

        async Task Establish()
        {
            await EventStore.Branches.RegisterRehearsal("Staging");
            RehearsalNamespace = (await EventStore.Branches.ForRehearsal("Staging")).Namespace;
            _occurrences = (await ((IChronicleServicesAccessor)EventStore.Connection).GetServices(CancellationToken.None)).Occurrences;
            var registration = await _occurrences.RegisterTriggers(new()
            {
                EventStore = EventStore.Name,
                Triggers = [new() { Id = _trigger, Name = _trigger, Schema = """{"type":"object"}""" }]
            }).EnsureSuccess();
            registration.Registered.ShouldBeTrue();

            var ingress = await _occurrences.RecordOccurrence(new()
            {
                EventStore = EventStore.Name,
                Trigger = _trigger,
                IdempotencyId = "one",
                Payload = "{}",
                Kind = OccurrenceKind.Application,
                ApplicationScope = true
            }).EnsureSuccess();
            ingress.Status.ShouldEqual(OccurrenceIngressStatus.Recorded);
            _occurrenceId = ingress.Id;
        }

        async Task Because()
        {
            Recorded = await _occurrences.RecordEffectReceipt(new()
            {
                EventStore = EventStore.Name,
                Namespace = RehearsalNamespace,
                EffectReceipt = new() { OccurrenceId = _occurrenceId, EffectKey = EffectKey, Epoch = 1, Response = "42" },
                Outcome = EffectOutcome.NoEvents
            }).EnsureSuccess();
            LookedUp = (await _occurrences.GetEffectReceipt(new()
            {
                EventStore = EventStore.Name,
                Namespace = RehearsalNamespace,
                OccurrenceId = _occurrenceId,
                EffectKey = EffectKey
            }).EnsureSuccess())!;
            var snapshot = await _occurrences.ObserveOccurrences(new() { EventStore = EventStore.Name, Trigger = _trigger, ApplicationScope = true })
                .Select(result => result.EnsureSuccess())
                .Select(occurrences => occurrences.Single(occurrence => occurrence.Id == _occurrenceId))
                .Timeout(TimeSpan.FromSeconds(30))
                .FirstAsync().ToTask();
            Observed = snapshot.Receipts.Single(receipt => receipt.Namespace == RehearsalNamespace);
        }
    }

    [Fact] void should_record_the_receipt() => Context.Recorded.Status.ShouldEqual(EffectReceiptStatus.Recorded);
    [Fact] void should_look_up_the_receipt() => Context.LookedUp.Response.ShouldEqual("42");
    [Fact] void should_observe_the_rehearsal_receipt_store_wide() => Context.Observed.Receipt.Id.ShouldEqual(Context.Recorded.Receipt.Id);
}
