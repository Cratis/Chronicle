// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_InFlightConnectionResolution;

public class when_resolving_an_identity_while_its_resolution_is_pending : Specification
{
    readonly ConnectionRequest _request = new(WellKnownConnectionStorage.PostgreSql, ConnectionPurpose.Runtime, new Dictionary<string, string>());
    readonly TaskCompletionSource<ResolvedConnection> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ResolvedConnection _resolved = new(Identity: new(UserName: "resolved-user"));
    ICachingConnectionResolver _resolver;
    InFlightConnectionResolution _resolution;
    ResolvedConnection[] _results;

    void Establish()
    {
        _resolver = Substitute.For<ICachingConnectionResolver>();
        _resolver.Resolve(_request).Returns(_pending.Task);
        _resolution = InFlightConnectionResolution.For(_resolver);
    }

    async Task Because()
    {
        var first = _resolution.ResolveIdentity(_request);
        var second = _resolution.ResolveIdentity(_request);
        _pending.SetResult(_resolved);
        _results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_resolve_the_identity_once() => _resolver.Received(1).Resolve(_request);
    [Fact] void should_return_the_resolved_identity_to_both_callers() => _results.ShouldEqual([_resolved, _resolved]);
}
