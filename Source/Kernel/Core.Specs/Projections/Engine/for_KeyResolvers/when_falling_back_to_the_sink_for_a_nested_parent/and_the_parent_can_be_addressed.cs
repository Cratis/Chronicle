// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_nested_parent;

public class and_the_parent_can_be_addressed : given.a_nested_parent_in_the_sink
{
    const string OtherFeatureKey = "other-feature";
    const string OtherSliceKey = "other-slice";
    Key _result;
    ExpandoObject _state;

    async Task Because()
    {
        var document = new
        {
            id = RootKey,
            features = new[]
            {
                new { featureId = OtherFeatureKey, slices = new[] { new { sliceId = OtherSliceKey } } },
                new { featureId = FeatureKey, slices = new[] { new { sliceId = OtherSliceKey }, new { sliceId = SliceKey } } }
            }
        }.AsExpandoObject();
        _result = ((ResolvedKey)await ResolveFrom(document)).Key;

        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), ItemEvent, document);
        changeset.AddChild<ExpandoObject>(Items, ItemIdentifier, ItemKey, [], _result.ArrayIndexers);
        _state = changeset.CurrentState;
    }

    [Fact] void should_resolve_the_root_that_holds_the_slice() => _result.Value.ShouldEqual(RootKey);
    [Fact] void should_resolve_all_array_indexers_in_order() => _result.ArrayIndexers.ShouldEqual(ExpectedIndexers(FeatureKey, SliceKey));
    [Fact] void should_write_the_item_under_the_matched_slice() => ItemIdentifier.GetValue(ItemsUnder(FeatureKey, SliceKey).Single(), ArrayIndexers.NoIndexers).ShouldEqual(ItemKey);
    [Fact] void should_not_write_the_item_under_a_sibling_slice() => ItemsUnder(FeatureKey, OtherSliceKey).Count().ShouldEqual(0);
    [Fact] void should_not_write_the_item_under_a_sibling_feature() => ItemsUnder(OtherFeatureKey, OtherSliceKey).Count().ShouldEqual(0);

    IEnumerable<object> ItemsUnder(string featureKey, string sliceKey)
    {
        var slice = (IDictionary<string, object?>)_state.TryGetExistingPath(Items, ExpectedIndexers(featureKey, sliceKey))!;
        return slice.TryGetValue("items", out var items) && items is IEnumerable<object> collection ? collection : [];
    }

    static ArrayIndexers ExpectedIndexers(string featureKey, string sliceKey) => new(
    [
        new ArrayIndexer(Features, "featureId", featureKey),
        new ArrayIndexer(Slices, "sliceId", sliceKey),
        new ArrayIndexer(Items, ItemIdentifier, ItemKey)
    ]);
}
