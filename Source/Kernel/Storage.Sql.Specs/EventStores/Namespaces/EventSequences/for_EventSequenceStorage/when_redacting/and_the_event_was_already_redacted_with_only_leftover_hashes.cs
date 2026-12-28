// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_redacting;

public class and_the_event_was_already_redacted_with_only_leftover_hashes : given.an_event_with_revision_history
{
    async Task Establish()
    {
        await using var context = CreateContext();
        await context.Events.ExecuteUpdateAsync(setters => setters.SetProperty(_ => _.Type, GlobalEventTypes.Redaction).SetProperty(_ => _.Content, "{\"1\":{}}"));
    }

    async Task Because()
    {
        await _storage.Redact(EventSequenceNumber.First, "reason", CorrelationId.New(), [], [], DateTimeOffset.UtcNow);
        await Read();
    }

    [Fact] void should_clear_the_content_hashes() => _entry.ContentHashes.ShouldBeEmpty();
}
