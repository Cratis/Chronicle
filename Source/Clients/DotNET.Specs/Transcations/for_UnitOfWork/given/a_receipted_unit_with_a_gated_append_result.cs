// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.given;

public class a_receipted_unit_with_a_gated_append_result : a_receipted_unit
{
    static readonly TimeSpan _gateTimeout = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource _commitEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseCommit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _readEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _enumerations;

    protected virtual IEnumerable<ConcurrencyViolation> ConcurrencyViolations => [];

    protected async Task<T> RollbackDuringRead<T>(Func<T> readRetryHint)
    {
        var commit = Task.Run(_unitOfWork.Commit);
        Task<T>? read = null;
        try
        {
            await _commitEntered.Task.WaitAsync(_gateTimeout);
            read = Task.Run(readRetryHint);
            await _readEntered.Task.WaitAsync(_gateTimeout);
            await _unitOfWork.Rollback().WaitAsync(_gateTimeout);
            _releaseRead.SetResult();
            return await read.WaitAsync(_gateTimeout);
        }
        finally
        {
            _releaseRead.TrySetResult();
            _releaseCommit.TrySetResult();
            await Task.WhenAll(commit, read ?? Task.CompletedTask).WaitAsync(_gateTimeout);
        }
    }

    void Establish()
    {
        _unitOfWork.UseEffectReceipt(_key);
        _unitOfWork.AddEvent(EventSequenceId.Log, "source", "created", Causation.Unknown());

        var result = new AppendManyResult
        {
            CorrelationId = _correlationId,
            ConstraintViolations = GateConstraintViolations(),
            ConcurrencyViolations = ConcurrencyViolations,
            Errors = [AppendError.EventSourceIsBeingMerged],
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        };
        ((IEventSequenceWithEffectReceipts)_eventSequence).AppendManyWithEffectReceipt(
            Arg.Any<IEnumerable<EventForEventSourceId>>(),
            Arg.Any<IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>>(),
            Arg.Any<Contracts.Occurrences.EffectReceipt>(),
            Arg.Any<ReadProtectionCommit>()).Returns(result);
    }

    IEnumerable<ConstraintViolation> GateConstraintViolations()
    {
        // The receipt checks success after publication. The retry getter is the second reader.
        switch (Interlocked.Increment(ref _enumerations))
        {
            case 1:
                _commitEntered.SetResult();
                _releaseCommit.Task.WaitAsync(_gateTimeout).GetAwaiter().GetResult();
                break;
            case 2:
                _readEntered.SetResult();
                _releaseRead.Task.WaitAsync(_gateTimeout).GetAwaiter().GetResult();
                break;
        }
        yield break;
    }
}
