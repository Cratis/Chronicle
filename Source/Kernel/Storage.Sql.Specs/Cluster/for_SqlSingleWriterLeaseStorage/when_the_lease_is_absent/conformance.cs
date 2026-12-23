// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.SingleWriter;
using Cratis.Chronicle.Storage.Sql.Cluster.for_SqlSingleWriterLeaseStorage.given;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_SqlSingleWriterLeaseStorage.when_the_lease_is_absent;

public abstract class conformance(LeaseHarness harness) : a_lease(harness)
{
    SingleWriterLeaseAttempt _result;

    async Task Because()
    {
        _result = await Storage.TryAcquire(Claim, CancellationToken.None);
    }

    [Fact] public void should_acquire_the_lease() => _result.Acquired.ShouldBeTrue();
    [Fact] public void should_return_the_owner() => _result.Holder!.Owner.ShouldEqual(Claim.Owner);
    [Fact] public void should_return_the_host() => _result.Holder!.HostName.ShouldEqual(Claim.HostName);
    [Fact] public void should_return_the_version() => _result.Holder!.Version.ShouldEqual(Claim.Version);
    [Fact] public void should_use_the_requested_lifetime() => (_result.Holder!.ExpiresAt - _result.Holder.AcquiredAt).ShouldBeInRange(TimeSpan.FromSeconds(29), TimeSpan.FromSeconds(31));
}
