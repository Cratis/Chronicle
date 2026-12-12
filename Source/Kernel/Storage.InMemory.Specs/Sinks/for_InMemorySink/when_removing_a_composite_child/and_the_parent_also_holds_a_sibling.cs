// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_composite_child;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_removing_a_composite_child;

public class and_the_parent_also_holds_a_sibling : Contract.and_the_parent_also_holds_a_sibling<InMemorySinkHarness>;
