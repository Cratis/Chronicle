// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDatabaseRelease;

/// <summary>
/// An exit decrements to zero while admission is open; before it decides whether to signal the drain, a new operation
/// is admitted and admission closes. The stale exit must not complete the drain of the operation still admitted.
/// </summary>
public class when_an_exit_races_a_close : Specification
{
    MongoDatabaseRelease _release;
    MongoAdmission _first;
    MongoAdmission _second;
    Task _drained;
    bool _drainedWhileSecondAdmitted;

    void Establish()
    {
        _release = new("orders+es+acme");
        _first = _release.Admit();
        _release.AfterExitDecrement = () =>
        {
            _release.AfterExitDecrement = null;
            _second = _release.Admit();
            _drained = _release.Close();
        };
    }

    void Because()
    {
        _first.Dispose();
        _drainedWhileSecondAdmitted = _drained.IsCompleted;
        _second.Dispose();
    }

    [Fact] void should_not_drain_while_an_operation_is_admitted() => _drainedWhileSecondAdmitted.ShouldBeFalse();
    [Fact] void should_drain_once_the_operation_exits() => _drained.IsCompleted.ShouldBeTrue();

    void Destroy() => _release.Dispose();
}
