// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverServiceClient.when_settling_the_writes_for_a_partition.given;

public class two_silos : Specification
{
    protected static readonly Key _partition = "held-partition";
    protected readonly ObserverDetails _details = new(new("observer", "store", "namespace", "event-log"), ObserverType.Reducer);
    protected IObserverService _first;
    protected IObserverService _second;
    readonly SiloAddress _firstAddress = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    readonly SiloAddress _secondAddress = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);

    void Establish()
    {
        _first = Substitute.For<IObserverService>();
        _second = Substitute.For<IObserverService>();
    }

    protected Task Settle(SiloStatus secondStatus) => ObserverServiceClient.SettleSilosFor(
        new Dictionary<SiloAddress, SiloStatus> { [_firstAddress] = SiloStatus.Active, [_secondAddress] = secondStatus },
        address => address.Equals(_firstAddress) ? _first : _second,
        _details,
        _partition);
}
