// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_protecting_it_fails_for_good : an_event_sequence
{
    readonly List<AppendResult> _results = [];

    async Task Because()
    {
        Exception[] failures =
        [
            new EncryptionKeyFenceUnavailable("subject"),
            new EncryptionKeyFenceWriteOutcomeUnknown("subject", new TimeoutException()),
            EncryptionKeyFenceUnavailable.FromFailures([KeyFenceFailures.Temporary, new EncryptionKeyFenceUnavailable("subject")]),
            new EncryptionKeyStorageUnavailable("subject", [KeyFenceFailures.Temporary, new InvalidOperationException()]),
            new EncryptionKeyErased("subject", new(1u, [], false)),
            new TimeoutException()
        ];
        foreach (var failure in failures)
        {
            _complianceManager.FailProtectionFor(_ => failure);
            _results.Add(await AppendAnEvent());
        }
    }

    [Fact] void should_fail_every_append() => _results.ShouldEachConformTo(_ => _.HasErrors);
    [Fact] void should_not_make_any_failure_retryable() => _results.Exists(_ => _.IsRetryable).ShouldBeFalse();
    [Fact] void should_not_report_any_as_an_unavailable_fence() => _results.SelectMany(_ => _.Errors).ShouldNotContain(AppendError.EncryptionKeyFenceUnavailable);
}
