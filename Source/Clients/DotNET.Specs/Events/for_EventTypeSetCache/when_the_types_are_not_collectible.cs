// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.for_EventTypeSetCache;

public class when_the_types_are_not_collectible : Specification
{
    readonly EventTypeSetCache<object> _cache = new();
    int _builds;
    object _first;
    object _reordered;
    object _repeated;
    object _otherRole;

    void Because()
    {
        _first = Get([typeof(string), typeof(int)], typeof(string), typeof(string));
        _reordered = Get([typeof(int), typeof(string)], typeof(string), typeof(string));
        _repeated = Get([typeof(int), typeof(string), typeof(int)], typeof(string), typeof(string));

        // The same type as an event rather than as the model is a different set.
        _otherRole = Get([typeof(string), typeof(int), typeof(long)], typeof(string), typeof(string));
    }

    object Get(Type[] types, Type artifact, Type model) => _cache.Get(types, artifact, model, _ =>
    {
        _builds++;
        return new object();
    });

    [Fact] void should_share_the_result_regardless_of_order() => _reordered.ShouldBeSame(_first);
    [Fact] void should_share_the_result_regardless_of_repetition() => _repeated.ShouldBeSame(_first);
    [Fact] void should_not_share_with_a_different_set() => _otherRole.ShouldNotBeSame(_first);
    [Fact] void should_build_once_for_each_distinct_set() => _builds.ShouldEqual(2);
}
