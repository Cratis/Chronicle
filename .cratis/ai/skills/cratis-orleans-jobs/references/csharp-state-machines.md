<!-- cratis-ai-managed: skills/cratis-orleans-jobs/references/csharp-state-machines.md -->
# State machines

## Contents

- Stored state machines
- Transitions
- State actions
- Event-sourced state machines
- Catalog

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

## Stored state machines

A state machine is a grain with persistent state whose behaviour lives in explicit state objects. Each state lists the states it may move to and what happens on enter and leave; the machine enforces transitions, persists the stored state and re-enters the recorded state on activation. Use it when behaviour depends on a status; use a plain status field when nothing changes between statuses, and a worker or job for long work (enter and leave run on the grain's turn).

Use `[StorageProvider]` with a provider registered under the same name in the silo. Use a durable provider in production; `silo.AddMemoryGrainStorage("parcels")` is enough to exercise this illustrative declaration locally.

```csharp
using System.Collections.Immutable;
using Cratis.Choreography.StateMachines;
using Orleans;
using Orleans.Providers;

public class ParcelState : StateMachineState;

public interface IParcel : IGrainWithGuidKey
{
    Task Dispatch();
}

[StorageProvider(ProviderName = "parcels")]
public class Parcel : StateMachine<ParcelState>, IParcel
{
    protected override Type InitialState => typeof(Packed);

    public override IImmutableList<IState<ParcelState>> CreateStates() => [new Packed(), new Dispatched()];

    public Task Dispatch() => TransitionTo<Dispatched>();
}

public class Packed : State<ParcelState>
{
    protected override IImmutableList<Type> AllowedTransitions => [typeof(Dispatched)];
}

public class Dispatched : State<ParcelState>;
```

With durable storage, dispatch once, deactivate, and verify the grain restores `Dispatched`. If it does not, check the provider binding and persisted `CurrentState`.

- When the stored state derives from the state-machine state base, the full type name of the current state is recorded after every transition. Renaming or moving a state type breaks activation (unknown current state) - migrate the stored value.
- Activation: read supplied storage (if any), run the activation hook, create states, resolve the activation state, enter it. Enter runs again on every activation, so make it safe to repeat.
- Deactivation calls leave on the current state and writes the stored state; it runs no transition hooks and no exit actions.
- Without an initial state the machine starts in a no-op state that allows everything; "is in active state" stays false until it enters one of yours.
- Current state, the state list and can-transition-to are in-grain only; expose purpose-built grain methods to callers.

## Transitions

- Transition-to asks the current state; a refused target does nothing (no error, no write). An unknown target throws.
- Never request a transition while a state is being left (`OnBeforeLeavingState`, `OnLeave`, exit actions, `OnAfterLeavingState`): it is not queued, it throws `TransitioningDuringOnLeaveIsNotSupported` and fails the transition in progress. Decide the next state in `OnEnter` of the state being entered, or from the grain method that started the transition.
- A request made while entering a state completes on admission and queues (first in, first out); queued targets are re-checked if the machine has entered a state since the request-time guard began, and silently skipped if refused. Keep guards free of side effects. Queued targets are in-memory intents - a failure discards them.
- Order: `OnBeforeLeavingState` → `OnLeave` → exit actions → `OnAfterLeavingState`; switch state; `OnBeforeEnteringState` → `OnEnter` → entry actions → `OnAfterEnteringState`; persist if the state type or stored-state reference changed, then run running actions. Return a new stored-state instance for edits that must persist even when the state type is unchanged.
- Re-entering the same state with the same stored instance skips the write - return a new instance from enter when a self-transition must persist.

## State actions

A state can declare actions for entry, while running (after the state is persisted) and exit. Actions run in order and the first failure fails the transition. When activation loads a nonempty `StateMachineState.CurrentState` marker, it skips entry actions, not `OnEnter` or running actions. If there is no marker (including state types without one), entry actions can run on every activation. Keep effects replay-safe.

## Event-sourced state machines

The model is a Chronicle read model and the only source of truth; the grain never writes state. On each delivered event the grain re-reads the model, calls the model-changed hook (previous, current, event context - either may be absent, and they may be the same) and evaluates the transitions declared for that event in order; the first whose guards hold and that the current state allows is taken. On activation the resolve-state decision picks the state from the model - keep it consistent with the transitions.

- Derive the grain class from `EventSourcedStateMachine<TModel>` and its own grain interface from `IEventSourcedStateMachine` (`IGrainWithStringKey`). Do not use `[StorageProvider]`: the base binds read-only Chronicle storage. Integration calls `Refresh(StateMachineRefresh)`; application code calls purpose-built methods on its own interface.
- `StateMachineKey(eventStore, @namespace, eventSourceId)` identifies the grain; the same source id in two namespaces or stores addresses two grains. Use `grainFactory.GetEventSourcedStateMachine<IMachine>(key)`, `(eventStore, eventSourceId)` or `(eventStoreName, eventSourceId, @namespace)`; omit the namespace only to use the default.
- Registration inspects every state machine at startup, registers its projection (if it defines one) and one reactor per state machine for exactly the events it needs. The projection and transitions definitions must use only the builder given - no fields, constructor or services.
- Prefer a passive model: it is computed from the event log on read, so it always includes the delivered event and never waits. For a materialized model, when the delivered event is one its projection handles, delivery waits until the projection has handled that event before refreshing the grain; if `EventSourcedStateMachinesOptions.ModelCatchUpTimeout` passes first it throws `ModelDidNotCatchUp`, so the delivery fails and the reactor's failed partition retries it. A stale model never decides a transition. Fix a recurring `ModelDidNotCatchUp` by making the projection keep up or the model passive, not by removing the wait.
- `DefineTransitions(transitions)` uses `transitions.On<TEvent>().When(model => ...).TransitionTo<TState>()`. `On<TEvent>()` accepts an event type or a base/interface implemented by event types. Multiple `When` calls require all guards to hold; a guarded transition requires a model instance. A refused transition is skipped.
- Startup fails when a projection is defined twice, missing, the machine has no event interest, a transition names a non-event type, or a listed type is not a concrete state machine.
- Enter and model-changed can run again on redelivery or replay: keep side effects idempotent.

## Catalog

- `StateMachine<TStoredState>`: use `StateMachine(IStorage<TStoredState>)` only when supplying storage directly. Override `CreateStates()` (required), `InitialState`, `OnActivation(cancellationToken)`, `ResolveActivationState()` and the four before/after hooks shown above as needed.
- In the grain: `TransitionTo<TState>()`, `CanTransitionTo<TState>()`, protected `TransitionTo(Type)` and `CanTransitionTo(Type)`, `GetCurrentState()`, `GetStates()`, `IsInActiveState`, `Identity`.
- `State<TStoredState>`: `AllowedTransitions`, `CanTransitionTo<TTarget>(state)`, `OnEnter(state)`, `OnLeave(state)`. The grain assigns the state's `StateMachine` reference; use `state.SetStateMachine(machine)` in a spec to substitute it.
- `DefineActions(StateActionsBuilder actions)` declares `OnEntry`, `WhileRunning`, `OnExit`; alternatively override `EntryActions`, `RunningActions`, `ExitActions`.
- `ActionsBuilder.Actions` reads the action list; `Build()` produces a single action executing it in order. `Add(IAction)` adds a custom action.
- `Run(code)` runs code with an `ActionContext` (sync or async); `Call<TService>(call)` resolves a typed service, and `Call(call)` takes the service provider (sync or async).
- `RunProcess(fileName, params string[] arguments)` passes separate arguments without a shell. Use `RunProcess(fileName, arguments, workingDirectory, timeout)` with an argument sequence when specifying a working directory or timeout. Exit code zero succeeds.
- `TransitionTo<TState>()` requests a change from an action; a refusal reports not transitioned. `StartWorkflow(workflow, trigger, scope)` starts a workflow from action context, with an optional scope.
- `Execute<TCommand>(...)` (`Cratis.Choreography.Arc.Actions`) populates a command, optionally with action context, or creates one from the context.
- `Append<TEvent>(..., target)` (`Cratis.Choreography.Chronicle.Actions`) populates an event, optionally with action context, or creates one from it. For an event-sourced machine omit `target` to use its key; supply an explicit target for a stored machine or to append elsewhere.
- `EventSourcedStateMachine<TModel>`: `Key`, `Model`, `DefineProjection(projection)`, `DefineTransitions(transitions)`, `ResolveState(model)`, `OnModelChanged(previous, current, context)`.
- Register via `silo.AddEventSourcedStateMachines(options => ...)` or `services.AddEventSourcedStateMachines(...)` (`Cratis.Choreography.Chronicle.Hosting`). Options: `Discover` (on), `StateMachines` (explicit types), `ModelCatchUpTimeout` (30 s), `ModelCatchUpPollInterval` (50 ms).
