// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_every_composed_key_store_is_temporarily_unavailable : an_event_sequence
{
    AppendResult _result;

    void Establish() => _complianceManager.FailProtectionFor(_ => new EncryptionKeyStorageUnavailable("subject", [KeyFenceFailures.Temporary, KeyFenceFailures.Temporary]));

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_make_the_failure_retryable() => _result.IsRetryable.ShouldBeTrue();
}
