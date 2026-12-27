// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Imports.for_Import.given;

namespace Cratis.Chronicle.Imports.for_Import;

public class when_saving_the_state_fails : given.an_import
{
    readonly TimeoutException _failure = new();
    IGrainRuntime _runtime;
    Exception _error;

    async Task Establish()
    {
        await Begin();
        _runtime = ActivationRuntime.For(_grain);
        _state.WriteStateAsync().Returns(Task.FromException(_failure));
    }

    async Task Because() => _error = await Catch.Exception(() => _grain.Abandon("not needed"));

    [Fact] void should_rethrow_the_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_ask_to_be_deactivated() => _runtime.Received(1).DeactivateOnIdle(Arg.Any<IGrainContext>());
}
