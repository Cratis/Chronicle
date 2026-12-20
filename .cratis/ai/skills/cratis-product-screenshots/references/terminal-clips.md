<!-- cratis-ai-managed: skills/cratis-product-screenshots/references/terminal-clips.md -->
# Capture CLI output or the terminal Workbench

VHS renders a `.tape` script by typing real keystrokes into a real terminal, so what the clip shows is what the tool printed. Keep the tape with the publishing project and render it again for each release.

## Tape

```
Output observers.gif
Source style.tape
Hide
Type "export PS1='$ ' && clear" Enter
Show
Type "cratis chronicle observers list -e Library -n Default" Enter
Wait+Screen /Active/
Sleep 2s
Screenshot observers.png
Sleep 500ms
```

`style.tape` holds what every clip in the set shares:

```
Set Shell bash
Set FontSize 22
Set Width 1100
Set Height 600
Set Theme "Catppuccin Mocha"
```

- **Validate, then render.** `vhs validate observers.tape` parses the tape without running it and exits non-zero on an unknown command; `vhs observers.tape` renders it. Key names are spelled out: `Escape` is a command and `Esc` is a parse error.
- **Wait on output, not on time.** `Wait+Screen /regex/` continues when the pattern is on screen and abandons the recording after its timeout (15 seconds unless set, as in `Wait+Screen@30s /regex/`). Plain `Wait` checks only the last line. Use a pattern that only the claimed state prints, and `Sleep` only to hold a finished frame long enough to read.
- **Check the exit code and the output.** Delete the previous outputs before rendering. Accept a render only when `vhs` exits with 0 and every declared `Output` and `Screenshot` file is new, non-empty and decodes to the frames the tape should produce (see [publication review](publication-review.md) for counting them). Neither check alone is enough: a stale file can outlive a failed render, and VHS releases differ in how they report an abandoned recording.
- **`Screenshot`** saves a still of the terminal at that point in the tape, so one tape can produce both the still and the clip. Keep a short `Sleep` after it so the still is not the tape's very last frame.
- **`Hide` and `Show`** stop and resume capture for setup such as clearing the screen. Hiding setup does not clean a later frame: text still on screen when `Show` runs is recorded.
- `Output` may appear more than once, for example a `.gif` and an `.mp4`, or a directory ending in `/` for a PNG sequence.
- The store, namespace and wait pattern in the example are placeholders for the seeded ones.

## Environment

The recorded shell inherits the environment `vhs` was started in. Start it through the clean-environment wrapper from [seeded Chronicle](seeded-chronicle.md), not from a working shell:

```bash
shot vhs observers.tape
```

- **Private home.** The CLI keeps contexts and cached tokens under `.cratis` in the user's home directory. On macOS and Linux, with `HOME` pointing at the scratch home, neither a real server name nor a path with a user name can reach a frame, and nothing the recording does touches the real configuration.
- **Windows.** Changing `HOME` does not move the home directory there: .NET tools, the Cratis CLI among them, resolve the user profile from the operating-system account. Record in a disposable Linux environment such as a container, or under a separate operating-system account created for the shot; do not rely on this wrapper.
- **Connection in the environment.** With `CHRONICLE_CONNECTION_STRING` set by the wrapper, typed commands need no `--server`, so credentials stay out of the frame. Add a tape `Env` line only for values that are safe to read in the tape file.
- **Human output.** Left on `auto`, the CLI prints tables to an interactive terminal but compact JSON when it detects a coding agent, plain text when `NO_COLOR` is set, and JSON when its output is piped. The wrapper removes the agent and color variables; pass `-o table` in any command the tape pipes.
- **No update hint.** `CRATIS_NO_UPDATE_CHECK=1` skips the CLI's update check, which keeps the version notice out of the frame.
- **Prompt and paths.** Set a short prompt in the hidden setup and run from a directory whose name is fit to publish.

## Terminal Workbench

`cratis chronicle workbench -e <store> -n <namespace>` opens the full-screen view, and the tape then drives it with key commands. Take view numbers, filter syntax and key bindings from `cratis-cli-terminal-workbench` (in `cratis/cli/terminal-workbench`), and dry-run each key in a real terminal before writing it into the tape, since a key the terminal does not deliver leaves the clip on the wrong view without an error.

- Wait on text that only the target view shows before each `Screenshot`.
- The view refreshes on an interval, so let a clip that claims a live update span at least one refresh.
- Record only reads. The row keys that retry, replay or remove change the store, and a publishable clip of one needs a store seeded for exactly that.
- Quit the Workbench inside the tape so no process outlives the render.

Continue with [publication review](publication-review.md); a clip is reviewed frame by frame.
