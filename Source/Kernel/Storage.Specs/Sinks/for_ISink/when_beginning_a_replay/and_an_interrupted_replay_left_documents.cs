// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_beginning_a_replay;

/// <summary>
/// Beginning again discards documents written before a replay was interrupted without being ended.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_an_interrupted_replay_left_documents<THarness> : for_ISink.given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    readonly Key _leftover = new("leftover", ArrayIndexers.NoIndexers);
    bool _wroteBothDocuments;
    int? _rebuiltCount;
    bool _leftoverSurvived;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(5), 40UL);
        await _sink.BeginReplay(ReplayContext());
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 41UL);
        await _sink.ApplyChanges(_leftover, ChangesetSettingCountTo(2), 42UL);
        await _sink.FlushBulk();
        _wroteBothDocuments = await CurrentCountOrNull() == 1 && await _sink.FindOrDefault(_leftover) is not null;
    }

    async Task Because()
    {
        await _sink.BeginReplay(ReplayContext());
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(3), 43UL);
        await _sink.EndReplay(ReplayContext());
        _rebuiltCount = await CurrentCountOrNull();
        _leftoverSurvived = await _sink.FindOrDefault(_leftover) is not null;
    }

    [Fact]
    public void should_only_promote_the_document_written_after_starting_over()
    {
        _wroteBothDocuments.ShouldBeTrue();
        _rebuiltCount.ShouldEqual(3);
        _leftoverSurvived.ShouldBeFalse();
    }
}
