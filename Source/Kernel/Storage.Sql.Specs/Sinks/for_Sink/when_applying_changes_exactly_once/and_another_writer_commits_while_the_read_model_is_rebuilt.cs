// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// A write that commits between the statements of a rebuild may lose its position, but never its document while the position stays.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISqlSinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_another_writer_commits_while_the_read_model_is_rebuilt<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    readonly SqlCommandCapture _capture = new();
    readonly Key _otherKey = new("counter-2", ArrayIndexers.NoIndexers);
    ISink _otherSink;
    object? _instance;

    protected abstract THarness CreateHarness(SqlCommandCapture capture);

    protected sealed override THarness CreateSqlHarness() => CreateHarness(_capture);

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
        _otherSink = _sqlHarness.CreateSink(CreateReadModelDefinition());
        (await _otherSink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document)).ShouldBeTrue();
        _capture.AfterCommand(
            sql => sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase),
            _ => _otherSink.ApplyChanges(_otherKey, ChangesetSettingCountTo(1), 11UL, SinkWriteMode.ExactlyOnce));
    }

    async Task Because()
    {
        await _sink.PrepareInitialRun();
        await _otherSink.ApplyChanges(_otherKey, ChangesetSettingCountTo(1), 11UL, SinkWriteMode.ExactlyOnce);
        _instance = await _sink.FindOrDefault(_otherKey);
    }

    [Fact] public void should_hold_what_the_redelivered_event_wrote() => _instance.ShouldNotBeNull();
}
