// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_the_definition_is_read_while_the_save_is_pending : given.a_projection_with_a_failing_definition_save
{
    ProjectionDefinition _readWhileSaving;
    Task _setting;

    protected override bool HoldSave => true;
    protected override ProjectionDefinition Change(ProjectionDefinition original) => original with { Version = "2.0.0", IsRewindable = !original.IsRewindable };

    async Task Because()
    {
        _setting = Catch.Exception(() => _grain.SetDefinition(_incoming));
        await _saveStarted.Task;
        _readWhileSaving = await _grain.GetDefinition();
        _saveGate.SetResult();
        await _setting;
    }

    [Fact] void should_serve_the_committed_definition_not_the_candidate() => _readWhileSaving.ShouldEqual(_original);
}
