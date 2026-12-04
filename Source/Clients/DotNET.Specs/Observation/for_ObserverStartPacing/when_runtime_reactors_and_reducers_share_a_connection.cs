// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.for_Reactors.given;
using Cratis.Chronicle.Reducers;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ClientReducers = Cratis.Chronicle.Reducers.Reducers;

namespace Cratis.Chronicle.Observation.for_ObserverStartPacing;

public class when_runtime_reactors_and_reducers_share_a_connection : a_paced_reactor_registry
{
    ClientReducers _reducers;
    int _reducerSubscriptions;
    int _openedBeforeSettle;
    int _reactorsBeforeSettle;
    int _reducersBeforeSettle;

    void Establish()
    {
        _reducers = new ClientReducers(
            _eventStore,
            _clientArtifactsProvider,
            _serviceProvider,
            _artifactActivator,
            Substitute.For<IReducerValidator>(),
            _eventTypes,
            new DefaultNamingPolicy(),
            new(),
            _identityProvider,
            Substitute.For<IReducerObservers>(),
            Substitute.For<IActivitySource<ClientReducers>>(),
            Substitute.For<ILogger<ClientReducers>>())
        {
            StartPacer = CreateStartPacer(_eventStore.Connection)
        };
        _eventStore.Reducers.Returns(_reducers);
        _services.Reducers.Observe(Arg.Any<IObservable<ReducerMessage>>(), Arg.Any<CallContext>())
            .Returns(_ => Observable.Create<ReduceOperationMessage>(observer =>
            {
                Interlocked.Increment(ref _reducerSubscriptions);
                return Disposable.Empty;
            }));
    }

    async Task Because()
    {
        var firstReactor = _reactors.Register<FirstReactor>();
        var firstReducer = _reducers.Register<FirstReducer, FirstModel>();
        var secondReactor = _reactors.Register<SecondReactor>();
        var secondReducer = _reducers.Register<SecondReducer, SecondModel>();
        Task[] registrations = [firstReactor, firstReducer, secondReactor, secondReducer];
        await Task.WhenAll((Task)firstReactor, firstReducer).WaitAsync(Deadline);
        _openedBeforeSettle = registrations.Count(_ => _.IsCompletedSuccessfully);
        _reactorsBeforeSettle = ReactorSubscriptions;
        _reducersBeforeSettle = Volatile.Read(ref _reducerSubscriptions);
        _clock.Advance(SettleTime);
        await Task.WhenAll(registrations).WaitAsync(Deadline);
    }

    void Destroy() => _reducers.Release();

    [Fact] void should_open_two_streams_before_any_window_ends()
    {
        _openedBeforeSettle.ShouldEqual(2);
        _reactorsBeforeSettle.ShouldEqual(1);
        _reducersBeforeSettle.ShouldEqual(1);
    }

    [Fact] void should_open_all_four_after_the_windows_end()
    {
        ReactorSubscriptions.ShouldEqual(2);
        _reducerSubscriptions.ShouldEqual(2);
    }

    class FirstReactor : IReactor
    {
        public void Handle(Started @event) { }
    }

    class SecondReactor : IReactor
    {
        public void Handle(Started @event) { }
    }

    record FirstModel;

    class FirstReducer : IReducerFor<FirstModel>
    {
        public FirstModel Handle(Started @event, FirstModel? current) => new();
    }

    record SecondModel;

    class SecondReducer : IReducerFor<SecondModel>
    {
        public SecondModel Handle(Started @event, SecondModel? current) => new();
    }
}
