// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_guarded_on_watermark;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_guarded_on_watermark;

public class and_an_out_of_order_event_is_applied_unguarded_with_result : Contract.and_an_out_of_order_event_is_applied_unguarded_with_result<InMemorySinkHarness>;
