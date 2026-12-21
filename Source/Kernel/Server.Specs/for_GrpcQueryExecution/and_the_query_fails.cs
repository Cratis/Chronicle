// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Runtime.ExceptionServices;
using Cratis.Arc;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventStores;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using EventStoresService = Cratis.Chronicle.Services.EventStores.EventStores;

namespace Cratis.Chronicle.Server.for_GrpcQueryExecution;

public class and_the_query_fails : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_return_a_generic_failure_and_log_the_original(bool observable)
    {
        var exception = ExceptionDispatchInfo.SetCurrentStackTrace(new InvalidOperationException("Internal detail"));
        var storage = Substitute.For<IStorage>();
        storage.GetEventStores().Returns(Task.FromException<IEnumerable<EventStoreName>>(exception));
        using var stores = new Subject<IEnumerable<EventStoreName>>();
        stores.OnError(exception);
        storage.ObserveEventStores().Returns(stores);
        await using var services = new ServiceCollection().BuildServiceProvider();
        var logger = new RecordingLogger();
        var service = new EventStoresService(
            Substitute.For<ICommandPipeline>(),
            Substitute.For<IGrainFactory>(),
            storage,
            Substitute.For<IEventStoreInitialization>(),
            services,
            logger);

        var result = observable ? await service.ObserveEventStores().SingleAsync() : await service.AllEventStores();

        result.IsSuccess.ShouldBeFalse();
        result.CorrelationId.ShouldNotEqual(Guid.Empty);
        result.ExceptionMessages.ShouldEqual<string>([ExceptionDetailRedactor.RedactedMessage]);
        result.ExceptionStackTrace.ShouldBeEmpty();
        var entry = logger.Entries.Single();
        ReferenceEquals(entry.Exception, exception).ShouldBeTrue();
        entry.CorrelationId.ShouldEqual(result.CorrelationId);
    }

    sealed class RecordingLogger : ILogger<EventStoresService>
    {
        public List<(Exception? Exception, Guid? CorrelationId)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error && state is IReadOnlyList<KeyValuePair<string, object?>> fields)
            {
                Entries.Add((exception, fields.FirstOrDefault(field => field.Key == "CorrelationId").Value as Guid?));
            }
        }
    }
}
