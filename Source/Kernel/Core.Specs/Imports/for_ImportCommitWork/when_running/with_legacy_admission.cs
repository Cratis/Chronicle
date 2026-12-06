// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

[PerFactSpecificationLifecycle]
public class with_legacy_admission : given.an_import_being_committed
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("current", true)]
    [InlineData("no-longer-granted", false)]
    public async Task should_only_append_when_the_persisted_caller_has_a_current_grant(string? subject, bool shouldAppend)
    {
        var holder = new PrincipalKey("issuer", "current");
        var state = new ImportEventsStepState { Caller = subject is null ? null : new PrincipalKey(holder.Issuer, subject) };
        var authentication = new Authentication { EnforceStoreEntitlements = true };
        var cache = Substitute.For<IStoreEntitlementsCache>();
        cache.IsFresh.Returns(true);
        cache.Snapshot.Returns(new StoreEntitlementsSnapshot(new(1, [new(holder, _key.EventStore, _key.Namespace, StoreAccess.Append, EventStoreAccessGrantSource.Command)])));
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 1)
        {
            MayAppend = () => ImportAppendAuthorization.Permits(authentication, _key, state, cache)
        };

        await _work.Run(CancellationToken.None);

        _record.State.ShouldEqual(shouldAppend ? ImportState.Completed : ImportState.Failed);
        await _sequence.Received(shouldAppend ? 2 : 0).AppendImportChunk(_key.ImportId, Arg.Any<int>(), Arg.Any<EventSequenceNumber>(), Arg.Any<bool>(), Arg.Any<IReadOnlyList<ImportEventToAppend>>());
    }
}
