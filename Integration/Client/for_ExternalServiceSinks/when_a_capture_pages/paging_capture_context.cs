// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks.when_a_capture_pages;

/// <summary>
/// The context that captures a list a service wraps in an envelope and serves a few customers at a time.
/// </summary>
/// <param name="fixture">The fixture.</param>
public class paging_capture_context(ChronicleFixture fixture) : customers_context(fixture, false, ReadModelKind.Projection)
{
    const string Declaration = """
        capture PagedCustomersCapture
          source api
            api Customers
            route /paged
            poll 1m
            response data.items
            paging url paging.next
          key id
          append CustomerRenamed
            when added
            Name = $.name
        """;

    public string[] CapturedKeys = [];
    public int PagesRequested;

    async Task Because()
    {
        await StartService();
        await RegisterService();
        await StartCapture(Declaration);

        // Every page is requested, and then every customer of every page is appended.
        PagesRequested = await ReadinessWait.Until(() => Task.FromResult(Service.Calls.Count(_ => _.Operation == "PAGE")), pages => pages >= 3, TimeSpan.FromSeconds(30));
        CapturedKeys = await ReadinessWait.Until(CapturedEventSources, keys => keys.Length >= Service.PagedCustomers, TimeSpan.FromSeconds(30));
    }

    async Task<string[]> CapturedEventSources()
    {
        var events = await EventStore.EventLog.GetFromSequenceNumber(Events.EventSequenceNumber.First);
        return [.. events.Select(_ => _.Context.EventSourceId.Value).Distinct().Order()];
    }
}

/// <summary>
/// A real kernel follows the next page of an enveloped list of a service over a real connection until the last page.
/// </summary>
/// <param name="context">The scenario context.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_list_has_several_pages(and_the_list_has_several_pages.context context) : Given<and_the_list_has_several_pages.context>(context)
{
    public class context(ChronicleFixture fixture) : paging_capture_context(fixture);

    [InProcessFact] public void should_capture_the_customers_of_every_page() => Context.CapturedKeys.ShouldEqual(["paged-1", "paged-2", "paged-3", "paged-4", "paged-5"]);
    [InProcessFact] public void should_request_every_page_once() => Context.PagesRequested.ShouldEqual(3);
}
