// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Sequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_the_encryption_key_fence_is_temporarily_unavailable : an_event_sequence_with_idempotency_keys
{
    void Establish() => _complianceManager.FailProtectionFor(_ => KeyFenceFailures.Temporary);

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_make_the_failure_retryable() => AppendOnceResult.From(_result).IsRetryable.ShouldBeTrue();
    [Fact] async Task should_write_nothing() => await ShouldNotWrite();
}
