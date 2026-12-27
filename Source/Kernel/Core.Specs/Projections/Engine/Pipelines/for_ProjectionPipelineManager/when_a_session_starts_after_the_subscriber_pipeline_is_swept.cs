// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_a_session_starts_after_the_subscriber_pipeline_is_swept : given.a_silo_sweeping_idle_pipelines
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_flush_all_writes_from_the_held_pipeline_into_the_session(bool replay)
    {
        await StartSweeping();
        _projections.GetCurrent(_store, _namespace, _projection.Identifier).Returns(_projection);
        _namespaceStorage.ReplayContexts.Establish(new(_readModel.Identifier, _readModel.LatestGeneration), _readModel.ContainerName).Returns(_replay);
        _namespaceStorage.ReplayContexts.TryGet(_readModel.Identifier).Returns(Result<ReplayContext, GetContextError>.Success(_replay));
        _grainFactory.GetReadModelReplayManager(_store, _namespace, _readModel.Identifier).Returns(Substitute.For<IReadModelReplayManager>());
        var replayHandler = new ProjectionReplayHandler(_projections, _grainFactory, _managerStorage, _manager, Options.Create(new Configuration.ChronicleOptions()), NullLogger<ProjectionReplayHandler>.Instance);

        var window = new BulkWindowId(Guid.NewGuid());
        var buffer = new List<EventSequenceNumber>();
        var committed = new List<EventSequenceNumber>();
        var open = false;
        var inReplay = false;
        void Drain()
        {
            committed.AddRange(buffer);
            buffer.Clear();
        }

        _liveSink.When(sink => sink.BeginBulk()).Do(_ => open = true);
        _liveSink.When(sink => sink.BeginReplay(_replay)).Do(_ => inReplay = true);
        _liveSink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call =>
            {
                open.ShouldBeTrue();
                inReplay.ShouldEqual(replay);
                buffer.Add(call.Arg<EventSequenceNumber>());
                return SinkWriteResult.Applied([]);
            });
        _liveSink.FlushBulk(Arg.Any<ProjectionId>()).Returns(_ =>
        {
            Drain();
            return new BulkFlushResult(window, []);
        });
        _liveSink.EndBulk(Arg.Any<ProjectionId>()).Returns(_ =>
        {
            Drain();
            open = false;
            return [];
        });
        _liveSink.EndReplay(_replay, Arg.Any<ProjectionId>()).Returns(_ =>
        {
            inReplay = false;
            return [];
        });

        var held = await _manager.GetFor(_store, _namespace, _projection);
        (await AdvancePastIdleTimeout()).ShouldEqual(0);
        FindBinding().ShouldBeNull();
        if (replay)
        {
            (await replayHandler.BeginReplayFor(_observer)).IsSuccess.ShouldBeTrue();
        }

        (await _catchup.BeginCatchupFor(_observer)).IsSuccess.ShouldBeTrue();
        FindBinding().ShouldNotEqual(held);
        await held.Handle(Incoming(_first, "Ada", 42UL));
        await held.Handle(Incoming(_second, "Grace", 43UL));
        committed.ShouldBeEmpty();

        if (replay)
        {
            (await replayHandler.FlushReplayFor(_observer)).IsSuccess.ShouldBeTrue();
            (await replayHandler.EndReplayFor(_observer)).IsSuccess.ShouldBeTrue();
        }
        else
        {
            (await _catchup.FlushFor(_observer)).WindowId.ShouldEqual(window);
            (await _catchup.EndCatchupFor(_observer)).IsSuccess.ShouldBeTrue();
        }

        committed.Select(number => number.Value).ShouldEqual([42UL, 43UL]);
        open.ShouldBeFalse();
        inReplay.ShouldBeFalse();
    }
}
