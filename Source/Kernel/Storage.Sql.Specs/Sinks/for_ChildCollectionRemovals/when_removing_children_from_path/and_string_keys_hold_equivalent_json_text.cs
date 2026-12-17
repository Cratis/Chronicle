// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ChildCollectionRemovals.when_removing_children_from_path;

public class and_string_keys_hold_equivalent_json_text : given.json_text_string_children
{
    bool _removed;

    void Because()
    {
        var document = new Dictionary<string, object?> { ["children"] = _children };
        _removed = ChildCollectionRemovals.RemoveChildrenFromPath(document, 0, new ChildRemoval(new PropertyPath("[children]").Segments.ToArray(), "id", SecondKey));
    }

    [Fact] void should_remove_the_child_with_the_exact_string_key() => _removed.ShouldBeTrue();
    [Fact] void should_keep_the_sibling_with_equivalent_json_text() => _children.ShouldEqual<object?>(_first);
}
