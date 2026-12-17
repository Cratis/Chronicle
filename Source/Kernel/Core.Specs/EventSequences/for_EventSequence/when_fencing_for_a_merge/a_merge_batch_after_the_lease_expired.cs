// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class a_merge_batch_after_the_lease_expired : given.an_idempotent_batch
{
    readonly Guid _token = Guid.NewGuid();
    readonly given.MovableClock _clock = new();
    IdempotentAppendResult _foreignAppend;

    protected override TimeProvider EventTimeProvider => _clock;

    async Task Establish() => await _eventSequence.FenceForMerge(_token, [_eventSourceId]);

    async Task Because()
    {
        _clock.Now += TimeSpan.FromMinutes(5);
        _batchResult = await _eventSequence.AppendMergeBatch(_token, [_request], [_key], CorrelationId.New(), [], Identity.System, _batchScopes);
        _foreignAppend = await AppendKeyed();
    }

    [Fact] void should_refuse_the_merge_batch() => _batchResult.Result.Errors.ShouldContainOnly(AppendError.MergeFenceLost);
    [Fact] void should_only_store_the_foreign_append() => _writes.ShouldEqual(1);
    [Fact] void should_allow_foreign_appends_again() => _foreignAppend.IsSuccess.ShouldBeTrue();
}
