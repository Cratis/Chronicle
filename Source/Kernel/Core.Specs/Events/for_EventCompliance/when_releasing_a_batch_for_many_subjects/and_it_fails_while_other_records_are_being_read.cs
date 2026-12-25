// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_it_fails_while_other_records_are_being_read : given.a_batch_for_many_subjects
{
    readonly EncryptionKeyFenceUnavailable _first = new(new TimeoutException());
    readonly EncryptionKeyFenceUnavailable _last = new(new TimeoutException());
    readonly TaskCompletionSource<EncryptionKeyErasure?> _slow = new();
    readonly TaskCompletionSource<EncryptionKeyErasure?> _slowFailure = new();
    bool _endedWhileReading;
    Exception _error;

    void Establish() => _readFence = subject => subject switch
    {
        "subject-0" => Task.FromException<EncryptionKeyErasure?>(_first),
        "subject-1" => _slow.Task,
        _ => _slowFailure.Task
    };

    async Task Because()
    {
        var release = Release(Events(3));
        _slow.SetResult(null);
        _endedWhileReading = release.IsCompleted;
        _slowFailure.SetException(_last);
        _error = await Catch.Exception(() => release.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System));
    }

    [Fact] void should_not_end_before_the_reads_have() => _endedWhileReading.ShouldBeFalse();
    [Fact] void should_not_load_a_key_afterwards() => _keyLoads.ContainsKey(SubjectAt(1)).ShouldBeFalse();
    [Fact] void should_report_the_failure_that_stopped_it() => Causes(_error).Contains(_first).ShouldBeTrue();
    [Fact] void should_not_report_the_failure_of_the_other_read() => Causes(_error).Contains(_last).ShouldBeFalse();

    static IEnumerable<Exception> Causes(Exception? error)
    {
        for (; error is not null; error = error.InnerException) yield return error;
    }
}
