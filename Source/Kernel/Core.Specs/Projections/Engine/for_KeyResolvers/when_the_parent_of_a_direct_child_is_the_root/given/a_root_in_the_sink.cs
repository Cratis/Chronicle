// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.Engine.for_KeyResolvers.given;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_the_parent_of_a_direct_child_is_the_root.given;

public class a_root_in_the_sink : a_direct_child
{
    protected const string OtherRootKey = "root-other";
    protected static readonly SinkQuery ExistingChildQuery = new("hubs.hubId", ChildKey, ParentKey);
    protected static readonly SinkQuery ParentQueryInEventRoot = new("hubs.id", ParentKey, ParentKey);
    protected static readonly SinkQuery ParentQueryAcrossRoots = new("hubs.id", ParentKey);

    void Establish() => AddRoot(ParentKey, "unrelated-hub");
}
