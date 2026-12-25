// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.Extensions.Logging;
using SqlSink = Cratis.Chronicle.Storage.Sql.Sinks.Sink;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_time_zone_is_unknown_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_warn_once_for_several_keys()
    {
        var logger = new Warnings();
        await Arrange("XYZ3", logger: logger);

        foreach (var instant in new[] { Summer, Winter, Repeated })
        {
            await Apply(At(instant), 1, Set("count", 1));
        }

        logger.Count.ShouldEqual(1);
    }

    class Warnings : ILogger<SqlSink>
    {
        public int Count { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Count++;
            }
        }
    }
}
