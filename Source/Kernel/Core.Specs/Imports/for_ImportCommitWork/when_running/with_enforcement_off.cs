// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class with_enforcement_off : given.an_import_being_committed
{
    IStoreEntitlementsCache _cache;

    void Establish()
    {
        _cache = Substitute.For<IStoreEntitlementsCache>();
        var authentication = new Authentication { EnforceStoreEntitlements = false };
        var state = new ImportEventsStepState { Caller = new PrincipalKey("issuer", "app"), Admission = ImportAdmission.ExplicitGrant };
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
        {
            MayAppend = () => ImportAppendAuthorization.Permits(authentication, _key, state, _cache)
        };
    }

    Task Because() => _work.Run(CancellationToken.None);

    [Fact] void should_complete_the_import() => _record.State.ShouldEqual(ImportState.Completed);
    [Fact] void should_not_check_entitlements() => _cache.ReceivedCalls().ShouldBeEmpty();
}
