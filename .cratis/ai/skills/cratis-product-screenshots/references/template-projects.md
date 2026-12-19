<!-- cratis-ai-managed: skills/cratis-product-screenshots/references/template-projects.md -->
# Capture a freshly generated project

A template shot claims "this is what the command gives you", so generate the project from the published template package, in a .NET environment that has never seen another template.

## Scaffold in a private .NET home

`dotnet new` keeps installed template packages and its cache under the .NET CLI home, which is the user's home directory unless `DOTNET_CLI_HOME` says otherwise. Set both before the first `dotnet` command, including `list` and `install`, so the real template set is neither shown nor changed.

This recipe is for macOS or Linux. On Windows, .NET finds the user profile without consulting `HOME`, so run the scaffold in a Linux container or under a separate operating-system account created for the shot.

```bash
: "${scratch:?set scratch to an empty directory created for this shot}"
export HOME="$scratch/home" DOTNET_CLI_HOME="$scratch/dotnet" DOTNET_NOLOGO=1
mkdir -p "$HOME" "$DOTNET_CLI_HOME" "$scratch/out"
dotnet new install Cratis.Templates
dotnet new list cratis
dotnet new cratis-chronicle-console -n Demo -o "$scratch/out/Demo"
```

- **Version.** `dotnet new install` prints the package version it installed. Record it with the shot, so a later regeneration can say what changed. Record the .NET SDK version from `dotnet --version` beside it, because the templates target a specific SDK.
- **Short name.** Take it from the `Short Name` column of `dotnet new list cratis`, and read the options with `dotnet new <short-name> --help`. Several templates share the short name `cratis` and are told apart by language, so pass the language option that help shows when the shot is of one of them.
- **Post-creation actions.** Templates run actions after generating files, such as restoring packages or installing frontend dependencies, and some run scripts. Preview them with `--dry-run`, which lists every file and action without creating anything. For a template that runs scripts, decide with `--allow-scripts yes` or `--allow-scripts no` instead of leaving a prompt in a recording; a template without script actions rejects the option, so add it only where help or the dry run shows it applies.
- **Output folder.** `-o` puts the project under the scratch directory, and `-n` sets the name that appears in file names and namespaces. Choose a name fit to publish.

## What to capture

- The command and its printed result: record them with a tape, as in [terminal clips](terminal-clips.md), started with the same exported variables.
- The generated tree or a file: capture it from the output folder. Show paths relative to the project root, because an absolute scratch path carries the user name.
- The generated application running: only after the check below.

## Run the generated application only against its own Chronicle

The generated console program creates its client with no arguments, which connects to port 35000 on `localhost`, and its Compose file publishes fixed host ports. When Compose fails to start, or another Chronicle answers on that name and port, the program appends its events to that server. Start Compose under a project name nothing else uses, and prove the endpoint before running anything:

```bash
set -euo pipefail
cd "$scratch/out/Demo"
project="shots-$(date +%s)-$$"
[ -z "$(docker ps -aq --filter "label=com.docker.compose.project=$project")" ] \
  || { echo "Compose project $project already exists" >&2; exit 1; }
trap 'docker compose -p "$project" down -v' EXIT
docker compose -p "$project" up -d
cid="$(docker compose -p "$project" ps -q chronicle)"
[ "$(docker inspect --format '{{.State.Running}}' "$cid")" = true ]
endpoint="$(docker port "$cid" 35000/tcp)"
case "$endpoint" in
  127.0.0.1:*) ;;
  *) echo "unexpected binding: $endpoint" >&2; exit 1 ;;
esac
```

- **Order matters.** The existence check runs first, so the cleanup `trap` can only ever remove a project this script created; the `trap` is set before `up`, so a half-started project is removed too. `up` itself fails, and stops the script, when one of the fixed host ports is taken.
- Apply the local-daemon checks and the health wait from [seeded Chronicle](seeded-chronicle.md), with this `cid` and `endpoint`.
- `chronicle` is the service name in the console template; read it from the generated Compose file for another template.
- **Point the program at the verified endpoint.** In the copy that will run, pass the client constructor a connection string: the development connection string from Chronicle's documentation with its host and port replaced by `$endpoint`. Never run the program on its `localhost` default. This is a one-line change to the generated program, so capture source files from an untouched scaffold, and say so in the caption when the changed line is visible.
- Then run the program as its generated README says, inside the same script, and capture terminal output with a tape or a web page as a [browser still](browser-stills.md).

## Finish

Remove only the scratch directory and what the script started. Do not run `dotnet new` with the real home to compare before and after: a `dotnet` command there can itself write first-use state or caches. The evidence that the real home is untouched is that every `dotnet` command in the script ran with the private homes exported.
