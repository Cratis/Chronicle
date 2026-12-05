// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_pacing_is_disabled : given.a_start_pacer
{
    bool _startedImmediately;

    void Because()
    {
        var pacer = CreatePacer(0);
        var starts = Enumerable.Range(0, 4).Select(_ => pacer.Acquire(CancellationToken.None)).ToArray();
        _startedImmediately = starts.All(_ => _.IsCompletedSuccessfully);
    }

    [Fact] void should_start_all_immediately() => _startedImmediately.ShouldBeTrue();
}
