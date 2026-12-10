// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Setup.for_ResilientGrainStorage;

public class when_writing_unfenced_state_that_fails_transiently : given.a_resilient_storage
{
    void Establish() => inner.Failure = new InvalidOperationException();

    Task Because() => Write();

    [Fact] void should_retry() => inner.Attempts.ShouldEqual(3);
}
