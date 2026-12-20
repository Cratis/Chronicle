// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_job_runs_in_another_namespace : given.a_backfill
{
    IEventSequenceStorage _customSequence;

    void Establish()
    {
        _namespace = "tenant-b";
        var namespaceStorage = _storage.GetEventStore("store").GetNamespace(_namespace);
        EventSequenceId customId = "orders";
        namespaceStorage.GetEventSequences().Returns([customId]);
        RegisterSequence(EventSequenceId.Log, namespaceStorage);
        _customSequence = RegisterSequence(customId, namespaceStorage);
    }

    async Task Because() => await Perform();

    [Fact] async Task should_read_sequences_of_that_namespace() => await VerifyScansFromTheBeginning(1, _customSequence);
    [Fact] async Task should_not_read_the_default_namespace() => await VerifyScansFromTheBeginning(0);
}
