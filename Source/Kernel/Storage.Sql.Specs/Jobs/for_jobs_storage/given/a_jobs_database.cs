// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Choreography.Storage.Sql;
using Cratis.Chronicle.Concepts.Keys;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JobsDbContext = Cratis.Choreography.Storage.Sql.Jobs.JobsDbContext;
using Result = Cratis.Monads.Result;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.given;

public class a_jobs_database : Specification, IDisposable
{
    protected Cratis.Choreography.Storage.JobsStorage _storage;
    protected IJobTypes _jobTypes;
    string _databaseDirectory;
    string _databaseFile;

    void Establish()
    {
        _databaseDirectory = Path.Combine(Path.GetTempPath(), $"chronicle-jobs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_databaseDirectory);
        _databaseFile = Path.Combine(_databaseDirectory, "jobs.db");

        _jobTypes = Substitute.For<IJobTypes>();
        _jobTypes.GetClrTypeFor(Arg.Any<JobType>()).Returns(Result.Success<Type, IJobTypes.GetClrTypeForError>(typeof(IJob)));
        var services = new ServiceCollection()
            .AddSingleton(new JsonSerializerOptions { Converters = { new KeyJsonConverter() } })
            .BuildServiceProvider();
        _storage = new SqlJobsStorage(
            _jobTypes,
            Options.Create(new SqlJobsStorageOptions { OptionsResolver = (_, _) => BuildOptions() }),
            services).GetFor("the-event-store", "the-namespace");
    }

    protected async Task<TState> RoundTripStep<TState>(TState state, params string[] missing)
        where TState : JobStepState
    {
        state.Id = new(JobId.New(), JobStepId.New());
        state.Type = new("a-step-type");
        state.Name = (JobStepName)"a step";
        var (jobId, stepId) = state.Id;
        (await _storage.JobSteps.Save(jobId, stepId, state)).IsSuccess.ShouldBeTrue();

        if (missing.Length > 0)
        {
            await using var context = new JobsDbContext(BuildOptions());
            var row = await context.JobSteps.SingleAsync(step => step.JobStepId == stepId.Value);
            row.StateJson = Without(row.StateJson, json => json, missing);
            await context.SaveChangesAsync();
        }

        return (await _storage.JobSteps.Read<TState>(jobId, stepId)).AsT0;
    }

    protected async Task<TState> RoundTripJob<TState>(TState state, params string[] missing)
        where TState : JobState
    {
        state.Id = JobId.New();
        state.Type = new("a-job-type");
        state.Status = JobStatus.Running;
        state.Created = DateTimeOffset.UtcNow;
        (await _storage.Jobs.Save(state.Id, state)).IsSuccess.ShouldBeTrue();

        if (missing.Length > 0)
        {
            await using var context = new JobsDbContext(BuildOptions());
            var row = await context.Jobs.SingleAsync(job => job.Id == state.Id.Value);
            row.StateJson = Without(row.StateJson, json => json, missing);
            await context.SaveChangesAsync();
        }

        return (await _storage.Jobs.Read<TState>(state.Id)).AsT0;
    }

    protected async Task<TRequest> RoundTripRequest<TRequest>(TRequest request, params string[] missing)
        where TRequest : IJobRequest
    {
        _jobTypes.GetRequestClrTypeFor(Arg.Any<JobType>())
            .Returns(Result.Success<Type, IJobTypes.GetRequestClrTypeForError>(typeof(TRequest)));
        var jobId = JobId.New();
        var state = new JobState { Id = jobId, Type = new("a-job-type"), Status = JobStatus.Running, Created = DateTimeOffset.UtcNow, Request = request };
        (await _storage.Jobs.Save(jobId, state)).IsSuccess.ShouldBeTrue();

        if (missing.Length > 0)
        {
            await using var context = new JobsDbContext(BuildOptions());
            var row = await context.Jobs.SingleAsync(job => job.Id == jobId.Value);
            row.StateJson = Without(row.StateJson, json => json.Single(property => IsNamed(property.Key, "request")).Value!.AsObject(), missing);
            await context.SaveChangesAsync();
        }

        return (TRequest)(await _storage.Jobs.Read<JobState>(jobId)).AsT0.Request;
    }

    static string Without(string stateJson, Func<JsonObject, JsonObject> select, string[] missing)
    {
        var state = JsonNode.Parse(stateJson)!.AsObject();
        var target = select(state);
        foreach (var name in missing)
        {
            target.Remove(target.Single(property => IsNamed(property.Key, name)).Key).ShouldBeTrue();
        }

        return state.ToJsonString();
    }

    static bool IsNamed(string property, string name) => property.Equals(name, StringComparison.OrdinalIgnoreCase);

    DbContextOptions<JobsDbContext> BuildOptions()
    {
        // The same construction as Database.BuildOptions.
        var builder = new DbContextOptionsBuilder<JobsDbContext>();
        builder.UseDatabaseFromConnectionString($"Data Source={_databaseFile}");
        builder.AddConceptAsSupport().WithoutServiceProviderCaching();
        return builder.Options;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        try
        {
            // Pooled connections still point at the file and keep it open until its pool is cleared. Only this spec's
            // pool is cleared: specs run in parallel in one process, and clearing every pool would pull the connection
            // out from under any other spec using SQLite.
            using var connection = new SqliteConnection($"Data Source={_databaseFile}");
            SqliteConnection.ClearPool(connection);
        }
        finally
        {
            if (_databaseDirectory is not null && Directory.Exists(_databaseDirectory))
            {
                Directory.Delete(_databaseDirectory, recursive: true);
            }
        }
    }
}
