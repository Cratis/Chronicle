// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sequences;

namespace Cratis.Chronicle.EventSequences.for_AppendResult;

public class when_failing_with_a_single_error : Specification
{
    public static TheoryData<string, bool> Errors => new()
    {
        { AppendError.Unknown.Value, false },
        { AppendError.EventSourceIsBeingMerged.Value, true },
        { AppendError.MergeFenceLost.Value, false },
        { AppendError.PrivateEventTypeCannotBeAppendedToOutbox.Value, false },
        { AppendError.PublicEventTypeCannotBeAppendedToEventLog.Value, false },
        { AppendError.EventPublicationConflict.Value, false },
        { AppendError.ConstraintIndexUnavailable.Value, true },
        { AppendError.EncryptionKeyFenceUnavailable.Value, true },
        { AppendError.AppendOutcomeUnknown.Value, false },
        { AppendError.SequenceNumberCollisionsPersisted.Value, true },
        { AppendError.EffectReceiptUnsettled.Value, false },
        { AppendError.SchedulesDelivering.Value, false },
        { AppendError.SchedulesRefused.Value, false },
        { AppendError.SchedulesNotSupported.Value, false },
        { AppendError.BatchNotCommittedAfterRetry.Value, false },
        { AppendError.CompensatedEventNotFound.Value, false },
        { AppendError.EventTypeDoesNotCompensateEventType.Value, false }
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void should_give_the_same_answer_for_every_kind_of_append(string error, bool retryable)
    {
        var single = AppendResult.Failed(CorrelationId.New(), [(AppendError)error]);
        AppendManyResult batch = new() { CorrelationId = CorrelationId.New(), Errors = [(AppendError)error] };
        var keyedSingle = AppendOnceResult.From(new(single));
        var keyedBatch = AppendManyOnceResult.From(new(batch));

        new[] { single.IsRetryable, batch.IsRetryable, keyedSingle.IsRetryable, keyedBatch.IsRetryable }.ShouldEachConformTo(_ => _ == retryable);
        new[] { single.RetryAfter, batch.RetryAfter, keyedSingle.RetryAfter, keyedBatch.RetryAfter }.ShouldEachConformTo(_ => _.HasValue == retryable);
    }
}
