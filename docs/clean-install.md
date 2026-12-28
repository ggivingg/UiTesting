# Clean consumer installation

Validated with Unity `6000.6.5f1` on 2026-11-04 using a separate project copied from the clean-consumer fixture and the exact candidate folder copied from `Packages/com.uinity`.

## Reproduce

1. Create a fresh Unity `6000.6.5f1` project.
2. Copy `Packages/com.uinity` to a sibling `CandidatePackage` directory and add this manifest entry:

   ```json
   "com.uinity": "file:../CandidatePackage"
   ```

3. Add the sample's `ui.json`, generate `MainMenu.uxml`/USS and `PauseMenu.uxml`/USS with `tools/uinity_generate.py`, then import the sample's test and reference assets.
4. Run EditMode and PlayMode with the Unity Editor's `-runTests` flags. Do not put `-quit` before `-runTests`; in this editor it can exit without executing tests. Batch test commands and evidence are recorded in `evidence/playtest/20261104-0.2.0-candidate.md`.

## 0.2.0 candidate result

The installed package resolved as `file:../CandidatePackage`, source `local`, version `0.2.0`. Clean-consumer EditMode passed 4/4 and PlayMode passed 14/14. The local package path in the lockfile was intentional for this isolated install check; no repository path is declared by the package itself. See the candidate report for limitations and the pending human review gate.

## 0.3.0 candidate result

The isolated consumer resolved `com.uinity` from `file:../CandidatePackage`, source `local`, version `0.3.0`; EditMode passed 4/4 and PlayMode passed 20/20 on Unity `6000.6.5f1`. This run used the clean-consumer project's existing Unity cache. A no-cache copy imported thousands of assets but stalled at `TrimDiskCacheJob: Current cache size 0mb` before setup or test results, so cold first-import validation remains incomplete. The candidate's package itself declares no repository-relative path. Full commands and logs are in the [0.3.0 candidate report](../evidence/playtest/20261104-0.3.0-candidate.md).
