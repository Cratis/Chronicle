// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_cancelled_during_migration : given.a_backfill
{
    readonly CancellationTokenSource _stop = new();
    int _attempts;

    void Establish()
    {
        _eventNumbers = [0, 1];
        _cancellationToken = _stop.Token;
        _migrationFailure = () =>
        {
            _stop.Cancel();
            _attempts++;
            return new OperationCanceledException(_cancellationToken);
        };
    }

    async Task Because() => await Perform();

    [Fact] void should_report_cancellation_without_a_partial_result() => (_result.TryGetError(out var error) && error.Cancelled && !error.HasPartialResult).ShouldBeTrue();
    [Fact] void should_not_attempt_another_event() => _attempts.ShouldEqual(1);

    void Destroy() => _stop.Dispose();
}
