# Agent instructions

## Build and test
Unity `6000.5.2f1`, no separate build step: a test run compiles the project first. Run headless from PowerShell, with `<checkout>` as the full path of your checkout or worktree.
- EditMode, then PlayMode without the slow full-stage tests (about 1 minute):
  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.5.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath "<checkout>" -runTests -testPlatform EditMode -testResults "<checkout>\Logs\editmode.xml" -logFile "<checkout>\Logs\editmode.log" | Out-Null
  & "C:\Program Files\Unity\Hub\Editor\6000.5.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath "<checkout>" -runTests -testPlatform PlayMode -testCategory "!Slow" -testResults "<checkout>\Logs\playmode.xml" -logFile "<checkout>\Logs\playmode.log" | Out-Null
  ```
- `FullStageTests` is `Category("Slow")` (30-minute timeout). Run it with `-testCategory "Slow"` when stage or wave logic changes.
- `| Out-Null` makes PowerShell wait for Unity to exit. Read the result from the `<test-run ...>` line in the XML and compile errors (`error CS`) from the log. `Logs/` is git-ignored.
- The project must not be open in the Editor during a run. **Ask Stan before launching the Editor** or any other GUI app.

## Obsidian vault
Stan keeps project context in an Obsidian vault.
- Rules for all agents: C:\Users\arkht\Documents\Kidian\AGENTS.md
- This project's notes: C:\Users\arkht\Documents\Kidian\Projects\PokloCure\PokloCure Overview.md
- At session start, read the rules and this project's `PokloCure Overview.md`. At the end (or when Stan says "wrap up"), follow the wrap-up steps in the vault's `AGENTS.md`.
- If that path doesn't exist (a cloud session without Stan's PC), skip this unless Stan asks you to use the vault. Then clone https://github.com/Hoshia05/Kidian and follow its `AGENTS.md`.
