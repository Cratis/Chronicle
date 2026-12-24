// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_exactly_once;

public class and_a_promoted_replay_had_not_applied_the_event : Contract.and_a_promoted_replay_had_not_applied_the_event<InMemorySinkHarness>;
