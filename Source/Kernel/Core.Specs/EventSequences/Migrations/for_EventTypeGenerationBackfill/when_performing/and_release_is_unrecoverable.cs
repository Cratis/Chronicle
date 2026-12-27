// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

[PerFactSpecificationLifecycle]
public class and_release_is_unrecoverable : given.a_backfill
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_skip_only_when_the_revision_was_recorded(bool recorded)
    {
        _eventNumbers = [0, 1];
        var failure = new EncryptionKeyUnrecoverable(1, new CryptographicException()) { RevisionWasRecorded = recorded };
        var error = new SchemaMetadataActionFailed(SchemaMetadataActionFailed.ReleaseAction, "property", "owner", failure);
        var attempts = 0;
        _migrationFailure = () => ++attempts == 1 ? error : null;

        await Perform();

        _writes.Count.ShouldEqual(recorded ? 1 : 0);
        ErrorMessages.Any(message => message.Contains($"{EventSequenceId.Log}#0", StringComparison.Ordinal)).ShouldEqual(recorded);
    }
}
