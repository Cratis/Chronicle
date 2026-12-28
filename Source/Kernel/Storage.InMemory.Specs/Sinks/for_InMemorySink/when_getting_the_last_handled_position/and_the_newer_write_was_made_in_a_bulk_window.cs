// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_getting_the_last_handled_position;

public class and_the_newer_write_was_made_in_a_bulk_window : Contract.and_the_newer_write_was_made_in_a_bulk_window<InMemorySinkHarness>;
