// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_envelope_binding_fails : given.a_backfill
{
    int _attempts;

    void Establish()
    {
        _eventNumbers = [0, 1];
        _migrationFailure = () => ++_attempts == 1
            ? new SchemaMetadataActionFailed(SchemaMetadataActionFailed.ReleaseAction, "property", "owner", new EncryptionEnvelopeBindingFailed("binding failed"))
            : null;
    }

    async Task Because() => await Perform();

    [Fact] void should_add_the_later_event() => _writes.Select(write => write.SequenceNumber.Value).SequenceEqual([1UL]).ShouldBeTrue();
    [Fact] void should_report_the_skipped_event() => ErrorMessages.ShouldContain(message => message.Contains($"{EventSequenceId.Log}#0", StringComparison.Ordinal));
}
