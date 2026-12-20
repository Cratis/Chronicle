<!-- cratis-ai-managed: skills/cratis-discoverability/references/csharp.md -->
# C# discoverability

## Package discovery

- Use the exact NuGet package ID, not just the product name: `Cratis.Arc` is the .NET Arc framework, and `Cratis.Chronicle` is the .NET Chronicle client, not the kernel. Name any host-specific integration in its own description.
- Inspect the effective package metadata, including inherited MSBuild properties. For the NuGet fields and verification steps, see Package metadata in the main skill.
