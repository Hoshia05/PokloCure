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
- The project must not be open in the Editor during a run. The batch commands above are headless; ask Stan before launching the interactive Editor or any other GUI app.

## Balance lab
Bots play headless and write balance numbers. Code: `Assets/Tests/PlayMode/BalanceLab/`, category `Lab`.
- The lab run shows as skipped in normal test runs; it only starts when `-labResults` is passed. Its small logic tests run with the other tests.
- Start it with `Tools\BalanceLab\run-lab.ps1 -Plan <inventory|speed|step|known|pilot|bench|full|report|repeat|probe> -Results <folder> -Checkout <project folder>`. It runs one lab job at a time and starts only with no other `Unity.exe` process and 8 GB free, and stops under 4 GB. The limit of 3 counts `Unity.exe` (main program and import workers); Unity's small service programs are not counted but are kept at lower priority and logged. The lab code must be committed. `report` stops if a plan is incomplete or made by another commit.
- The launcher's PC rules are checked by `Tools\BalanceLab\lab-guard.tests.ps1`.
- A file named `STOP` in the results folder stops the run between runs; starting again skips finished runs made with the same commit and settings.
- Numbers come from a development-only event in `EnemyScript.TakeDamage`. The lab changes item values only in memory, never in assets.

## Obsidian vault
Stan keeps project context in an Obsidian vault.
- Rules for all agents: C:\Users\arkht\Documents\Kidian\AGENTS.md
- This project's notes: C:\Users\arkht\Documents\Kidian\Projects\PokloCure\PokloCure Overview.md
- Follow the session-start and session-end rules in the vault's `AGENTS.md`, including its exception for delegated agents.
- If that path doesn't exist (a cloud session without Stan's PC), skip this unless Stan asks you to use the vault. Then clone https://github.com/Hoshia05/Kidian and follow its `AGENTS.md`.
