// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation;
using Grpc.Core;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_a_cold_stream_fails_during_subscription : and_opening_a_stream_fails_transiently
{
    protected override IObservable<EventsToObserve> FailOpen(RpcException exception) => Observable.Throw<EventsToObserve>(exception);
}
