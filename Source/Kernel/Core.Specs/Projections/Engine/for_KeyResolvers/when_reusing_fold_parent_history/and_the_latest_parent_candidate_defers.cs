// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_reusing_fold_parent_history;

public class and_the_latest_parent_candidate_defers : given.a_parent_key_history
{
    Key _unmemoized;
    Key _first;
    Key _repeated;
    Key _afterChange;

    void Establish()
    {
        var readRoot = _resolvers.FromEventValueProvider(EventValueProviders.EventContent("rootId"));
        _parent.GetKeyResolverFor(_parentEventType).Returns((storage, sink, candidate) =>
            candidate.Context.SequenceNumber.Value == 2UL
                ? Task.FromResult<KeyResolverResult>(new DeferredKey(null!))
                : readRoot(storage, sink, candidate));
    }

    async Task Because()
    {
        await Append(0, _childEventType, ChildSource, new { parentId = ParentSource });
        await Append(1, _parentEventType, ParentSource, new { rootId = OriginalRoot });
        await Append(2, _parentEventType, ParentSource, new { rootId = "unresolved" });
        await Append(3, _parentEventType, ParentSource, new { rootId = LaterRoot });
        var child = await _storage.GetEventAt(0);
        using (ParentKeyResolutionScope.ForDeferredRelease(2))
        {
            _unmemoized = ((ResolvedKey)await _resolveChild(_storage, NullSink.Instance, child)).Key;
            var scope = new FoldParentHistorySink(_storage);
            _first = ((ResolvedKey)await _resolveChild(_storage, scope, child)).Key;
            _repeated = ((ResolvedKey)await _resolveChild(_storage, scope, child)).Key;
        }
        using (ParentKeyResolutionScope.ForDeferredRelease(3))
        {
            _afterChange = ((ResolvedKey)await _resolveChild(_storage, new FoldParentHistorySink(_storage), child)).Key;
        }
    }

    [Fact] void should_find_the_same_predecessor_on_the_first_lookup() => _first.Value.ShouldEqual(_unmemoized.Value);
    [Fact] void should_find_the_same_predecessor_when_reusing_the_reads() => _repeated.Value.ShouldEqual(OriginalRoot);
    [Fact] void should_preserve_child_identity() => _repeated.ArrayIndexers.All.Single().Identifier.ShouldEqual(_unmemoized.ArrayIndexers.All.Single().Identifier);
    [Fact] void should_see_the_new_parent_key_at_the_later_release_bound() => _afterChange.Value.ShouldEqual(LaterRoot);
}
