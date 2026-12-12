// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_composite_child;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_keys_holding_a_composite_child;

public class and_a_sibling_differs_in_one_part : Contract.and_a_sibling_differs_in_one_part<InMemorySinkHarness>;
