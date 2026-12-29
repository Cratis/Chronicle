// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo.given;

public class an_observer_and_two_silos : for_Observer.given.an_observer
{
    protected static readonly EventType event_type = new("d9a13e10-21a4-4cfc-896e-fda8dfeb79bb", EventTypeGeneration.First);
    protected static readonly SiloAddress _firstSilo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
    protected static readonly SiloAddress _secondSilo = SiloAddress.FromParsableString("127.0.0.2:11111@1");
    protected SiloAddress _address;
}
