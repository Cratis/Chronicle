// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Setup.for_ResilientGrainStorage;

public class when_writing_a_fenced_save_that_has_an_unknown_outcome : given.a_resilient_storage
{
    NamespaceCommitOutcomeUnknown _unknown = null!;

    protected override CountingStorage CreateInner() => new(true);

    void Establish()
    {
        _unknown = new(new TimeoutException());
        inner.Failure = _unknown;
    }

    Task Because() => Write();

    [Fact] void should_attempt_once() => inner.Attempts.ShouldEqual(1);
    [Fact] void should_throw_the_same_instance() => error.ShouldEqual(_unknown);
}
