// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ChildCollectionUpserts.when_upserting;

public class and_string_keys_hold_equivalent_json_text : given.json_text_string_children
{
    void Because() => ChildCollectionUpserts.UpsertChildInList(_children, new ChildValue("id", SecondKey, Child(SecondKey, "updated")));

    [Fact] void should_update_the_child_with_the_exact_string_key() => NameOf(_second).ShouldEqual("updated");
    [Fact] void should_keep_the_sibling_with_equivalent_json_text() => NameOf(_first).ShouldEqual("original");
    [Fact] void should_not_add_a_duplicate() => _children.Count.ShouldEqual(2);
}
