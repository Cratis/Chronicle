// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sql.Sinks;

using KernelFailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_round_tripping;

[Collection(PostgreSqlCollection.Name)]
public class with_postgresql_recovery_state(PostgreSqlFixture fixture) : Specification
{
    string _connectionString;
    FailedPartitionStorage _storage;
    KernelFailedPartition _partition;
    KernelFailedPartition _restored;

    async Task Establish()
    {
        _connectionString = await fixture.CreateMigratedDatabase<NamespaceDbContext>();

        var database = Substitute.For<IDatabase>();
        database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(CreateContext(), () => { })));
        _storage = new(EventStoreName.System, EventStoreNamespaceName.Default, database);
        _partition = new()
        {
            ObserverId = "observer",
            Partition = "partition",
            IsQuarantined = true,
            WebhookDisposition = WebhookFailureDisposition.Gone,
            WebhookRecoveryId = Guid.Parse("d41d0b25-f1e7-4da1-97eb-e64d3fa6b104"),
            ReplayEpoch = Guid.Parse("aaaaaaaa-0000-0000-0000-00000000000b"),
            AttemptsBeforeBudgetReset = 1,
            RecoveryCursor = new(new(51), FailedPartitionRecoveryMode.Replay, new(80)),
            RecoveryOwner = new(Guid.NewGuid(), Guid.NewGuid(), 3, FailedPartitionRecoveryState.Resuming, 7),
            Hold = new(FailedPartitionHoldReason.WaitingForHandler, new("event-a"), new(2026, 10, 17, 12, 0, 0, TimeSpan.Zero)),
            Attempts =
            [
                new() { SequenceNumber = new(49), Kind = FailureKind.Handling },
                new() { SequenceNumber = new(50), Kind = FailureKind.Handling }
            ]
        };
    }

    async Task Because()
    {
        await _storage.Save("observer", new() { Partitions = [_partition] });
        _restored = (await _storage.GetFor((ObserverId)"observer")).Partitions.Single();
    }

    [Fact] void should_keep_the_exact_cursor_and_replay_boundary() => _restored.RecoveryCursor.ShouldEqual(_partition.RecoveryCursor);
    [Fact] void should_keep_the_whole_recovery_owner() => _restored.RecoveryOwner.ShouldEqual(_partition.RecoveryOwner);
    [Fact] void should_keep_the_hold_reason_type_and_start() => _restored.Hold.ShouldEqual(_partition.Hold);
    [Fact] void should_keep_attempts() => _restored.Attempts.Count().ShouldEqual(2);
    [Fact] void should_keep_the_last_attempt() => _restored.LastAttempt.SequenceNumber.Value.ShouldEqual(50UL);
    [Fact] void should_keep_the_attempts_before_the_budget_reset() => _restored.AttemptsBeforeBudgetReset.ShouldEqual(1);
    [Fact] void should_keep_the_current_retry_budget() => _restored.AttemptsInCurrentBudget.ShouldEqual(1);
    [Fact] void should_keep_quarantine() => _restored.IsQuarantined.ShouldBeTrue();
    [Fact] void should_keep_the_replay_epoch() => _restored.ReplayEpoch.ShouldEqual(new ReplayEpoch(Guid.Parse("aaaaaaaa-0000-0000-0000-00000000000b")));
    [Fact] void should_keep_explicit_webhook_policy() => _restored.WebhookDisposition.ShouldEqual(WebhookFailureDisposition.Gone);
    [Fact] void should_keep_the_webhook_recovery_id() => _restored.WebhookRecoveryId.ShouldEqual(_partition.WebhookRecoveryId);

    async Task Destroy() => await fixture.DropDatabase(_connectionString);

    NamespaceDbContext CreateContext() => new(SpecDbContextOptions.Kernel<NamespaceDbContext>(_connectionString));
}
