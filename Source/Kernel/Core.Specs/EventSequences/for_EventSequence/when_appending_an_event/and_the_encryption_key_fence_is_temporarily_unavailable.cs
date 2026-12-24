// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_the_encryption_key_fence_is_temporarily_unavailable : an_event_sequence
{
    readonly RecordingEventSequenceLogger _logger = new();
    bool _available;
    AppendResult _result;
    AppendResult _retried;

    public and_the_encryption_key_fence_is_temporarily_unavailable() => _eventSequenceLogger = _logger;

    void Establish() => _complianceManager.FailProtectionFor(_ => _available ? null : KeyFenceFailures.Temporary);

    async Task Because()
    {
        _result = await AppendAnEvent();
        _available = true;
        _retried = await AppendAnEvent();
    }

    [Fact] void should_report_the_fence_as_the_only_error() => _result.Errors.ShouldContainOnly(AppendError.EncryptionKeyFenceUnavailable);
    [Fact] void should_make_the_failure_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_suggest_a_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(1));
    [Fact] void should_log_the_actual_failure() => _logger.Exceptions.Single().InnerException.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
    [Fact] void should_append_the_unchanged_retry() => _retried.IsSuccess.ShouldBeTrue();
    [Fact] void should_have_spent_no_sequence_number_on_the_failure() => _retried.SequenceNumber.ShouldEqual(Concepts.Events.EventSequenceNumber.First);
}
