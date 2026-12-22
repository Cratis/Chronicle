// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply.given;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply;

public class and_keyed_guard_support_is_not_confirmed : a_committed_effect_whose_reply_was_lost
{
    Exception? _redeliveryError;
    int _afterRedelivery;

    void Establish() => _eventStore.Capabilities.Unknown();

    async Task Because()
    {
        _redeliveryError = await Catch.Exception(() => _scenario.Redeliver(_occurrence));
        _afterRedelivery = await CountReturnedEvents();
    }

    [Fact] void should_refuse_the_effect_while_support_is_unknown() => _redeliveryError.ShouldBeOfExactType<ReactorEffectKeysNotEstablished>();
    [Fact] void should_not_append_the_effect_again() => _afterRedelivery.ShouldEqual(1);
}
