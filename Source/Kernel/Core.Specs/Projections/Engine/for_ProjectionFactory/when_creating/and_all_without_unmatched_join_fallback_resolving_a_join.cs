// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_all_without_unmatched_join_fallback_resolving_a_join : given.a_root_join
{
    protected override bool SubscribesToAll => true;
    ISink _spy;

    void Establish()
    {
        _spy = Substitute.For<ISink>();
        _spy.TryFindRootKeyByChildValue(Arg.Any<PropertyPath>(), Arg.Any<object>()).Returns(Option<Key>.None());
    }

    async Task Because() => await _projection.GetKeyResolverFor(_joinedEventType)(_eventSequenceStorage, _spy, _event);

    [Fact] async Task should_not_ask_whether_the_join_matches() => await _spy.DidNotReceive().HasJoinMatch(Arg.Any<PropertyPath>(), Arg.Any<object>());
}
