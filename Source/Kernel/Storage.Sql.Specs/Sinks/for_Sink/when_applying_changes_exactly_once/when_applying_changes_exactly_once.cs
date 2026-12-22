// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.Schema;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_in_one_transaction.given;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>Exercises the applied ledger through the sink on each supported database.</summary>
/// <typeparam name="THarness">The database harness.</typeparam>
[PerFactSpecificationLifecycle]
public abstract class when_applying_changes_exactly_once<THarness> : a_cycle_with_failure_injection<THarness>
    where THarness : ISqlSinkHarness
{
    static readonly ProjectionSinkWriter _writer = new("projection", EventSequenceId.Log);

    [Theory]
    [InlineData("J", 10, true, 20)]
    [InlineData("R", 10, true, 20)]
    [InlineData("R", 15, false, 15)]
    public async Task should_distinguish_a_redelivery_from_a_late_first_delivery(string partition, int sequence, bool superseded, int expected)
    {
        (await _sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins)).ShouldBeTrue();
        await Deliver(_sink, "R", "R", 10, Set(("joinId", "J"), ("x", 10)));
        await Deliver(_sink, "J", "J", 10, Join("joinId", "J", ("x", 10)));
        await Deliver(_sink, "J", "J", 20, Join("joinId", "J", ("x", 20)));

        var changes = partition == "J" ? (Change)Join("joinId", "J", ("x", sequence)) : Set(("joinId", "J"), ("x", sequence));
        var result = await Deliver(_sink, partition, partition, (ulong)sequence, changes);

        result.IsSuperseded.ShouldEqual(superseded);
        (await Value("R")).ShouldEqual(expected);
    }

    [Fact]
    public async Task should_ignore_and_leave_the_ledger_unchanged_for_unconditional_writes()
    {
        await Deliver(_sink, "R", "R", 10, Set(("x", 10)));

        (await Write(_sink, "R", "R", 20, SinkWriteMode.Always, Set(("x", 20)))).IsSuperseded.ShouldBeFalse();
        (await Write(_sink, "R", "R", 10, SinkWriteMode.Always, Set(("x", 11)))).IsSuperseded.ShouldBeFalse();
        (await Value("R")).ShouldEqual(11);
        (await Deliver(_sink, "R", "R", 10, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
        (await Deliver(_sink, "R", "R", 15, Set(("x", 15)))).IsSuperseded.ShouldBeFalse();
    }

    [Fact]
    public async Task should_not_apply_a_collapsing_event_twice_but_apply_a_late_partition()
    {
        await Write(_sink, "A", "counter", 20, SinkWriteMode.ExactlyOnce, Set(("x", 1)));
        await Write(_sink, "B", "counter", 10, SinkWriteMode.ExactlyOnce, Set(("x", await Value("counter") + 1)));

        (await Write(_sink, "A", "counter", 20, SinkWriteMode.ExactlyOnce, Set(("x", await Value("counter") + 1)))).IsSuperseded.ShouldBeTrue();
        (await Value("counter")).ShouldEqual(2);
    }

    [Fact]
    public async Task should_roll_back_the_claim_and_all_writes_when_a_later_write_fails()
    {
        await Deliver(_sink, "R", "R", 1, Set(("joinId", "J"), ("x", 1)));
        _capture.ThrowBeforeCommand(IsReadModelInsert, new InvalidOperationException("injected"));
        Change[] changes = [KeyedFromJoin("joinId", "J", ("x", 8)), Set(("x", 9))];

        (await Catch.Exception(() => Deliver(_sink, "N", "N", 2, changes))).ShouldNotBeNull();
        (await Value("R")).ShouldEqual(1);
        (await Row("N")).ShouldBeNull();

        (await Deliver(_sink, "N", "N", 2, changes)).IsSuperseded.ShouldBeFalse();
        (await Value("R")).ShouldEqual(8);
        (await Value("N")).ShouldEqual(9);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task should_recheck_the_ledger_after_a_competing_insert(int competingSequence)
    {
        await Deliver(_sink, "seed", "seed", 1, Set(("x", 1)));
        _capture.BeforeCommand(command => SqlCommandCapture.CountStatements(command, "INSERT INTO", WellKnownTableNames.SinkAppliedPositions) > 0, async command =>
        {
            if (IsSqlite)
            {
                // A second SQLite connection cannot write through this transaction's lock. Inject the unique-key
                // conflict on its own connection and let rollback remove the injected competing row.
                var hash = Sink.RootJoinPartitionKey((Key)"incoming", _writer);
                var stored = unchecked((long)((ulong)competingSequence ^ (1UL << 63)));
                await ExecuteOn(command, $"INSERT INTO {WellKnownTableNames.SinkAppliedPositions} (ReadModelKey, PartitionKey, ReadModel, Partition, EventSequenceNumber) SELECT ReadModelKey, '{hash}', ReadModel, 'incoming', {stored} FROM {WellKnownTableNames.SinkAppliedPositions} WHERE Partition = 'seed'");
            }
            else
            {
                await Deliver(AnotherSink(), "incoming", "row", (ulong)competingSequence, Set(("x", competingSequence)));
            }
        });

        var result = await Deliver(_sink, "incoming", "row", 3, Set(("x", 30)));
        var competitorAlreadyAppliedIt = !IsSqlite && competingSequence == 3;
        result.IsSuperseded.ShouldEqual(competitorAlreadyAppliedIt);
        (await Value("row")).ShouldEqual(competitorAlreadyAppliedIt ? 3 : 30);
        (await Deliver(_sink, "incoming", "row", 3, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
    }

    [Fact]
    public async Task should_reapply_the_cleared_partition_without_clearing_its_neighbor()
    {
        await Deliver(_sink, "R", "R", 10, Set(("x", 10)));
        await Deliver(_sink, "R", "R", 20, Set(("x", 20)));
        await Deliver(_sink, "N", "N", 30, Set(("x", 30)));

        await _sink.ClearAppliedPartition(new Key("R", ArrayIndexers.NoIndexers), _writer);

        (await Deliver(_sink, "R", "R", 10, Set(("x", 11)))).IsSuperseded.ShouldBeFalse();
        (await Value("R")).ShouldEqual(11);
        (await Deliver(_sink, "R", "R", 20, Set(("x", 21)))).IsSuperseded.ShouldBeFalse();
        (await Value("R")).ShouldEqual(21);
        (await Deliver(_sink, "N", "N", 30, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_apply_and_clear_positions_independently_for_each_writer(bool differentProjection)
    {
        var otherWriter = differentProjection
            ? _writer with { ProjectionId = "another-projection" }
            : _writer with { EventSequenceId = "another-sequence" };
        var partition = new Key("X", ArrayIndexers.NoIndexers);
        await Deliver(_sink, "X", "row", 100, Set(("x", 1)));
        (await Value("row")).ShouldEqual(1);
        (await _sink.ApplyRootJoinChanges((Key)"row", ChangesFor("X", 100, Set(("x", 2))), 100, otherWriter)).IsSuperseded.ShouldBeFalse();
        (await Value("row")).ShouldEqual(2);
        (await Deliver(_sink, "X", "row", 100, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();

        await _sink.ClearAppliedPartition(partition, _writer);

        (await _sink.ApplyRootJoinChanges((Key)"row", ChangesFor("X", 100, Set(("x", -1))), 100, otherWriter)).IsSuperseded.ShouldBeTrue();
        (await Deliver(_sink, "X", "row", 100, Set(("x", 3)))).IsSuperseded.ShouldBeFalse();
        (await Value("row")).ShouldEqual(3);
    }

    [Theory]
    [InlineData("initial run")]
    [InlineData("remove")]
    [InlineData("replay")]
    public async Task should_admit_the_old_event_again_when_rebuilding(string rebuild)
    {
        await Deliver(_sink, "R", "R", 10, Set(("x", 10)));
        var sink = _sink;
        var replay = new ReplayContext(new ReadModelType("cycle-read-model", ReadModelGeneration.First), TableName, $"{TableName}-revert", DateTimeOffset.UtcNow);
        switch (rebuild)
        {
            case "initial run":
                await sink.PrepareInitialRun();
                break;
            case "remove":
                await sink.Remove(TableName);
                sink = AnotherSink();
                break;
            default:
                await sink.BeginReplay(replay);
                break;
        }

        (await Deliver(sink, "R", "R", 10, Set(("x", 11)))).IsSuperseded.ShouldBeFalse();
        if (rebuild == "replay")
        {
            await sink.LeaveReplay();
            (await Deliver(sink, "R", "R", 10, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
            (await Value("R")).ShouldEqual(10);

            await sink.ResumeReplay(replay);
            (await Deliver(sink, "R", "R", 10, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
            await sink.EndReplay(replay);
            (await Deliver(sink, "R", "R", 10, Set(("x", -1)))).IsSuperseded.ShouldBeTrue();
            (await Value("R")).ShouldEqual(11);
        }
    }

    [Fact]
    public async Task should_refuse_an_unprovisioned_schema_without_creating_it_then_allow_idempotent_provisioning()
    {
        // Create the backing database through the harness, but do not use a ledger write yet.
        await Apply("seed", 1, Set(("x", 1)));
        await using var context = OpenInspectionContext();
        await Execute($"DROP TABLE IF EXISTS {WellKnownTableNames.SinkAppliedPositions}");

        (await Catch.Exception(() => SinkAppliedPositionSchema.Validate(context))).ShouldBeOfExactType<SchemaNotCurrent>();
        (await Catch.Exception(() => SinkAppliedPositionSchema.Validate(context))).ShouldBeOfExactType<SchemaNotCurrent>();
        await using var services = new ServiceCollection()
            .AddSingleton<ITableMigrator<DbContext>>(new TableMigrator<DbContext>(NullLogger<TableMigrator<DbContext>>.Instance))
            .BuildServiceProvider();
        await SinkAppliedPositionSchema.Provision(context, services);
        await SinkAppliedPositionSchema.Provision(context, services);
        await SinkAppliedPositionSchema.Validate(context);
    }

    protected static Task<SinkWriteResult> Deliver(ISink sink, string partition, string key, ulong sequence, params Change[] changes) =>
        sink.ApplyRootJoinChanges((Key)key, ChangesFor(partition, sequence, changes), sequence, _writer);

    protected async Task<int> Value(string key) => Convert.ToInt32((await Row(key))!["x"]);

    static Task<SinkWriteResult> Write(ISink sink, string partition, string key, ulong sequence, SinkWriteMode mode, params Change[] changes) =>
        sink.ApplyChangesWithResult((Key)key, ChangesFor(partition, sequence, changes), sequence, mode);

    static IChangeset<AppendedEvent, ExpandoObject> ChangesFor(string partition, ulong sequence, params Change[] changes)
    {
        var incoming = new AppendedEvent(EventContext.Empty with { EventSourceId = partition, SequenceNumber = sequence }, new ExpandoObject());
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Incoming.Returns(incoming);
        changeset.Changes.Returns(changes);
        return changeset;
    }
}
