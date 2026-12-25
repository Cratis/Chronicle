// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_an_unmatched_join_event_lacks_the_declared_key : given.a_root_join
{
    KeyResolverResult _result;

    protected override bool UnmatchedJoinFallback => true;
    protected override PropertyExpression EveryKey => "missing";
    protected override string EventJoinValue => "unmatched";

    async Task Because()
    {
        _result = await _projection.GetKeyResolverFor(_joinedEventType)(_eventSequenceStorage, _sink, _event);
        await _projection.GetKeyResolverFor(_joinedEventType)(_eventSequenceStorage, _sink, _event);
    }

    [Fact] void should_not_resolve_a_key() => _result.ShouldBeOfExactType<EveryEventKeyHasNoValue>();
    [Fact] void should_warn_once() => WarningCount.ShouldEqual(1);
}
