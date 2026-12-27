// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_with_a_claim;

/// <summary>
/// An event with a lower position must not remove the claim of a later event from the same partition.
/// </summary>
public class and_a_late_event_follows_a_newer_claim : ClaimSpecs.and_a_late_event_follows_a_newer_claim<InMemorySinkHarness>;
