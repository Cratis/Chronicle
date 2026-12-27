// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_settling_a_replacement;

public class and_the_window_has_ended : given.a_sink_with_an_open_window
{
    int _createdWhileOpen;
    int _createdBySettling;
    int _initializedBySettling;
    ISink _result;

    async Task Because()
    {
        ISinks sinks = _sinks;
        await sinks.GetFor(_model);
        await sinks.GetFor(_changed);
        _createdWhileOpen = _replacementsCreated;
        var initializedWhileOpen = _replacementsInitialized;

        _windowOpen = false;
        await sinks.SettleReplacement(_changed, false);
        _createdBySettling = _replacementsCreated - _createdWhileOpen;
        _initializedBySettling = _replacementsInitialized - initializedWhileOpen;
        _result = await sinks.GetFor(_changed);
    }

    [Fact] void should_not_create_the_new_sink_while_the_window_is_open() => _createdWhileOpen.ShouldEqual(0);
    [Fact] void should_create_the_new_sink_when_settling() => _createdBySettling.ShouldEqual(1);
    [Fact] void should_initialize_the_new_sink_when_settling() => _initializedBySettling.ShouldEqual(1);
    [Fact] void should_serve_the_new_sink_afterwards() => _result.ShouldEqual(_replacement);
}
