# Cutscene storyboards

Every cutscene is storyboarded and approved by Bruce before anyone opens Unity. Changing a still costs a minute;
changing a finished Timeline scene costs an afternoon.

1. **Write the shots.** Make `scenes/<name>/scene.json` (copy `scenes/raid`): one entry per shot with its seconds,
   camera, what we see, the line, the sound, and `source`: `game` (already happens in the game) or `new` (Bruce
   hasn't agreed to it yet; the page marks it New). Aim for 40 s or less.
2. **Draw them.** `scenes/<name>/stage.py` builds the set and one function per shot from the helpers in `previs.py`,
   with the game's own models: people dressed and posed by aiming bones, the Reborn, the stone and its flare,
   nature pack, ground, water, haze. Then:
   ```
   git lfs pull -I "Assets/WaterRoad/Art/**"
   pip install bpy pillow
   python Tools/storyboard/render.py raid out --quick      # framing check, about 2 minutes for nine shots
   python Tools/storyboard/render.py raid out              # final stills, about 8 minutes; add shot ids to redo only those
   python Tools/storyboard/build_page.py raid out site     # the review page
   ```
   No Unity and no graphics card, so it runs in a cloud thread while Bruce plays.
3. **Get the OK.** Publish `site/` as an artifact and ask. For changes, edit the shot, re-render it, and republish
   the same page. **Nothing is built in Timeline before the yes.** Write the yes, and any changed lines, in the
   scene's `scene.json` (`"approved": "2026-12-22"`).
4. **Build it.** (Main README, "Cutscenes": Water Road > Build Cutscenes makes the assets from `scene.json`.) One Timeline asset per scene, one Cinemachine camera per shot, clip lengths from `scene.json`.
   House rules: client only; HUD hidden under letterbox bars; the player can't be targeted meanwhile; Esc skips to
   the same end state; no lip sync, so give lines to shots where the speaker's mouth isn't the picture.
5. **Check it against the board.** Record it and compare shot for shot before merging.

The `raid` scene is the worked example. Stills and sites are not committed; they live in the project's files
under `storyboards/<name>/`.
