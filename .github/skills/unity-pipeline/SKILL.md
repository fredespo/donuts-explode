---
name: unity-pipeline
description: Drives a running Unity Editor or dev Player through the com.unity.pipeline package to compile, run tests, run C#, method-reload code, enter Play Mode and capture screenshots. Use when asked to drive, test, debug or inspect a live Editor or Player.
---

# Unity Pipeline (agent control)

Invoke commands with `unity command <group> <name> [args]` (`unity cmd` is the same). Two servers
exist: **Editor** (`7800-7849`, starts with the Editor) and **Runtime** (`7900-7949`, only in a dev
Player build; add `--runtime <process name>`). `console write`, `runtime set_time_scale` and
`runtime status` exist only on the Runtime server: they fail against an Editor.

## Before you start

1. Read the project's Editor version in `ProjectSettings/ProjectVersion.txt`. Some commands need a
   minimum version (section 2), so pick the steps that match it.
2. Read the [Topic map](#topic-map) pages for the task, and read them again if a step fails: what
   you know about this package may be for another version.
3. Before changing the project, check that the user can roll back, for example that the project is
   under version control. If they can't, ask before you go on: a change they can't undo is theirs to
   accept. Don't commit their work yourself.
4. Do only what the user asked. Don't change unrelated assets, settings or files: the user has to
   review everything you leave behind.

## 1. Connect to the Editor

**Always pass `--project-path <project>`, set `UNITY_PROJECT_PATH`, or run `unity` from inside the
project folder.** A project folder holds exactly one Editor, so this is unambiguous and reads the
Editor's port and token straight from the project. Without it every call searches the running
Editors, which costs a second or more each time. Don't use `--port`, `--pid` or `--instance` unless
the user asks for them.

**Before the first call to an Editor, run `unity pipeline editors --json`** and find the entry
whose `projectPath` is the project. If `safeMode.detected` is `true`, the Editor is in Safe Mode
(it opened with compile errors) and its server doesn't answer: stop and tell the user, who must
fix the errors or leave Safe Mode in the Editor. Calls to it fail with "Pipeline server isn't
reachable" and don't mention Safe Mode, so retrying won't help. `safeMode` is `null` when the
Editor is not in Safe Mode.

```bash
export UNITY_PROJECT_PATH=<project>   # once per shell; every call below then targets this Editor
unity pipeline install                # add the package to the project, if it is missing
unity status --until-ready            # wait for an Editor that is starting
unity command editor status           # confirm the Editor server answers
```

An Editor that was already open picks up the package on its next refresh, usually when its window
regains focus. Until then `unity status` reports `STATUS_PIPELINE_LOAD_PENDING`; if that persists,
ask the user to switch to the Unity Editor window.

**Exit codes** tell "rewrite the invocation" from "the Editor failed" from "try again":

| Exit | Meaning | What to do |
|------|---------|------------|
| `2` | Bad arguments. Nothing ran. | Fix the command line; the error names the problem. Don't retry unchanged. |
| `6` | The command ran and failed. | Read the error. Retrying the same invocation will not help. |
| `8` | Tests ran and some failed. | Read the failures; fix them before re-running. |
| `12` | No Editor answered. | Expected for a few seconds during a domain reload (after a recompile, entering Play Mode): run `unity wait ready`, then retry. If it lasts, the Editor is closed or blocked. |
| `13` | Unknown command, or the command found nothing. | For an unknown command, pick from the candidates the error lists by what you meant, reading each one's effect and description; none is the one to run by default. Look further with `unity command --query <term>`. |
| `14` | Timed out. | "did not start" means another command held the Editor and nothing ran: retry once it is free. "did not complete" means it ran and may still be running: check the result before repeating a command that changes anything, or the change can happen twice. |

## 2. Keep the Editor responsive

An Editor driven from a terminal is unfocused, and Unity then throttles or stalls updates, compiles
and the game loop. Do this before any other work:

```bash
unity command editor set_auto_tick --enabled true   # the Editor keeps updating while unfocused
```

Auto tick lasts until the Editor quits; set it again after a restart. When you are done driving the
Editor, put auto tick back the way you found it. It should be off by default.

```bash
unity command editor set_auto_tick --enabled false
```

In Play Mode the game also needs **Run In Background**, or it pauses while the Editor is unfocused.
Enter Play Mode with the Pipeline command, which turns it on for that session and restores the
project's value on exit:

```bash
unity command editor.playmode start    # Run In Background on until play mode exits
unity command editor.playmode stop
```

For a Play session you did not start, use `unity command editor.playmode set_run_in_background --enabled true`.
`editor status` reports `runInBackground`.

`editor.playmode start` runs the open scene as one instance, never virtual players. Run a Play Mode
scenario with the scenario commands (`editor.playmode start_scenario` and the others in that group).
They need Unity 6000.3+ and the `com.unity.multiplayer.playmode` package; without both they don't
exist, so check that `unity command editor.playmode` lists them.
On 6000.5+ `editor.playmode start` refuses while a scenario is active.

**A command that hangs usually means a modal dialog is open.** `unity command editor status` answers
even then; `status: "blocked_by_dialog"` means stop retrying and tell the user what the dialog says
(`dialog.title`, `message`, `buttons`). Press a button yourself only where this skill names it
(section 9), with `unity command editor dialog answer <id> <button>`.

## 3. Discover commands, don't guess

```bash
unity command                  # every command group, with its command count
unity command <group>          # the group's commands, each with its flags (? marks optional) and help
unity command --query <term>   # search names, descriptions and tags
```

This skill covers only the core loop. Scenes, GameObjects, assets, prefabs, animation, builds,
packages, settings and the rest each have a group: list it before using it, and look for a command
before writing a `script eval`. Add `--result-only` to print only the command's result.

`unity command <group> <name> --help` prints the generic usage, not that command's flags: read them
from `unity command <group>`.

## 4. Edit, compile, test

```bash
# 1. Edit C# files on disk.

# 2. Recompile, and wait until the compile and its domain reload are over.
unity command script recompile --wait
#    A failed compile exits 6 and prints its "errors" array: fix them before testing.

# 3. Run tests, filtered to keep the run short.
unity command test run --mode editor --filter MyFixture.MyTest
unity command test run --mode playmode --async-tests true --wait   # waits through the reload
```

`--wait` prints the final status and exits with its outcome: 6 for a failed compile, 8 for failed
tests, 14 when `--timeout` (default 600 s with `--wait`) runs out. Connection errors during the reload are
handled for you: don't poll `script recompile_status` or `test status`.
With a CLI that has no `--wait`, poll `script recompile_status --id <id>` or `test status --id <id>`
from the reply's `operation` until the status is final.

`test run` modes: `editor` (default), `playmode`, `all`; the last two need `--async-tests true`.
`--filter-type` is `testName`, `assembly` or `category`. Use `unity command test list` to see the tests.
A domain reload drops a synchronous run: abort it with `unity command test cancel`, then run the
tests with `--async-tests true --wait`. If a failing run returns an opaque result, re-run it with a
narrower `--filter`.

## 5. Waiting

A domain reload ends every wait inside the Editor, so a compile, an asynchronous test run or a
build is waited on from the CLI. `--wait` works on any `unity command`: it waits for the operation
the command returned, or, after a command that can reload the domain (entering Play Mode, changing
packages or defines), until the Editor is ready again. Otherwise it returns at once.

| Waiting for | Use |
|-------------|-----|
| A compile, an asynchronous test run, a build | `--wait` on `script recompile`, `test run --async-tests true`, `build run` |
| An operation started without `--wait` | Pipe its JSON result to `unity wait operation` |
| The Editor to serve commands again after a domain reload | `unity wait ready` |
| A value in the running game or the Editor | `job wait`, or `await Wait.Until(...)` in `script eval` |
| A long EditMode run or eval | `--detach`, then `unity job wait <job-id>` |
| An Editor that is starting | `unity status --until-ready` |

```bash
unity command script recompile --json | unity wait operation
```

```bash
unity command job wait --condition '{"member":"UnityEngine.Time.time","op":"greaterThan","value":5}'
```

A `job wait` holds every other command until it ends, so use it only for something already in
motion and shorter than 30 s. When the condition depends on a command you still have to send, add
`--async true` and poll `unity command job wait_status --wait-id <id>`. `--on-met` captures the Game view in
the frame the condition holds. An async wait does not survive a domain reload.

## 6. Fewer, smaller calls

Each call costs a process start and a turn. Group them:

```bash
# Several commands in one request; a later one can use an earlier result.
unity command job batch --operations '[
  {"command":"gameobject create","params":{"name":"Ball"}},
  {"command":"component add","params":{"target":"$0.instanceId","type":"Rigidbody"}}]'

# Only the console entries logged since the last read: pass back the cursor and session it returned.
unity command console get --level error --since <cursor> --since-session <session>
```

`job batch` takes `--dry-run true` to validate and `--result-fields` to trim results. It refuses
`script recompile`, `script eval`, `script run`, `test run` and the play mode commands. By default
it is transactional, and then it also refuses any command that isn't read-only or declared
`Revertible`, such as asset, file and settings writes: pass `--transactional false` for those.

Always give a `capture` command `--output-path`: without it the image comes back inline as base64.

## 7. Running C# in the Editor

Use a command when one exists. Otherwise:

```bash
unity command script eval "return UnityEngine.Time.timeScale;"       # a line or two
unity command script eval --file AgentScripts/Scratch.cs              # a script file
unity command script run --file AgentScripts/Build.cs --entry Build.All   # a named static method
```

- **Code goes in files, outside `Assets/`**, so writing it triggers no import or domain reload. Never
  send multi-line escaped C# on the command line. Paths resolve from the project root.
- **Build players with `unity command build run --confirm true --wait`**, not
  `BuildPipeline.BuildPlayer` in a script, which stops on Unity's save prompt when a scene is unsaved.
  `--wait` returns the final `build status` and exits non-zero when the build fails; no polling.
- `--dry-run true` compiles without running. `--auto-import` adds missing `using` lines.
- A failed eval exits 6 with an `errorCode`: `COMPILATION_ERROR`, `RUNTIME_EXCEPTION`, `TIMEOUT` or
  `INVALID_COMMAND_ARGS`.
- **The same eval written three times becomes a project command**: a static method in an Editor
  assembly tagged `[CliGroupCommand(Group, "description", Effect = CommandEffect.ReadOnly)]`
  (declare the `Effect`; a command that changes things isn't `ReadOnly`), callable as
  `unity command <group> <name>` after the next recompile, with argument parsing, `--format json`
  and exit codes for free. Refer to `creating-commands.md`.

## 8. Changing code in a running game

`[MethodReload]` swaps a method's body in the running game, with no domain reload:

1. Tag the method `[MethodReload]` and recompile **before** entering Play Mode. The hook is compiled
   in, so tagging a method while the game runs does nothing: exit Play Mode, recompile, enter again.
2. Edit the body on disk, then apply it; add `--pdb` so breakpoints bind:
   ```bash
   unity command script.methodreload reload Assets/Spinner.cs --pdb
   ```

`reload` runs on Mono only: Editor Play Mode and Mono dev builds. For an IL2CPP player use
`script.methodreload reload_player`; `reload_editor` tries the same interpreter in the Editor first.
Play Mode needs **Project Settings > Pipeline > Runtime > Enable in Development & Profiled Builds**.
With `reload` the body can only use public members of its type; the interpreter commands reach any member.
`reload_player` needs a Development Build made with `--options '["Development","ConnectWithProfiler"]'`.

## 9. Input for play-testing

`runtime simulate_key` and `runtime simulate_pointer` press keys and the pointer in the running
game by writing Input System state. Pipeline can't drive the legacy Input Manager
(`UnityEngine.Input`), and never will: gameplay that reads it can't be play-tested from the CLI. So:

- Write gameplay input against the Input System (`Keyboard.current`, `Mouse.current`, Input
  Actions), not `Input.GetKey` or `Input.GetAxis`.
- Keep the `com.unity.inputsystem` package, and **Project Settings > Player > Active Input
  Handling** on **Input System Package** or **Both**, never **Input Manager**.

`simulate_pointer` positions are Game view pixels from the bottom-left. `capture game_view` reports
that size as `gameViewWidth` × `gameViewHeight`. The result's `Hits` lists what is under the
position, and `Hits[0]` is what receives the event (`runtime.md` has the one exception); a `click`
on nothing warns on stderr.

Where the package is missing or Active Input Handling excludes it, both commands exit 6 and the
error says what to change; while the Input System's prompt (step 2) is open, they exit 18 instead.
To fix it:

1. If the package is missing, add it. The prompt in step 2 opens a few seconds after the domain
   reload that follows:
   `unity command package add --name com.unity.inputsystem --confirm true --wait true`
2. Once per Editor session, the Input System asks "Input System native platform backend not
   enabled". It opens only once the Editor updates, so it needs auto tick on (section 2). Its
   enable button (**Enable and Restart**; **Enable & Restart** in Input System 1.x) turns it on
   beside the Input Manager (**Both**) and restarts the Editor. `Input` code still compiles, but
   simulated input doesn't reach it: move the gameplay you play-test to the Input System.
   ```bash
   unity command editor dialog            # id and buttons; none listed: auto tick on, look again
   unity command editor dialog answer <id> "Enable and Restart"
   unity status --until-ready
   unity command editor set_auto_tick --enabled true              # the restart turned it off
   ```
3. Still no prompt a few seconds after the Editor is ready with auto tick on (already answered this
   session, or `editor dialog` is an unknown command): ask the user to set Active Input Handling to
   **Both**, which restarts the Editor.

## Final checks

1. Check that the project has zero console errors:
   ```bash
   unity command console status              # groundTruth.consoleErrors must be 0, compilationFailed false
   unity command console get --level error   # read any errors it reports
   ```
2. If you changed runtime behaviour, enter Play Mode (`unity command editor.playmode start`), exercise
   the change, and check it: read back the `Debug.Log` lines you added with `unity command console get`,
   or look at the result with `unity command capture game_view --output-path Screenshots/check.png`.
   Then stop Play Mode and remove those lines unless the user wants them kept.
3. If the fix doesn't work, go back and reread the relevant [Topic map](#topic-map) pages before you
   try again, rather than retrying from memory.

## Final report

End with a short report to the user:

- What you changed, by file, and the commands that verified it (test results, console status).
- Side effects: auto tick left on when it was off before (refer to section 2), Play Mode still
  running, files written outside `Assets/` (such as `AgentScripts/` or screenshots).
- Anything the user must do or decide next, such as a failure you could not fix or a dialog only
  they can dismiss.

## Topic map

The Pipeline package ships its documentation in its `Documentation~` folder. For a registry install
that is `<project>/Library/PackageCache/com.unity.pipeline@*/Documentation~/`; the same pages are
published at `https://docs.unity3d.com/Packages/com.unity.pipeline@<VERSION>/`. Only read what you need.

Prefer the local copy: it matches the installed package. For the live pages, fetch the exact URL
rather than searching; `<VERSION>` is the major.minor of `com.unity.pipeline` in
`Packages/packages-lock.json`, e.g. `@1.0`.

| Topic | Page |
|-------|------|
| Connecting to an Editor or Player, ports, `--project-path` | `connectivity.md` |
| `editor status`, `editor set_auto_tick`, Run In Background, modal dialogs | `commands/editor-lifecycle-and-observability.md` |
| `script recompile`, `script eval`, `script run` | `commands/scripts.md` |
| Compiling and running tests | `commands/build-and-compilation.md` |
| `job wait`, waiting across a domain reload | `commands/wait.md` |
| `job batch` | `commands/batch.md` |
| `console get` / `console status`, Runtime commands, simulated input | `commands/runtime.md` |
| Screen capture | `commands/capture.md` |
| Writing a command for the project | `creating-commands.md` |
| Changing code in a running game (`[MethodReload]`) | `method-reload.md` |
| Play Mode scenarios, virtual players, clones | `commands/multiplayer-play-mode.md` |
| Multiplayer roles | `commands/multiplayer-roles.md` |
| Dev Player and Runtime server setup | `runtime-setup.md` |
