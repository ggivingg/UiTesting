# uiNity 0.4.0 Gameplay HUD candidate playtest

## Launch

Runnable macOS playtest application:

`/Users/air/Documents/code/groundplay/uinity/evidence/playtest/interactive/20261104-174028/uiNity Playtest.app`

Double-click the app in Finder, or run:

```sh
open -n "/Users/air/Documents/code/groundplay/uinity/evidence/playtest/interactive/20261104-174028/uiNity Playtest.app"
```

Before starting a check, quit any already-running playtest instance with **Quit Game** and wait for its window to close. Avoid running two instances against the same save files.

The player opens at 1280 × 800. For desktop layout review, resize the window to 1920 × 1080. The 0.4.0 package candidate archive is `/private/tmp/uinity-040-package/com.uinity-0.4.0.tgz`; package folder source is `Packages/com.uinity`.

The sample is a UI interaction demonstration. Its moving cube and JSON adapter are reference-only and do not represent SumWhere gameplay. Saves are written under `Application.persistentDataPath/uiNityReference/saves` (macOS default: `~/Library/Application Support/DefaultCompany/main-menu/uiNityReference/saves`).

## Controls

- Menu: use keyboard Tab/Shift+Tab and Enter/Space or pointer hover/click.
- Gameplay: move the cube with WASD/arrow keys. **Space** spends 25 Energy; **R** replenishes 25; **E** interacts with the nearby beacon (collect a relic first).
- Pause/resume: Escape. Escape resumes from Pause.
- Main Menu: New Game resets the cube; Continue loads the newest valid slot; Load Game opens three slots; Settings → Back returns to Main Menu; Quit exits.
- Pause: Resume; Save Game writes an empty slot or asks before overwrite; Load Game restores a slot; Settings → Back returns to Pause; Return to Main Menu resets the cube/session; Quit exits.

## Focused pointer interaction check

Use the mouse for every UI action below. WASD is used only to move the reference cube.

1. Launch the app using the command above and click **New Game**.
2. Move the cube to a recognizable position (for example, hold **W+D** briefly). This is position A.
3. Press Escape, click **Save Game**, then click an empty slot (prefer Slot 1). If all slots are occupied, choose one and confirm the overwrite to establish position A. Expect a success message and occupied-slot metadata; remember this slot for the remaining steps.
4. Click **Back**. Expect to return to Pause. Click **Resume**, move the cube to a visibly different position B, then pause and open **Save Game** again.
5. Click the occupied slot. Expect the overwrite confirmation dialog. Click **Cancel**. Expect the dialog to close and the saved slot to remain occupied.
6. Click **Back**, then from Pause click **Load Game**. Click the same slot. Expect gameplay to resume with the cube at position A, confirming Cancel preserved the old save.
7. Move the cube to another visibly different position C, pause, open **Save Game**, select the occupied slot, and click **Overwrite Save** in the confirmation dialog. Expect a save success message.
8. From gameplay, press Escape, click **Load Game**, then click **Back**. Expect to return to Pause. Check hover and focus styling while pointing at buttons and slots.

Record whether pointer selection, overwrite confirmation, cancellation, overwrite, and both Back buttons worked. If a step fails, note the step and what appeared onscreen.

## Overwrite dialog keyboard focus check

1. Open **Save Game** and point-click an occupied slot to open the confirmation dialog.
2. Press Up, Down, and Tab repeatedly. Expected: focus remains on **Overwrite Save** or **Cancel**; it never reaches the slot list or Back behind the dialog.
3. Choose **Cancel** with Enter/click. Expected: the dialog closes, the existing save is unchanged, and focus returns to the selected slot.
4. Open the occupied slot's dialog again. Navigate to **Overwrite Save** and choose it with Enter/click. Expected: the dialog closes after the overwrite and the Save screen remains active.

Record this keyboard modal-focus result separately from pointer slot selection.

