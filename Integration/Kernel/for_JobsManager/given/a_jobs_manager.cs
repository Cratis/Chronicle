// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Integration.Specifications.for_JobsManager.given;

public class a_jobs_manager(ChronicleFixture chronicleFixture) : all_dependencies(chronicleFixture)
{
    public IJobsManager JobsManager;

    protected static JobId RequireStartedJob(Result<JobId, StartJobError> result)
    {
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Could not start job: {result.AsT1}");
        }

        return result.AsT0;
    }

    protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(new TheJobStepProcessor());

    void Establish()
    {
        JobsManager = GrainFactory.GetJobsManager(EventStore.Name.Value, EventStore.Namespace.Value);
    }
}
