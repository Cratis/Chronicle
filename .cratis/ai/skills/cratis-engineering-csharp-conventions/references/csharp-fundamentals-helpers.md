<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-fundamentals-helpers.md -->
# Fundamentals helpers

## Contents

- Default
- Use in application code
- Use only when the need applies
- Infrastructure only
- Never in application code

## Default

An application slice needs none of these helpers. Reach for one only when its
stated need applies, and never re-implement one that fits. All of them ship in
the `Cratis.Fundamentals` package; the namespace to import is given per group.

## Use in application code

| Need | Helper | Notes |
| --- | --- | --- |
| Report a failure with its chain of causes | `exception.GetAllMessages()` | Returns the messages along the `InnerException` chain, outermost first. Sibling causes of an `AggregateException` are omitted; only its first inner exception is followed. Global namespace: no `using`. |
| Read the correlation id of the current call | Inject `ICorrelationIdAccessor` and read `Current` (`Cratis.Execution`) | Arc and the Chronicle client register the accessor. The id is ambient to the current async flow and equals `CorrelationId.NotSet` until something sets it. |
| Camel-case a name the way Cratis JSON does | `name.ToCamelCase()` (`Cratis.Strings`) | A name that starts with two capitals is returned unchanged (`URLPath` stays `URLPath`); otherwise the leading capital is lowered. |
| Upper-case the first letter | `name.ToPascalCase()` (`Cratis.Strings`) | Changes the first character only. |

## Use only when the need applies

- **Correlation in a host with neither Arc nor Chronicle (`Cratis.Execution`):**
  call `services.AddCorrelationIdSupport()`. It registers `ICorrelationIdAccessor`
  and `ICorrelationIdModifier` as singletons. Set the id for the current async
  flow with `ICorrelationIdModifier.Modify(id)`; create one with
  `CorrelationId.New()`.
- **Hold work until a signal (`Cratis.Tasks`):** `AsyncManualResetEvent` has
  `WaitAsync()`, `Set()` and `Reset()`. `WaitAsync()` completes once `Set()` has
  been called and keeps completing until `Reset()`. Create it with `new`. Mainly
  for infrastructure and specifications.
- **Substitutable delays and timers:** `ITaskFactory` (`Cratis.Tasks`: `Run`,
  `Delay`) and `ITimerFactory` (`Cratis.Timers`: `Create`, returning a
  disposable `ITimer`) let a specification replace background work, delays and
  timers. The shipped implementations, `TaskFactory` and `TimerFactory`, wrap
  `Task.Run`, `Task.Delay` and `System.Threading.Timer`. `Cratis.Tasks.TaskFactory`
  shares its name with the one in `System.Threading.Tasks`; qualify it where both
  namespaces are imported.
- **Reshape a live query result (`Cratis.Reactive`):** return the store's subject
  unchanged by default. Only when each emission must be mapped to another shape:
  - `TransformingSubject<TSource, TResult>.CreateSubscriberScoped(sourceFactory, transform)`
    connects on the first subscriber and disconnects when the last one leaves;
    concurrent subscribers share that one connection. Disposing the last
    subscription returned by `Subscribe` therefore disposes the wrapper's
    upstream subscription to the source; it does not dispose or complete the
    source object itself, and the next subscriber calls the factory again. Use
    it only when the factory returns a cold, restartable source, never an
    already-running subject.
  - `new TransformingSubject<TSource, TResult>(source, transform)` subscribes to
    an existing subject immediately and emits every value transformed. It holds
    its own subscription to the source until the source completes or the
    wrapper is disposed; disposing a subscription returned by `Subscribe` does
    not release it. Arc disposes only that returned subscription when a client
    disconnects, so never return this form from a query on its own: the code
    that creates it must also dispose it or complete the source, or the store
    watcher keeps running.
  - `subject.CompletedBy(cancellationToken)` completes the subject when the token
    is cancelled, for every subscriber. Call it only on a subject that the
    cancelled operation itself created and owns; on a shared subject one
    caller's cancellation ends the stream for everyone.

  Keep the query's shape either way: declare the return type as
  `ISubject<TReadModel>` or `ISubject<IEnumerable<TReadModel>>`, not as
  `TransformingSubject<,>`, and keep the method on the read model it returns.
  That declared type satisfies only the return-shape check of model-bound query
  discovery. The method must still be a public, static, non-generic method
  without a parameter of the read model's own type, and it must carry `[Query]`
  when the read model sets `RequireQueryAttribute = true`.
- **Merge lookups (`Cratis.Collections`):** `lookups.Combine()` turns a sequence
  of `ILookup<TKey, TElement>` into one lookup.
- **Match an existing XOR-derived identity (`Cratis.Guids`):** `a.Xor(b)`
  combines two GUIDs bytewise. Use it only to stay compatible with identities
  already derived that way. For a new derived identity whose input is stable
  and not sensitive, use the name-based UUID in `cratis-fundamentals-name-value`.
  Anyone who knows the namespace and the name can recompute that id, so when
  the input must stay private use an opaque, randomly generated id instead.

## Infrastructure only

These exist for framework, tooling and schemaless plumbing. An application slice
that needs one is usually missing a typed model or a discovered set.

- **Reflection (`Cratis.Reflection`):** `HasAttribute<T>()`, `HasInterface<T>()`,
  `ImplementsOpenGeneric(type)`, `IsDerivedFromOpenGeneric(type)`, `IsRecord()`,
  `IsNullable()`, `IsEnumerable()`, `GetEnumerableElementType()`,
  `GetSettableProperties()` and the constructor lookups
  (`HasDefaultConstructor()`, `GetNonDefaultConstructor()`). To find
  implementations or marked types in a slice, use
  `cratis-fundamentals-type-discovery` instead.
- **JSON nodes (`Cratis.Json`):** `JsonObject.AsExpandoObject()`,
  `JsonValue.ToTargetTypeValue(type)`, `object.ToJsonValue()` and
  `JsonElement.TryGetValue(out value)` map selected JSON nodes and plain
  values onto each other for content without a schema. Each supports its own
  set of types and they are not round-trip converters: `ToJsonValue()` writes a
  boolean, for example, while `TryGetValue` returns `false` for one. A typed
  model never needs them. To copy
  a node, call the `DeepClone()` instance method that `System.Text.Json`
  already provides.
- **Non-generic sequences (`Cratis.Collections`):** `CountElements()` and
  `ToObjectArray()` work on an untyped `IEnumerable`.
- **A value that may be a task (`Cratis.Tasks`):**
  `AwaitableHelpers.AwaitIfNeeded(value)` awaits a `Task`, `ValueTask` or their
  generic forms held as `object` and returns `(IsAwaitable, Result)`. `Result` is
  the awaited value, `null` when the task carries none, or the input itself when
  it was not awaitable. For code that invokes methods by reflection.

## Never in application code

- **`ForEach` on a sequence (`Cratis.Collections`):** write a `foreach` loop for
  effects.
- **`TimedLogging`:** writes timing to the console. Log through generated
  messages (see Logging in `csharp-exceptions-logging-and-di.md`).
- **`AssemblyHelpers` (`Cratis.Types`):** resolves assemblies by name. Use
  `cratis-fundamentals-type-discovery`.
