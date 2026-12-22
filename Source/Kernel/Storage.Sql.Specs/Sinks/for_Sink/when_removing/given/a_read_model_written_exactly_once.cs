// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing.given;

public abstract class a_read_model_written_exactly_once<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    Task Establish() => _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
}
