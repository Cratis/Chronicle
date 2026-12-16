// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_MaterializedReadModelDiffer.when_diffing;

public class an_instance_with_nested_values_before_a_numeric_key : given.a_differ
{
    IReadOnlyList<MaterializedReadModelChange> _result;

    void Establish() => _differ.Diff([
        new NestedItem(new() { ["a"] = [1, 2] }, 7),
        new NestedItem(new() { ["a"] = [1] }, 8)]);

    void Because() => _result = _differ.Diff([
        new NestedItem(new() { ["a"] = [1, 2, 3] }, 7),
        new NestedItem(new() { ["a"] = [1] }, 8)]);

    [Fact] void should_react_to_the_changed_row_only() => _result.Count.ShouldEqual(1);
    [Fact] void should_key_it_by_the_numeric_id() => _result[0].ModelKey.ShouldEqual("7");
    [Fact] void should_detect_a_modification() => _result[0].ChangeType.ShouldEqual(ReadModelChangeType.Modified);
}
