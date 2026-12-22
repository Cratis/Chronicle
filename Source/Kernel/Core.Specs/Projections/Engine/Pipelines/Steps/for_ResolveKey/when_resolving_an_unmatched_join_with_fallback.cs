// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveKey;

public class when_resolving_an_unmatched_join_with_fallback : given.a_resolve_key_step
{
    ISink _sink;
    ProjectionEventContext _loaded;
    ProjectionEventContext _withoutFallback;

    void Establish()
    {
        var existing = new ExpandoObject();
        ((IDictionary<string, object?>)existing)["count"] = 1;
        ((IDictionary<string, object?>)existing)["__initialized"] = true;
        _sink = Substitute.For<ISink>();
        _sink.FindOrDefault(Arg.Any<Key>()).Returns(existing);
        _projection.InitialModelState.Returns(new ExpandoObject());
        _context = _context with { OperationType = ProjectionOperationType.Join };
    }

    async Task Because()
    {
        var key = new Key("the-key", ArrayIndexers.NoIndexers);
        ResolverReturns(new ResolvedKey(key) { JoinMatch = JoinMatch.UnmatchedWithFallback });
        _result = await _resolveKey.Perform(_projection, _context);
        _loaded = await new SetInitialState(_sink, NullLogger<SetInitialState>.Instance).Perform(_projection, _result);

        ResolverReturns(new ResolvedKey(key) { JoinMatch = JoinMatch.Unmatched });
        _withoutFallback = await _resolveKey.Perform(_projection, _context);
    }

    [Fact] void should_no_longer_be_a_join() => _result.IsJoin.ShouldBeFalse();
    [Fact] void should_load_the_existing_state_for_the_fallback_key() => _loaded.IsNewInstance.ShouldBeFalse();
    [Fact] void should_keep_the_existing_count_as_the_state_to_accumulate_on() => ((IDictionary<string, object?>)_loaded.Changeset.InitialState!)["count"].ShouldEqual(1);
    [Fact] void should_leave_an_unmatched_join_without_fallback_as_a_join() => _withoutFallback.IsJoin.ShouldBeTrue();
}
