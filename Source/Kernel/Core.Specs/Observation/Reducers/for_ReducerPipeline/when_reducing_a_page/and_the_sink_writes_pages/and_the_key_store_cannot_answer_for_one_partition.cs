// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page.and_the_sink_writes_pages;

public class and_the_key_store_cannot_answer_for_one_partition : when_reducing_a_page.and_the_key_store_cannot_answer_for_one_partition
{
    protected override when_reducing_a_page.given.PageSink CreateSink() => new when_reducing_a_page.given.PageSinkWithPageWrites();
}
