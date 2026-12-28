// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_a_refused_reply_would_not_fit_in_the_state_cache : given.all_dependencies
{
    const string OtherState = "{\"Name\":\"other\"}";

    ReducerStateCache _stateCache;
    ReducerDispatcher _dispatcher;
    string? _remembered;

    void Establish()
    {
        _stateCache = new(1);
        _stateCache.Set(0, "other-reducer", "partition", OtherState);
        _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
            .Returns(new ReduceResult(new State("reduced"), 1, [], string.Empty));
        _dispatcher = new(
            _eventStore,
            _serviceProvider,
            _artifactActivator,
            _eventTypes,
            _jsonSerializerOptions,
            _identityProvider,
            _activitySource,
            _logger)
        {
            StateCache = _stateCache
        };
    }

    async Task Because()
    {
        await _dispatcher.Dispatch(_handler, OperationWith(1), "ns", _ => false);
        _stateCache.TryGet(0, "other-reducer", "partition", out _remembered);
    }

    [Fact] void should_keep_the_state_of_the_other_reducer() => _remembered.ShouldEqual(OtherState);
}
