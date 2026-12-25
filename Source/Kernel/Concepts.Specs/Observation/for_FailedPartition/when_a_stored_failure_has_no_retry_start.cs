// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation.for_FailedPartition;

public class when_a_stored_failure_has_no_retry_start
{
    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    [InlineData(75)]
    public void should_resume_at_the_lowest_retained_actual_position(int attemptCount)
    {
        var failure = new FailedPartition
        {
            Attempts = [new() { SequenceNumber = EventSequenceNumber.Unavailable }, new() { SequenceNumber = 8UL }, .. Enumerable.Range(9, attemptCount - 2).Select(position => new FailedPartitionAttempt { SequenceNumber = (ulong)position })]
        };

        failure.EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(8));
        failure.RetryStart.ShouldBeNull();
    }

    [Fact]
    void should_start_at_the_lowest_webhook_attempt_even_when_its_stored_cursor_is_ahead()
    {
        var failure = new FailedPartition
        {
            WebhookDisposition = WebhookFailureDisposition.Configuration,
            RecoveryCursor = new(40UL, FailedPartitionRecoveryMode.Live, null),
            Attempts = [new() { SequenceNumber = 20UL }, new() { SequenceNumber = 8UL }, new() { SequenceNumber = 15UL }]
        };

        failure.EffectiveRecoveryCursor.Position.ShouldEqual(new EventSequenceNumber(8));
    }

    [Fact]
    void should_not_invent_a_position_when_no_attempt_has_one()
    {
        var failure = new FailedPartition { Attempts = [new() { SequenceNumber = EventSequenceNumber.Unavailable }] };

        failure.EffectiveRetryStart.ShouldEqual(EventSequenceNumber.Unavailable);
    }
}
