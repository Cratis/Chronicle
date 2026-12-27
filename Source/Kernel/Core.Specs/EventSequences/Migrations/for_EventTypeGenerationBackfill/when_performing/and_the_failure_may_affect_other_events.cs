// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

[PerFactSpecificationLifecycle]
public class and_the_failure_may_affect_other_events : given.a_backfill
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task should_stop_without_reporting_a_skip_when_storage_is_unavailable(bool transient, bool keyStorageUnavailable)
    {
        Exception cause;
        if (transient)
        {
            cause = new TimeoutException();
            _storageErrors.IsTransient(cause).Returns(true);
            _migrationFailure = () => cause;
        }
        else
        {
            cause = keyStorageUnavailable
                ? new EncryptionKeyStorageUnavailable("owner", [new TimeoutException()])
                : new EncryptionKeyFenceUnavailable(new TimeoutException());
            _migrationFailure = () => Wrap(cause);
        }

        await AssertStopped(cause.GetType().Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_stop_without_claiming_an_outage_for_an_unproven_protection_failure(bool unrecoverable)
    {
        Exception cause = unrecoverable ? new EncryptionKeyUnrecoverable(1, new CryptographicException()) : new InvalidOperationException();
        _migrationFailure = () => Wrap(cause);

        await AssertStopped(cause.GetType().Name);
        ErrorMessages.ShouldContain(message => message.Contains("could not be tied to one event", StringComparison.Ordinal));
    }

    static SchemaMetadataActionFailed Wrap(Exception cause) => new(SchemaMetadataActionFailed.ReleaseAction, "property", "owner", cause);

    async Task AssertStopped(string exceptionType)
    {
        _eventNumbers = [0, 1];
        await Perform();

        await _sequence.DidNotReceive().GetStoredGenerations(1);
        ErrorMessages.ShouldContain(message => message.Contains("no event is reported as skipped", StringComparison.OrdinalIgnoreCase));
        ErrorMessages.ShouldContain(message => message.Contains("RerunEventTypeGenerationBackfill", StringComparison.Ordinal));
        ErrorMessages.ShouldContain(message => message.Contains(exceptionType, StringComparison.Ordinal));
    }
}
