// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class and_the_encryption_key_fence_is_temporarily_unavailable : appending_many_events
{
    AppendManyResult _forOneEvent;
    AppendManyResult _besideAnotherError;

    async Task Because()
    {
        _complianceManager.FailProtectionFor(subject => subject == "source-2" ? KeyFenceFailures.Temporary : null);
        _forOneEvent = await AppendAll();
        _complianceManager.FailProtectionFor(subject => subject switch
        {
            "source-2" => KeyFenceFailures.Temporary,
            "source-3" => new InvalidOperationException("Damaged."),
            _ => null
        });
        _besideAnotherError = await AppendAll();
    }

    [Fact] void should_make_the_batch_retryable() => _forOneEvent.IsRetryable.ShouldBeTrue();
    [Fact] void should_not_make_a_batch_with_another_error_retryable() => _besideAnotherError.IsRetryable.ShouldBeFalse();
    [Fact] void should_report_the_other_error_too() => _besideAnotherError.Errors.Count().ShouldEqual(2);
    [Fact] async Task should_write_nothing_of_either_batch() => await _eventSequenceStorage.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppendToStorage>>());

    Task<AppendManyResult> AppendAll() => _eventSequence.AppendMany(_events, CorrelationId.New(), [], Identity.System, new(new Dictionary<EventSourceId, ConcurrencyScope>()));
}
