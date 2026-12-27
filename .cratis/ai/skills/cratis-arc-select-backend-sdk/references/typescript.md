<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/typescript.md -->
# Node: prove a command through the owning service

## Contents

- Set up the server project
- Bind the command and its dependency
- Generate metadata and start the host
- Check the HTTP contract
- Not supported in this SDK

Choose `@cratis/arc.core` for a TypeScript **Node server**. If the TypeScript project is only a web UI, use its client proxy and register the handler in the owning backend instead. Names below are illustrative.

## Set up the server project

Use Node.js 22 or newer. Arc packages are ES modules only, so `package.json` needs `"type": "module"`. No database, container or event store is needed for this proof.

```sh
npm install @cratis/arc.core @cratis/fundamentals @opentelemetry/api
npm install --save-dev @cratis/arc.proxygenerator typescript @types/node tsx
```

In the server `tsconfig.json`, compile decorators as standard decorators: put `ESNext.Decorators` in `lib` and leave `experimentalDecorators` out. Use `"module": "NodeNext"` with `"moduleResolution": "NodeNext"` and write relative imports with a `.js` extension; `verbatimModuleSyntax` means type-only imports use `import type`. Include the entry point and the artifact folder, and exclude generated `*.proxy.ts` files and UI components from the server build.

## Bind the command and its dependency

Arc discovers artifacts under one root folder and derives each route from the artifact's folder below that root and its class name. Here the root is `Features` and the files live in `Features/Tasks`.

```ts
// Features/Tasks/Tasks.ts
import { ConceptAs, Guid, field } from '@cratis/fundamentals';
import { query, readModel } from '@cratis/arc.core';

export class TaskId extends ConceptAs<Guid> { static readonly valueType = Guid; }
export class TaskTitle extends ConceptAs<string> { static readonly valueType = String; }

@readModel()
export class Task {
    @field(TaskId) id: TaskId;
    @field(TaskTitle) title: TaskTitle;

    constructor(id: TaskId, title: TaskTitle) {
        this.id = id;
        this.title = title;
    }

    @query()
    static allTasks(tasks: Tasks): Task[] { return tasks.all(); }
}

export class Tasks {
    readonly #items = new Map<string, Task>();
    register(id: TaskId, title: TaskTitle): void { this.#items.set(id.toString(), new Task(id, title)); }
    all(): Task[] { return [...this.#items.values()]; }
}
```

The command takes data from the request, but **not** the service that writes it; the handler parameter is resolved from the host's services.

```ts
// Features/Tasks/Registration/Registration.ts
import { command, CommandValidator, validator } from '@cratis/arc.core';
import { field } from '@cratis/fundamentals';
import { TaskId, TaskTitle, Tasks } from '../Tasks.js';

@command()
export class RegisterTask {
    @field(TaskId) id!: TaskId;
    @field(TaskTitle) title!: TaskTitle;

    handle(tasks: Tasks): TaskId {
        tasks.register(this.id, this.title);
        return this.id;
    }
}

@validator(RegisterTask)
export class RegisterTaskValidator extends CommandValidator<RegisterTask> {
    constructor() {
        super();
        this.ruleFor(command => command.title).notEmpty();
        this.ruleFor(command => command.title).maxLength(100);
    }
}
```

## Generate metadata and start the host

TypeScript erases parameter types, so Arc reads handler dependencies from a generated metadata module. Wire the host to the discovered folder and that module:

```ts
// main.ts
import { ArcApplication } from '@cratis/arc.core';
import { metadata } from './Features/generatedMetadata.js';
import { Tasks } from './Features/Tasks/Tasks.js';

const builder = ArcApplication.createBuilder();
builder.useGeneratedMetadata(metadata);
builder.services.addSingleton(Tasks);
await builder.discover(new URL('./Features/', import.meta.url));
const app = await builder.build();
await app.run({ port: Number(process.env.PORT ?? 3000) });
```

Generate the module with the proxy generator. It takes absolute paths and an existing output folder; when the output is the artifact folder itself, `--use-proxy-file-suffix` is required so client proxies stay distinct from backend modules.

```sh
npx arc-proxygenerator --project "$PWD/tsconfig.json" --artifacts "$PWD/Features" \
  --output "$PWD/Features" --use-proxy-file-suffix --metadata "$PWD/Features/generatedMetadata.ts"
npx tsx main.ts
```

Commit the generated metadata and never edit it. Regenerate after every change to a command, read model, validator or handler signature. Startup checks the emitted runtime shape, so it may miss a type-only change, such as a different service type on a handler parameter. Gate the committed module by running the same generator command with `--check-metadata` appended; it re-analyzes the source and fails on stale output. Add `--watch` instead for a development loop. Plain `node main.ts` cannot run decorators; use `tsx` while developing, or compile and run the emitted JavaScript. If an operation is missing, check that the discovered folder contains it and that the handler requests the same `Tasks` token the host registers; the singleton lets the query see the command's write.

## Check the HTTP contract

Use the service's actual route. With the layout above the routes are the `api` prefix, the kebab-case folders under `Features`, and the kebab-case command or query name. On a fresh instance, execute a valid command and then an invalid one with a different ID:

```sh
api=http://127.0.0.1:3000/api/tasks
route=$api/registration/register-task
post() { curl -si -H 'Content-Type: application/json' -d "$2" "$1"; }
post "$route" '{"id":"11111111-1111-4111-8111-111111111111","title":"Review"}'
bad='{"id":"22222222-2222-4222-8222-222222222222","title":""}'
post "$route" "$bad"
curl -sS "$api/all-tasks"
```

Check `isSuccess: true` and the first ID in `response`. The second POST should return HTTP 400, `isSuccess: false`, and a `validationResults` entry whose `members` includes `title`. In the query's `data`, check the first ID and title are present and the second ID is absent. For validation alone, `post "$route/validate" "$bad"` checks the input without executing the handler. On a secured host send the credentials the service requires. For a shared client, repeat the execution probes on each backend; compare method, route, JSON casing, reply and rejection rather than assuming compatible declarations.

## Not supported in this SDK

- Hosting the Node command with a browser proxy: run the handler in `@cratis/arc.core` and call it from the proxy.
- Inferring a durable append from `isSuccess`, `response` or the in-process query: this example writes to a map that vanishes on restart. If durability is required, connect the owning service to persistent storage and verify the write by reading from that store independently. For an event store use `cratis-chronicle-select-client`.
