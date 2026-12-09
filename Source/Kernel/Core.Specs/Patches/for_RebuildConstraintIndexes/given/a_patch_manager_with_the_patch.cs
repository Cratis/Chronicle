// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Patching;
using Cratis.Choreography.Storage.Patching;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.given;

public class a_patch_manager_with_the_patch : a_rebuild_constraint_indexes_patch
{
    readonly TestKitSilo _silo = new();
    protected readonly SemanticVersion _version = new(19, 140, 0);
    protected IPatchStorage _patchStorage;
    protected Cratis.Choreography.Patching.PatchManager _manager;

    async Task Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])])]));
        _patchStorage = Substitute.For<IPatchStorage>();
        IEnumerable<ICanApplyPatch> availablePatches = [_patch];
        var patches = Substitute.For<IInstancesOf<ICanApplyPatch>>();
        patches.GetEnumerator().Returns(_ => availablePatches.GetEnumerator());

        _silo.AddService(_patchStorage);
        _silo.AddService(patches);
        _silo.AddService(NullLogger<Cratis.Choreography.Patching.PatchManager>.Instance);
        _silo.AddService<IOptions<PatchingOptions>>(Options.Create(new PatchingOptions { HostVersion = _version }));
        _manager = await _silo.CreateGrainAsync<Cratis.Choreography.Patching.PatchManager>(0);
    }
}
