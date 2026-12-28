// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.given;
using Cratis.Json;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_server_ProjectionFuturesStorage;

/// <summary>
/// Takes futures through every state on a database server. The updates decide from the stored state in one statement and set
/// some columns to null, which each provider translates in its own way.
/// </summary>
/// <param name="create">Creates an empty database and returns its connection string.</param>
/// <param name="drop">Drops the database with the given connection string.</param>
/// <param name="configure">Configures the provider.</param>
public abstract class when_parking_and_stripping(
    Func<Task<string>> create,
    Func<string, Task> drop,
    Action<DbContextOptionsBuilder<NamespaceDbContext>, string> configure) : Specification
{
    const string Person = "fictional-person";
    const string Source = "fictional-source";
    static readonly ProjectionId _projectionId = "projection";
    static readonly EventSequenceId _eventSequenceId = "fictional-inbox";
    static readonly DateTimeOffset _created = DateTimeOffset.Parse("2026-05-12T14:00:00Z", CultureInfo.InvariantCulture);
    static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z", CultureInfo.InvariantCulture);
    static readonly DateTimeOffset _later = DateTimeOffset.Parse("2026-05-16T09:00:00Z", CultureInfo.InvariantCulture);
    readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new EnumConverterFactory(),
            new EnumerableConceptAsJsonConverterFactory(),
            new ConceptAsJsonConverterFactory()
        }
    };

    string _connectionString;
    ProjectionFuturesStorage _storage;
    ProjectionFuture _converted;
    ProjectionFuture _stripped;
    int _parked;
    int _parkedAgain;
    ParkedProjectionFuture _afterSave;
    DateTimeOffset? _oldest;
    int _readmitted;
    ProjectionFuture _afterReadmit;
    int _convertedCount;
    ProjectionFuture _reference;
    int _strippedCount;
    int _strippedAgain;
    ParkedProjectionFuture _afterStrip;
    IEnumerable<ParkedFutureScanEntry> _firstPage;
    IEnumerable<ParkedFutureScanEntry> _nextPage;
    string _rows;

    async Task Establish()
    {
        _connectionString = await create();
        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(), () => { }));
        _storage = new("test-store", "test-namespace", database, _options);
        _converted = PersonalFuture.Create(_projectionId, 10, Person, Source, _created);
        _stripped = PersonalFuture.Create(_projectionId, 11, Person, Source, _created);
        await _storage.Save(_projectionId, _converted);
        await _storage.Save(_projectionId, _stripped);
    }

    async Task Because()
    {
        _parked = await _storage.Park(_projectionId, _converted.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        _parkedAgain = await _storage.Park(_projectionId, _converted.Id, ParkReason.PendingCapExceeded, _later);
        await _storage.Save(_projectionId, _converted);
        _afterSave = (await _storage.GetParkedByIds(_projectionId, [_converted.Id])).Single();
        _oldest = await _storage.GetOldestParkedAt(_projectionId);
        _readmitted = await _storage.Readmit(_projectionId, [_converted.Id, _stripped.Id], _later);
        _afterReadmit = (await _storage.GetForProjection(_projectionId)).Single(_ => _.Id == _converted.Id);
        _convertedCount = await _storage.ConvertToReference(_projectionId, PersonalFuture.ReferenceTo(_converted, _eventSequenceId, _created));
        _reference = (await _storage.GetForProjection(_projectionId)).Single(_ => _.Id == _converted.Id);
        _strippedCount = await _storage.StripAndPark(_projectionId, _stripped.Id, ParkReason.PendingCapExceeded, _parkedAt);
        _strippedAgain = await _storage.StripAndPark(_projectionId, _stripped.Id, ParkReason.RetryFailedAfterAge, _later);
        await _storage.Save(_projectionId, _stripped);
        _afterStrip = (await _storage.GetParked(_projectionId, 0, 10)).Single();
        _firstPage = await _storage.GetParkedAfter(_projectionId, null, 10);
        _nextPage = await _storage.GetParkedAfter(_projectionId, _stripped.Id, 10);
        _rows = await Rows();
    }

    async Task Destroy() => await drop(_connectionString);

    [Fact] public void should_park_only_once() => (_parked, _parkedAgain).ShouldEqual((1, 0));
    [Fact] public void should_keep_a_saved_future_parked_as_it_was() => (_afterSave.Reason, _afterSave.ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
    [Fact] public void should_list_the_parked_future_only_before_it_was_passed() => (_firstPage.Single(), _nextPage.Count()).ShouldEqual((new ParkedFutureScanEntry(_stripped.Id, 11, false), 0));
    [Fact] public void should_find_the_oldest_parked_time() => _oldest.ShouldEqual(_parkedAt);
    [Fact] public void should_readmit_only_the_parked_future() => _readmitted.ShouldEqual(1);
    [Fact] public void should_restart_the_age_of_the_readmitted_future() => _afterReadmit.Created.ShouldEqual(_later);
    [Fact] public void should_convert_the_future_to_a_reference() => (_convertedCount, _reference.IsReference, _reference.EventSequenceId).ShouldEqual((1, true, _eventSequenceId));
    [Fact] public void should_strip_only_once() => (_strippedCount, _strippedAgain).ShouldEqual((1, 0));
    [Fact] public void should_keep_the_stripped_future_parked_as_it_was() => (_afterStrip.Future.Id, _afterStrip.Reason, _afterStrip.ParkedAt).ShouldEqual((_stripped.Id, ParkReason.PendingCapExceeded, _parkedAt));
    [Fact] public void should_leave_nothing_about_the_person_in_any_row() => _rows.ShouldNotContain(Person);

    async Task<string> Rows()
    {
        await using var context = CreateContext();
        var rows = await context.ProjectionFutures.ToListAsync();
        return string.Concat(rows.SelectMany(row => context.Entry(row).Properties).Select(_ => $"{_.Metadata.Name}={_.CurrentValue};"));
    }

    NamespaceDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<NamespaceDbContext>();
        configure(builder, _connectionString);
        return new(builder.AddConceptAsSupport().WithoutServiceProviderCaching().Options);
    }
}
