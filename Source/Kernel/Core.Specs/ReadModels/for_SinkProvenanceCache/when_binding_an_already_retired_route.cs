// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_SinkProvenanceCache;

public class when_binding_an_already_retired_route : given.a_cached_database
{
    const string Route = "replaceable";

    readonly Func<ISinkProvenanceStorage> _createRetired = Substitute.For<Func<ISinkProvenanceStorage>>();
    Exception? _rejection;
    SinkProvenanceLease _freshLease;

    async Task Because()
    {
        var retired = given.ReleasableRoute.Create(Route, new CancellationToken(canceled: true));
        _rejection = Catch.Exception(() => _cache.Bind(retired, _createRetired));

        using var freshLifetime = new CancellationTokenSource();
        var fresh = given.ReleasableRoute.Create(Route, freshLifetime.Token);
        _freshLease = await _cache.Bind(fresh, () => _raw).GetLease();
        await _freshLease.Ensure();
    }

    [Fact] void should_reject_the_cancelled_binding() => _rejection.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_create_a_store_for_the_retired_binding() => _createRetired.DidNotReceive().Invoke();
    [Fact] void should_admit_a_fresh_binding_of_the_same_logical_route() => ReferenceEquals(_freshLease, _lease).ShouldBeTrue();
}
