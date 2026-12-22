// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_forwarding;

public class and_the_release_is_cancelled_by_a_timeout : Specification
{
    const string Subject = "private-subject";
    TaskCanceledException _cancelled;
    Exception _error;

    void Establish() => _cancelled = new TaskCanceledException(Subject, new TimeoutException(Subject));

    async Task Because() => _error = await Catch.Exception(() => EventCompliance.ReleaseForForwarding(() => Task.FromException<AppendedEvent[]>(_cancelled)));

    [Fact] void should_still_be_classified_as_a_timeout() => _error.ToFailureKind().ShouldEqual(FailureKind.Timeout);
    [Fact] void should_not_carry_the_subject_anywhere() => (_error.Message + _error.InnerException?.Message).Contains(Subject).ShouldBeFalse();
}
