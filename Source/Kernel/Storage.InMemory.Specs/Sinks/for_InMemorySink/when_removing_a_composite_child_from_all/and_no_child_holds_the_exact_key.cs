// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_composite_child_from_all;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_removing_a_composite_child_from_all;

public class and_no_child_holds_the_exact_key : Contract.and_no_child_holds_the_exact_key<InMemorySinkHarness>;
