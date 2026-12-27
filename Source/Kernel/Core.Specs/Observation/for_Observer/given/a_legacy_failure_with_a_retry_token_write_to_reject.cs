// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_legacy_failure_with_a_retry_token_write_to_reject : when_manually_starting_partition_recovery.given.failures_from_an_earlier_version
{
    readonly IStorage<FailedPartitions> _retryTokenStorage = Substitute.For<IStorage<FailedPartitions>, IStorageStats>();

    protected bool _writeThrew;
    protected Guid? _storedToken;
    protected string ReminderName => Observer.PartitionReminderName(_failure.Id);

    public a_legacy_failure_with_a_retry_token_write_to_reject()
    {
        ((IStorageStats)_retryTokenStorage).Stats.Returns(new TestStorageStats());
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _retryTokenStorage : null!;
    }

    async Task Establish() => await _observer.RegisterOrUpdateReminder(ReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

    protected void RejectFirstWrite(Func<Exception> createError) => _retryTokenStorage.WriteStateAsync().Returns(_ =>
    {
        if (!_writeThrew)
        {
            var error = createError();
            _writeThrew = true;
            return Task.FromException(error);
        }

        // Keep a snapshot, not a reference to the failure the activation edits in place.
        _storedToken = _failure.RetryStart?.Token;
        return Task.CompletedTask;
    });
}
