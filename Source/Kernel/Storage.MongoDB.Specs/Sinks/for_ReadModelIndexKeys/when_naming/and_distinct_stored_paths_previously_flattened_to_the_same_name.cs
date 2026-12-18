// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReadModelIndexKeys.when_naming;

public class and_distinct_stored_paths_previously_flattened_to_the_same_name : Specification
{
    IndexDefinition _childIdentifier;
    IndexDefinition _flattenedField;

    void Establish()
    {
        _childIdentifier = ReadModelIndexKeys.Stored(new IndexDefinition("items.id"));
        _flattenedField = ReadModelIndexKeys.Stored(new IndexDefinition("items__id"));
    }

    [Fact] void should_have_collided_under_the_legacy_naming() => ReadModelIndexKeys.LegacyName(_childIdentifier).ShouldEqual(ReadModelIndexKeys.LegacyName(_flattenedField));
    [Fact] void should_name_them_distinctly() => ReadModelIndexKeys.Name(_childIdentifier).ShouldNotEqual(ReadModelIndexKeys.Name(_flattenedField));
    [Fact] void should_name_the_same_key_the_same_way_each_time() => ReadModelIndexKeys.Name(_childIdentifier).ShouldEqual(ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition("items.id"))));
    [Fact] void should_not_use_a_name_the_legacy_naming_can_produce() => ReadModelIndexKeys.Name(_childIdentifier).StartsWith("chronicle_idx_", StringComparison.Ordinal).ShouldBeFalse();
}
