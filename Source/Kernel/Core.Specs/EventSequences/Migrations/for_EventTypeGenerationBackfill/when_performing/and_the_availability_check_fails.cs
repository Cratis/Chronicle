// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_availability_check_fails : given.a_backfill
{
    void Establish()
    {
        _eventNumbers = [0, 1];
        _migrationFailure = () => new InvalidOperationException();
        _sequence.GetNextSequenceNumberGreaterOrEqualThan(1, Arg.Any<IEnumerable<EventType>?>()).ThrowsAsync(new InvalidOperationException());
    }

    async Task Because() => await Perform();

    [Fact] void should_stop_without_reporting_a_skipped_event() => ErrorMessages.ShouldContain(message => message.Contains("no event is reported as skipped", StringComparison.OrdinalIgnoreCase));
    [Fact] async Task should_not_read_the_next_event() => await _sequence.DidNotReceive().GetStoredGenerations(1);
}
