// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Imports.for_Import.given;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

public class when_saving_the_end_of_an_import_fails_once : given.an_import_retention
{
    ImportId _import;
    IGrainRuntime _runtime;

    async Task Establish()
    {
        _import = await Import(ImportState.Staging, LongAgo);
        var activation = await Activate(_import);
        _runtime = ActivationRuntime.For(activation);
        _grains[_import] = activation;
        _nextWriteFailure = new TimeoutException();
    }

    async Task Because()
    {
        await _retention.Sweep();

        // An activation that asked to be deactivated is gone by the next call, which reads what is stored.
        if (_runtime.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(IGrainRuntime.DeactivateOnIdle)))
        {
            _grains[_import] = await Activate(_import);
        }

        await _retention.Sweep();
    }

    [Fact] async Task should_abandon_the_import_on_the_next_sweep() => (await _imports.Get(_import))!.State.ShouldEqual(ImportState.Abandoned);
}
