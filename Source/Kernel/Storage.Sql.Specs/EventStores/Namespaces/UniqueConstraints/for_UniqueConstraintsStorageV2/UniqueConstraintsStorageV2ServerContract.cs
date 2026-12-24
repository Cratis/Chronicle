// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints.V2;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.for_UniqueConstraintsStorageV2;

/// <summary>
/// Runs the contract on a database server with the options the kernel uses, so with its retrying execution strategy.
/// </summary>
public abstract class UniqueConstraintsStorageV2ServerContract : UniqueConstraintsStorageV2SqlContract
{
    protected override DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        new DbContextOptionsBuilder<DbContext>(SpecDbContextOptions.Kernel<DbContext>(connectionString));

    [Fact]
    public async Task should_save_once_when_the_connection_is_lost_after_the_fence()
    {
        await Initialize();
        _failure.FailAfter("UPDATE");
        (await _storage.Save(_owner, _definition, 10, _value, _scope, _authority, _subject)).IsSuccess.ShouldBeTrue();
        _failure.Attempts.ShouldEqual(2);
        await ShouldRetainClaim();
    }

    [Fact]
    public async Task should_replace_the_value_when_the_connection_is_lost_after_releasing_the_old_one()
    {
        await Seed();
        _failure.FailAfter("DELETE");
        (await _storage.Save(_owner, _definition, 20, _otherValue, _scope, _authority)).IsSuccess.ShouldBeTrue();
        _failure.Attempts.ShouldEqual(2);
        (await _storage.GetFor(_owner, _definition, _scope)).ShouldContainOnly(_otherValue);
    }

    [Fact]
    public async Task should_transition_when_the_connection_is_lost_before_the_commit()
    {
        await Initialize();
        _failure.FailAfter("UPDATE");
        var transitioned = await _storage.TryTransition(_definition.Name, _authority, Run(1));
        transitioned.IsSuccess.ShouldBeTrue();
        _failure.Attempts.ShouldEqual(2);
        (await _storage.GetAuthority(_definition.Name)).ShouldEqual((Option<UniqueConstraintWriteAuthority>)transitioned.GetResult());
    }

    [Fact]
    public async Task should_initialize_the_authority_when_the_connection_is_lost_before_the_commit()
    {
        _failure.FailAfter("INSERT");
        (await _storage.InitializeAuthority(_definition.Name, _authority)).IsSuccess.ShouldBeTrue();
        _failure.Attempts.ShouldEqual(2);
        (await _storage.GetAuthority(_definition.Name)).ShouldEqual((Option<UniqueConstraintWriteAuthority>)_authority);
    }

    [Fact]
    public async Task should_store_nothing_when_cancelled_before_the_commit_is_sent()
    {
        await Seed();
        using var source = new CancellationTokenSource();
        _failure.CancelAfter("DELETE", source);
        var error = await Specifications.Catch.Exception(() => _storage.Remove(_owner, _definition, _scope, _authority, source.Token));
        (error is OperationCanceledException).ShouldBeTrue();
        await ShouldRetainClaim();
    }

    [Fact]
    public async Task should_complete_when_cancelled_while_the_commit_is_sent()
    {
        await Seed();
        using var source = new CancellationTokenSource();
        _failure.CancelWhileCommitting(source);
        (await _storage.Remove(_owner, _definition, _scope, _authority, source.Token)).IsSuccess.ShouldBeTrue();
        source.IsCancellationRequested.ShouldBeTrue();
        (await _storage.GetFor(_owner, _definition, _scope)).ShouldBeEmpty();
    }

    [Fact]
    public async Task should_refuse_a_retried_save_when_the_authority_has_changed_since_the_first_attempt()
    {
        await Initialize();
        var other = await ReopenStorage();
        _failure.FailAfter("UPDATE", async () => (await other.TryTransition(_definition.Name, _authority, Run(1))).IsSuccess.ShouldBeTrue());
        ShouldRefuse(await _storage.Save(_owner, _definition, 10, _value, _scope, _authority), UniqueConstraintWriteFailure.AuthorityMismatch);
        (await _storage.GetFor(_owner, _definition, _scope)).ShouldBeEmpty();
    }

    [Fact]
    public async Task should_not_save_again_when_the_connection_is_lost_after_the_commit()
    {
        await Initialize();
        _failure.FailWhenStored();
        var error = await Specifications.Catch.Exception(() => _storage.Save(_owner, _definition, 10, _value, _scope, _authority, _subject));
        error.ShouldEqual(_failure.Error);
        _failure.Attempts.ShouldEqual(1);
        await ShouldRetainClaim();
    }

    [Fact]
    public async Task should_not_transition_again_when_the_connection_is_lost_after_the_commit()
    {
        await Initialize();
        _failure.FailWhenStored();
        var error = await Specifications.Catch.Exception(() => _storage.TryTransition(_definition.Name, _authority, Run(1)));
        error.ShouldEqual(_failure.Error);
        _failure.Attempts.ShouldEqual(1);
        var next = _authority with { Phase = Run(1), Revision = new(1) };
        (await _storage.GetAuthority(_definition.Name)).ShouldEqual((Option<UniqueConstraintWriteAuthority>)next);
    }

    [Fact]
    public async Task should_not_report_its_own_authority_as_a_mismatch_when_the_connection_is_lost_after_the_commit()
    {
        _failure.FailWhenStored();
        var error = await Specifications.Catch.Exception(() => _storage.InitializeAuthority(_definition.Name, _authority));
        error.ShouldEqual(_failure.Error);
        _failure.Attempts.ShouldEqual(1);
        (await _storage.GetAuthority(_definition.Name)).ShouldEqual((Option<UniqueConstraintWriteAuthority>)_authority);
    }
}
