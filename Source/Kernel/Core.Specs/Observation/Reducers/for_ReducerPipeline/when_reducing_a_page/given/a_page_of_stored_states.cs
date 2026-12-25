// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page.given;

public class a_page_of_stored_states : a_page_pipeline
{
    protected Action _whenAReleaseFails = () => { };

    void Establish()
    {
        for (var index = 0; index < Partitions.Length; index++)
        {
            _sink.States[Partitions[index]] = StateWith(index + 1);
        }
    }

    /// <summary>
    /// Makes the key store unable to answer for the stored state of partitions. A query gets empty values for them.
    /// </summary>
    /// <param name="partitions">The partitions to fail.</param>
    protected void FailToReleaseTheStateOf(params string[] partitions)
    {
        foreach (var state in partitions.Select(partition => _sink.States[partition]))
        {
            _readModelsCompliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Is<ExpandoObject>(_ => ReferenceEquals(_, state)))
                .Returns(_ => Task.FromResult(new ExpandoObject()));
            _readModelsCompliance.ReleaseForUpdate(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Is<ExpandoObject>(_ => ReferenceEquals(_, state)))
                .Returns(_ =>
                {
                    _whenAReleaseFails();
                    return Task.FromException<ExpandoObject>(new EncryptionKeyFenceUnavailable("some-key"));
                });
        }
    }
}
