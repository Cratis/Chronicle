// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster.for_SqlSingleWriterLeaseStorage.given;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_SqlSingleWriterLeaseStorage.when_renewing_as_the_owner;

public abstract class conformance(LeaseHarness harness) : a_lease(harness)
{
    bool _renewed;
    int _readsBeforeRenewal;

    async Task Establish()
    {
        await Storage.TryAcquire(Claim, CancellationToken.None);
        _readsBeforeRenewal = Harness.ReadCount;
    }

    async Task Because()
    {
        _renewed = await Storage.Renew(Claim.Owner, Claim.Ttl, CancellationToken.None);
    }

    [Fact] public void should_renew_the_lease() => _renewed.ShouldBeTrue();

    [Fact] public void should_renew_without_querying_the_schema_again() => Harness.ReadCount.ShouldEqual(_readsBeforeRenewal);
}
