// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class with_enforcement_enabled_after_admission : for_Import.given.an_import
{
    IEventSequence _sequence;
    ImportCommitWork _work;

    async Task Establish()
    {
        await Begin(OnInvalidEvent.Skip);
        await StageChunk(0, 1);
        _grainFactory.GetGrain<IImport>((string)_key, null).Returns(_grain);
        var admissionOptions = Options.Create(new ChronicleOptions { Authentication = new() { EnforceStoreEntitlements = false } });
        await using var services = new ServiceCollection().AddSingleton(admissionOptions).BuildServiceProvider();
        await new CompleteImport(_key.EventStore, _key.Namespace, _key.ImportId, 1, 1).Handle(_grainFactory, services);

        var request = _startedJobs.Single();
        var state = new ImportEventsStepState { ImportId = request.ImportId, Caller = request.Caller, Admission = request.Admission };
        var executionAuthentication = new Authentication { EnforceStoreEntitlements = true };
        var cache = Substitute.For<IStoreEntitlementsCache>();
        cache.IsFresh.Returns(true);
        cache.Snapshot.Returns(StoreEntitlementsSnapshot.Empty);
        _sequence = Substitute.For<IEventSequence>();
        _sequence.GetTailSequenceNumber().Returns(new EventSequenceNumber(9));
        _work = new(_key, _grain, _imports, _ => _sequence, 1000, 1)
        {
            MayAppend = () => ImportAppendAuthorization.Permits(executionAuthentication, _key, state, cache)
        };
    }

    Task Because() => _work.Run(CancellationToken.None);

    [Fact] void should_have_admitted_the_import_without_a_caller() => _startedJobs[0].Caller.ShouldBeNull();
    [Fact] void should_have_admitted_the_import_without_an_admission_basis() => _startedJobs[0].Admission.ShouldBeNull();
    [Fact] void should_fail_the_import() => Record.State.ShouldEqual(ImportState.Failed);
    [Fact] async Task should_not_append() => await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
}
