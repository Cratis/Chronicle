// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.for_RefusalLogThrottle;

public class when_more_keys_than_the_capacity_are_refused : Specification
{
    static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    RefusalLogThrottle _throttle;
    bool _independentKey;

    void Establish() => _throttle = new();

    void Because()
    {
        for (var i = 0; i <= RefusalLogThrottle.Capacity; i++) _throttle.ShouldLog($"key-{i}", _start, out _);
        _independentKey = _throttle.ShouldLog("another", _start, out _);
    }

    [Fact] void should_keep_logging_new_keys() => _independentKey.ShouldBeTrue();
}
