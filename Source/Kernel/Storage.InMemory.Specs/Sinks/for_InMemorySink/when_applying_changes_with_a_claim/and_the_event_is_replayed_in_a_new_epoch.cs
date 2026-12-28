// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_with_a_claim;

/// <summary>
/// A new replay must not match a live claim for the same event.
/// </summary>
public class and_the_event_is_replayed_in_a_new_epoch : ClaimSpecs.and_the_event_is_replayed_in_a_new_epoch<InMemorySinkHarness>;
