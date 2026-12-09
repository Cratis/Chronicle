// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDatabaseRelease;

/// <summary>
/// A stray exit on a closed handle with nothing admitted must not borrow from the closed state and reopen admission.
/// </summary>
public class when_an_exit_has_nothing_admitted : Specification
{
    MongoDatabaseRelease _release;
    Exception? _error;

    void Establish()
    {
        _release = new("orders+es+acme");
        _release.Close();
    }

    void Because()
    {
        _release.Exit();
        _error = Catch.Exception(() => _release.Admit().Dispose());
    }

    [Fact] void should_keep_refusing_admission() => _error.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_have_nothing_admitted() => _release.Admitted.ShouldEqual(0);

    void Destroy() => _release.Dispose();
}
