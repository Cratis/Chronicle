// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_forwarding;

public class and_the_release_times_out : Specification
{
    const string Subject = "private-subject";
    const string ProtectedValue = "private-value";
    TimeoutException _timeout;
    Exception _error;

    void Establish() => _timeout = new TimeoutException(Subject, new InvalidOperationException(ProtectedValue));

    async Task Because() => _error = await Catch.Exception(() => EventCompliance.ReleaseForForwarding(() => Task.FromException<AppendedEvent[]>(_timeout)));

    [Fact] void should_still_be_a_timeout_so_it_is_recorded_as_one() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_not_carry_the_subject_or_protected_value() => new[] { Subject, ProtectedValue }.Any(_error.Message.Contains).ShouldBeFalse();
    [Fact] void should_not_keep_the_causes() => _error.InnerException.ShouldBeNull();
}