## Manual persistence across application relaunch

Use Slot 3 for this separate check. The app's macOS save location is `~/Library/Application Support/DefaultCompany/main-menu/uiNityReference/saves/slot-3.json`.

1. Launch the app with the command above and click **New Game**.
2. Move the cube to a distinctive off-center position with WASD and remember its location relative to the gameplay area.
3. Press Escape, click **Save Game**, and select **Slot 3**. If Slot 3 already contains a save, confirm **Overwrite Save**. Expect a success message.
4. Click **Back**, then click **Quit Game** in the Pause Menu. Wait for the app window to close and its Dock indicator to disappear.
5. Relaunch the same app using `open -n "/Users/air/Documents/code/groundplay/uinity/evidence/playtest/interactive/20261104-174028/uiNity Playtest.app"`.
6. Click **Load Game**, then click **Slot 3**. Expect gameplay to open and the cube to appear at the distinctive position saved before quitting, rather than its starting position.

Record PASS only if the app was fully quit between save and load and the cube returned to the saved position after relaunch. Note if you had to overwrite an existing Slot 3 save.

## Manual checklist

### Gameplay HUD loop (0.4.0 candidate)

At launch, click **New Game**. The arena markers are labeled by color through their shapes: gold sphere (collectible, upper-left), red ring (hazard, lower-left), green ring (recovery, lower-right), and blue cube (beacon, upper-right). The amber player cube starts near the right side of the arena.

1. Move with WASD/arrows. Approach the gold sphere to see the prompt; touching it increases Relics.
2. Cross the red ring and check Health decreases in visible steps; visit the green ring and check it rises again.
3. Press Space to spend 25 Energy and R to replenish 25. Check the value and bar update immediately.
4. With at least one relic, approach the blue beacon and press E. The Objective text changes to completion; E again clears the objective.
5. Press Escape. Confirm the Pause Menu covers the HUD and movement stops. Resume and verify values remain.
6. Save from Pause, quit the app, relaunch, choose Load Game and the saved slot. Verify health, energy, relic count and objective state are restored.

Record visual and functional outcomes at 1280×800 and 1920×1080 in `evidence/playtest/manual-review.md`. The objective interaction and scene markers require Unity runtime verification; this source guide is not evidence of a successful playtest.

- [ ] Start opens gameplay and the amber cube moves with WASD/arrow keys.
- [ ] Escape pauses; movement stops while the pause menu remains usable.
- [ ] Physical controller navigation (deferred until 1.0).
- [ ] Resume returns to gameplay and movement continues from the same cube position.
- [ ] Pause → Settings → Back returns to Pause with focus on its first action.
- [ ] On Save Game and Load Game, Down moves Slot 1 → Slot 2 → Slot 3 → Back → Slot 1; press Enter on Back to return to the originating menu.
- [ ] Up from Slot 1 leaves focus there; Up from Slot 3 moves to Slot 2.
- [ ] Repeat pause/resume cycles.
- [ ] Return to Main Menu resets the cube position; Start opens gameplay again.
- [ ] Complete the focused pointer interaction check above.
- [ ] Complete the overwrite dialog keyboard focus check above.
- [ ] Complete the manual persistence check above, including a full application quit and relaunch.
- [ ] Confirm Continue loads the latest valid slot and is disabled with no valid save.
- [ ] Confirm overwrite prompt; Cancel preserves the slot; Overwrite replaces it.
- [ ] Use pointer hover/click to save, load, cancel, and confirm; check visible focus/hover states.
- [ ] Verify empty/corrupted slots are explained and cannot be loaded.
- [ ] Quit closes the standalone player.

Record device, input method, resolution, outcome and any focus/layout issue in `evidence/playtest/manual-review.md`, with pointer and relaunch outcomes recorded separately. Physical controller and Steam Deck review are deferred until 1.0 at the user's request; they remain unverified for this 0.4.0 candidate.
