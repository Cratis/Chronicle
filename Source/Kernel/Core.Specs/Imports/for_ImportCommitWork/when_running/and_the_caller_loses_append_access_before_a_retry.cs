// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class and_the_caller_loses_append_access_before_a_retry : given.an_import_being_committed
{
    void Establish()
    {
        var caller = new PrincipalKey("issuer", "app");
        var state = new ImportEventsStepState { Caller = caller, Admission = ImportAdmission.ExplicitGrant };
        var authentication = new Authentication { EnforceStoreEntitlements = true };
        var cache = Substitute.For<IStoreEntitlementsCache>();
        cache.IsFresh.Returns(true);
        cache.Snapshot.Returns(new StoreEntitlementsSnapshot(new(1, [new(caller, _key.EventStore, _key.Namespace, StoreAccess.Append, EventStoreAccessGrantSource.Command)])));
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
        {
            MayAppend = () => ImportAppendAuthorization.Permits(authentication, _key, state, cache)
        };
        _sequence.AppendImportChunk(_key.ImportId, Arg.Any<int>(), Arg.Any<EventSequenceNumber>(), Arg.Any<bool>(), Arg.Any<IReadOnlyList<ImportEventToAppend>>())
            .Returns(_ =>
            {
                cache.Snapshot.Returns(new StoreEntitlementsSnapshot(new(2, [])));
                return Task.FromException<ImportChunkAppendResult>(new TimeoutException());
            });
    }

    async Task Because() => await _work.Run(CancellationToken.None);

    [Fact] void should_stop_the_import() => _record.State.ShouldEqual(ImportState.Failed);
    [Fact] void should_not_checkpoint_the_refused_chunk() => _committedChunks.ShouldBeEmpty();
    [Fact] async Task should_not_try_to_append_after_revocation() => await _sequence.Received(1).AppendImportChunk(_key.ImportId, Arg.Any<int>(), Arg.Any<EventSequenceNumber>(), Arg.Any<bool>(), Arg.Any<IReadOnlyList<ImportEventToAppend>>());
}
