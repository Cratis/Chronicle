<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/typescript.md -->
# Type discovery in TypeScript

Not supported in this SDK: a type universe, implementation sets and naming-convention binding. Interfaces do not exist at runtime, so nothing can enumerate their implementations. Instead, register each implementation and expose the set as one service.

Names in the example are illustrative.

```typescript
import { ArcApplication, serviceToken } from '@cratis/arc.core';

export abstract class ExportFormat {
    abstract canHandle(mediaType: string): boolean;
    abstract render(summary: Summary): string;
}

export const exportFormats = serviceToken<readonly ExportFormat[]>('export-formats');

const builder = ArcApplication.createBuilder();
builder.services.addSingleton(CsvExportFormat);
builder.services.addSingleton(JsonExportFormat);
builder.services.addSingleton(exportFormats, async scope => [
    await scope.resolve(CsvExportFormat),
    await scope.resolve(JsonExportFormat)
]);
```

- Add each new implementation to the factory. That list is the composition root that discovery replaces in C#.
- Inject the token like any other service, for example `static inject = [exportFormats] as const` on the consumer class.
- Register each token once. A class discovered by `builder.discover(...)` and decorated with `@singleton()`, `@scoped()` or `@transient()` is registered by its own class token, not into a set.
- Choose the lifetime of the set token so that it never captures a shorter-lived implementation: a singleton set must resolve only singletons.
- Dispatch works as in the skill: filter the set by the contract's question, use exactly one match, refuse when there is none, and fail on more than one.

For registration, injection and scopes, see `cratis-arc-host-application`.
