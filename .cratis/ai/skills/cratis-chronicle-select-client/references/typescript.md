<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/typescript.md -->
# Select the Node application client

From the Node server run `npm install @cratis/chronicle`, then import the application client:

```ts
import { ChronicleClient } from '@cratis/chronicle';
```

Build the server and inspect its resolved dependencies. Let the application client resolve its own `@cratis/chronicle.contracts` dependency. If the import fails and only the contracts package is installed, fix the direct application dependency. Loading a generated service definition is a protocol check, not evidence that the application client can register observers.
