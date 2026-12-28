// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.for_EventSequence.given;

/// <summary>
/// A reducer that is the only builder of its read model has added up two amounts for one source and one for another.
/// </summary>
/// <param name="fixture">The Chronicle fixture.</param>
public class a_reducer_with_its_own_read_model(ChronicleFixture fixture) : Specification(fixture)
{
    public const string Source = "reduced-source";
    public const string NeighborSource = "reduced-neighbor-source";

    static readonly TimeSpan _timeout = TimeSpanFactory.FromSeconds(30);

    public EventSequenceNumber FirstSequenceNumber;
    public EventSequenceNumber SecondSequenceNumber;
    public EventSequenceNumber NeighborSequenceNumber;
    public ReducedContentMutationDocument[] Documents;

    public override IEnumerable<Type> EventTypes => [typeof(ContentContributionRecorded)];
    public override IEnumerable<Type> Reducers => [typeof(ReducedContentMutationReducer)];

    protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(new ReducedContentMutationReducer());

    async Task Establish()
    {
        await EventStore.Reducers.GetHandlerFor<ReducedContentMutationReducer>().WaitTillSubscribed(_timeout);

        FirstSequenceNumber = await AppendAndWait(Source, 3);
        SecondSequenceNumber = await AppendAndWait(Source, 2);
        NeighborSequenceNumber = await AppendAndWait(NeighborSource, 7);
        await ReadDocuments();

        TotalOf(Source).ShouldEqual(5);
        TotalOf(NeighborSource).ShouldEqual(7);
    }

    public int? TotalOf(string source) => Documents.SingleOrDefault(document => document.Id == source)?.Total;

    protected async Task CaptureWhen(Func<bool> completed)
    {
        await EventStore.Jobs.WaitForThereToBeNoJobs(_timeout);
        await EventStore.Reducers.GetHandlerFor<ReducedContentMutationReducer>().WaitTillActive(_timeout);
        await ReadinessWait.Until(
            async () =>
            {
                await ReadDocuments();
                return Documents;
            },
            _ => completed(),
            _timeout);
    }

    async Task<EventSequenceNumber> AppendAndWait(EventSourceId source, int amount)
    {
        var result = await EventStore.EventLog.Append(source, new ContentContributionRecorded(source.Value, amount));
        var completion = await result.WaitForCompletion(_timeout);
        completion.IsSuccess.ShouldBeTrue();
        return result.SequenceNumber;
    }

    async Task ReadDocuments()
    {
        // Reading the instances any other way folds the events again in the client, which hides a wrong stored document.
        var documents = await EventStore.ReadModels.Materialized.GetInstances<ReducedContentMutationDocument>();
        Documents = documents.ToArray();
    }
}
