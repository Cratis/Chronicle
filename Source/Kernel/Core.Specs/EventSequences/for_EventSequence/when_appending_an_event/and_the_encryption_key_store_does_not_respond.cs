// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_the_encryption_key_store_does_not_respond : an_event_sequence
{
    AppendResult _result;

    void Establish() => _complianceManager.FailProtectionFor(_ => new EncryptionKeyStoreNotResponding("subject", new TimeoutException()));

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_report_the_fence_as_the_only_error() => _result.Errors.ShouldContainOnly(AppendError.EncryptionKeyFenceUnavailable);
    [Fact] void should_make_the_failure_retryable() => _result.IsRetryable.ShouldBeTrue();
}
