// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.for_CallingGrain;

public class when_entering_a_scope : Specification
{
    string _within;
    string _afterNestedScope;
    string _afterAwait;
    string _afterScope;
    string _afterCall;

    async Task Because()
    {
        await SimulateCall();
        _afterCall = CallingGrain.Current;
    }

    [Fact] void should_expose_the_grain_type() => _within.ShouldEqual("IObserver");
    [Fact] void should_restore_the_outer_value_after_a_nested_scope() => _afterNestedScope.ShouldEqual("IObserver");
    [Fact] void should_flow_across_awaits() => _afterAwait.ShouldEqual("IObserver");
    [Fact] void should_return_to_none_afterwards() => _afterScope.ShouldEqual(CallingGrain.None);
    [Fact] void should_not_leak_out_of_an_awaited_async_method() => _afterCall.ShouldEqual(CallingGrain.None);

    async Task SimulateCall()
    {
        using (CallingGrain.Enter("IObserver"))
        {
            _within = CallingGrain.Current;
            using (CallingGrain.Enter("IEventSequence"))
            {
                await Task.Yield();
            }

            _afterNestedScope = CallingGrain.Current;
            await Task.Yield();
            _afterAwait = CallingGrain.Current;
        }

        _afterScope = CallingGrain.Current;
    }
}
