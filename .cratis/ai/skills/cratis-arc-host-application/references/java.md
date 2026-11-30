<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/java.md -->
# Start a Java Spring Boot host

Annotate the entry class with `@SpringBootApplication` and start it from `main` with `SpringApplication.run(LibraryApplication.class, args);`. Build with the Arc adapter generation enabled so the application has endpoints to register.

Keep all package segments by default. Set `cratis.arc.endpoints.segments-to-skip-for-route` only to remove a known package prefix from generated routes. Do not copy a skip count from another service: it changes the generated path. Send a query to the generated route of a registered read model. Expect its data in the query result; for a missing route check the generated manifest and endpoint prefix before changing the handler.

Match `cratis.arc.endpoints` prefix and `segments-to-skip-for-route` to the generator, including kebab-case path segments. Compare an emitted Java-backed URL with the Spring route; a client compile alone does not check either setting.
