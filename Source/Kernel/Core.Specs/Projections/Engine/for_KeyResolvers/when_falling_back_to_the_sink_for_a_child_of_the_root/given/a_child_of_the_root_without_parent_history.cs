// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Projections.Engine.for_KeyResolvers.given;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root.given;

public class a_child_of_the_root_without_parent_history : a_direct_child
{
    protected const string RootKey = "root-key-123";
    protected static readonly Key ExpectedKey = ChildPlacement(RootKey);
    static readonly PropertyPath _fallbackPath = "hubs.id";

    protected int ScopedFallbackCalls => SinkQueries.Count(query => query.Path == _fallbackPath && Equals(query.Value, ParentKey) && query.Root is not null);

    protected int UnscopedFallbackCalls => SinkQueries.Count(query => query.Path == _fallbackPath && Equals(query.Value, ParentKey) && query.Root is null);
}
