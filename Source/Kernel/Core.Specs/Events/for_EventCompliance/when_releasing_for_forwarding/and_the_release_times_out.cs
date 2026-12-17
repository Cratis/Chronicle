// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_forwarding;

public class and_the_release_times_out : Specification
{
    TimeoutException _timeout;
    Exception _error;

    void Establish() => _timeout = new TimeoutException();

    async Task Because() => _error = await Catch.Exception(() => EventCompliance.ReleaseForForwarding(() => Task.FromException<AppendedEvent[]>(_timeout)));

    [Fact] void should_keep_the_timeout_so_it_is_recorded_as_a_timeout() => _error.ShouldBeSame(_timeout);
}
