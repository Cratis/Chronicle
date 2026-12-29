// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ObserverStreams.when_asking_whether_a_client_stopped_observing;

public class and_the_stream_is_registered : given.the_streams_of_a_silo
{
    bool _result;

    void Establish() => _reactorMediator.IsObserving("observer", _connection, "the-store", "the-namespace").Returns(true);

    async Task Because() => _result = await Ask(local_silo);

    [Fact] void should_say_the_client_still_observes() => _result.ShouldBeFalse();
}
