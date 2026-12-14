// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

public abstract class a_postgresql_event_batch(PostgreSqlFixture fixture) : Specification
{
    const int BatchSize = 100;
    readonly IEventTypesStorage _eventTypes = Substitute.For<IEventTypesStorage>();
    string _connectionString;
    protected IIdentityStorage Identities { get; } = Substitute.For<IIdentityStorage>();
    protected EventSequenceStorageHost Host { get; private set; }
    protected EventSequenceStorage Storage { get; private set; }
    protected IReadOnlyList<EventToAppendToStorage> Batch { get; } = Enumerable.Range(1, BatchSize).Select(number => Event((ulong)number)).ToArray();

    async Task Establish()
    {
        Identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _connectionString = await fixture.CreateDatabase();
        Host = CreateHost();
        Storage = (EventSequenceStorage)Host.Open();
    }

    async Task Destroy()
    {
        Host?.Dispose();
        if (_connectionString is not null) await fixture.DropDatabase(_connectionString);
    }

    protected static EventToAppendToStorage Event(ulong number)
    {
        var occurred = new DateTimeOffset(2026, 1, 1, 12, 34, 56, TimeSpan.Zero).AddTicks(1234567);
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["amount"] = 12.5m;
        var original = new ExpandoObject();
        ((IDictionary<string, object?>)original)["amount"] = "12.50";
        return new EventToAppendToStorage(
            number,
            "customer",
            "account-1",
            "billing",
            "invoices",
            new EventType("payment", 2),
            CorrelationId.New(),
            [new Causation(occurred, "command", new Dictionary<string, string> { ["source"] = "billing" })],
            [new IdentityId(Guid.NewGuid())],
            [new Tag("private")],
            occurred,
            content,
            "current-hash",
            new Subject("account-owner"))
        {
            EventSource = "billing-events",
            CompensationFor = 0UL,
            Identity = new EventPublication($"payment-{number}", $"intent-{number}"),
            NamedTags = [new NamedTag(new TagName("region"), "west")],
            GenerationalContent = new Dictionary<EventTypeGeneration, ExpandoObject> { [1] = original, [2] = content },
            ContentHashes = new Dictionary<EventTypeGeneration, EventHash> { [1] = "original-hash", [2] = "current-hash" }
        };
    }

    protected EventSequenceStorageHost CreateHost(params IInterceptor[] interceptors) => new(
        builder => builder.UseNpgsql(_connectionString, options => options.EnableRetryOnFailure()).WithoutServiceProviderCaching(),
        null,
        Identities,
        _eventTypes,
        interceptors);

    protected async Task<(int Events, int Tags)> ReadCounts(EventSequenceStorageHost? host = null)
    {
        await using var context = (host ?? Host).CreateContext();
        return (await context.Events.CountAsync(), await context.NamedTags.CountAsync(tag => tag.EventSequenceId == context.TableName));
    }
}
