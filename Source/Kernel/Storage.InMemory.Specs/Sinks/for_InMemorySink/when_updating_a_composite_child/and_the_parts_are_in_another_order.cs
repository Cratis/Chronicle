// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_updating_a_composite_child;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_updating_a_composite_child;

public class and_the_parts_are_in_another_order : Contract.and_the_parts_are_in_another_order<InMemorySinkHarness>;
