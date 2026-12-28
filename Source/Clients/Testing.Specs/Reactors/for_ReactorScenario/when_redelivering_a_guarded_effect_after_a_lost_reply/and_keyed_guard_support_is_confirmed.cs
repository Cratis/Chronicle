// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply.given;
using Grpc.Core;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply;

public class and_keyed_guard_support_is_confirmed : a_committed_effect_whose_reply_was_lost
{
    Exception? _redeliveryError;
    int _afterRedelivery;

    async Task Because()
    {
        _redeliveryError = await Catch.Exception(() => _scenario.Redeliver(_occurrence));
        _afterRedelivery = await CountReturnedEvents();
    }

    [Fact] void should_drop_exactly_one_reply() => _eventStore.Replies.Dropped.ShouldEqual(1);
    [Fact] void should_surface_the_lost_reply_as_an_rpc_error() => _firstError.ShouldBeOfExactType<RpcException>();
    [Fact] void should_commit_the_effect_before_losing_the_reply() => _afterFirstDelivery.ShouldEqual(1);
    [Fact] void should_succeed_on_redelivery() => _redeliveryError.ShouldBeNull();
    [Fact] void should_not_append_the_effect_again() => _afterRedelivery.ShouldEqual(1);
}
