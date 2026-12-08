// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;

namespace Cratis.Chronicle.Observation.for_ClientObserverStreams.given;

public class a_client_observer_streams : Specification
{
    protected static readonly ConnectionId connection = "the-connection";
    protected static readonly ObserverKey observer = new("the-observer", "the-store", "the-namespace", EventSequenceId.Log);

    protected ReactorMediator _reactorMediator;
    protected ReducerMediator _reducerMediator;
    protected ClientObserverStreams _streams;
    protected ReactorEventsObserver _reactorTarget;
    protected ReactorReplayObserver _reactorReplayTarget;
    protected ReducerEventsObserver _reducerTarget;
    protected ReducerReplayObserver _reducerReplayTarget;

    void Establish()
    {
        _reactorMediator = new();
        _reducerMediator = new();
        _streams = new(_reactorMediator, _reducerMediator);
        _reactorTarget = (_, _, _, _, _) => { };
        _reactorReplayTarget = (_, _) => { };
        _reducerTarget = (_, _) => { };
        _reducerReplayTarget = (_, _) => { };
    }
}
