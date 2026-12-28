// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply.given;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply;

public class and_support_is_confirmed_after_a_refusal : a_committed_effect_whose_reply_was_lost
{
    Exception? _redeliveryError;
    int _afterRedelivery;

    async Task Because()
    {
        _eventStore.Capabilities.Unknown();
        await Catch.Exception(() => _scenario.Redeliver(_occurrence));
        _eventStore.Capabilities.Current();
        _redeliveryError = await Catch.Exception(() => _scenario.Redeliver(_occurrence));
        _afterRedelivery = await CountReturnedEvents();
    }

    [Fact] void should_succeed_after_support_is_confirmed() => _redeliveryError.ShouldBeNull();
    [Fact] void should_not_append_the_effect_again() => _afterRedelivery.ShouldEqual(1);
}
