// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDatabaseRelease;

/// <summary>
/// An admission disposed twice, while another operation is still admitted and a removal waits, ends only once.
/// </summary>
public class when_an_admission_is_disposed_twice : Specification
{
    MongoDatabaseRelease _release;
    MongoAdmission _first;
    MongoAdmission _second;
    Task _drained;

    void Establish()
    {
        _release = new("orders+es+acme");
        _first = _release.Admit();
        _second = _release.Admit();
        _drained = _release.Close();
    }

    void Because()
    {
        _first.Dispose();
        _first.Dispose();
    }

    [Fact] void should_leave_the_other_operation_admitted() => _release.Admitted.ShouldEqual(1);
    [Fact] void should_not_drain_while_the_other_operation_is_admitted() => _drained.IsCompleted.ShouldBeFalse();

    void Destroy()
    {
        _second.Dispose();
        _release.Dispose();
    }
}
