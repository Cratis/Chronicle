// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.given;

public class a_webhook_with_two_namespaces_where_the_first_replay_fails : a_webhook_grain_with_replay_on_definition_change
{
    protected IObserver _failingObserver;
    protected IObserver _succeedingObserver;
    protected IRecommendationsManager _recommendations;
    protected List<string> _recommendationIdentities = [];

    void Establish()
    {
        _namespacesGrain.GetAll().Returns([new("failing-namespace"), new("succeeding-namespace")]);
        _failingObserver = Substitute.For<IObserver>();
        _failingObserver.Replay().Returns(Task.FromException<JobId>(new TimeoutException()));
        _succeedingObserver = Substitute.For<IObserver>();
        _silo.AddProbe<IObserver>(identity => identity.ToString().Contains("failing-namespace") ? _failingObserver : _succeedingObserver);

        _recommendations = Substitute.For<IRecommendationsManager>();
        _silo.AddProbe<IRecommendationsManager>(identity =>
        {
            _recommendationIdentities.Add(identity.ToString());
            return _recommendations;
        });
    }
}
