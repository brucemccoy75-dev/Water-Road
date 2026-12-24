# The car crash's set and sound

The mock-up Bruce approved on 12-24, and the scripts that turn it into the game's files.

- `scene.js`: the mock-up, a three.js scene (`T` = timing, `keys` = where the eyes look). The game took its set, light and
  numbers from here. The mirror glance was shortened afterwards, in the game only.
- `conv.py`: Blender's Python (`pip install bpy`), makes `a/*.glb` for the mock-up from the game's own models:
  `python conv.py n` for the trees, `python conv.py h ...` for the people (only the mock-up needs those).
- `export.mjs`: writes the set. `npm i three@0.180 playwright-core` in a work folder that also holds `a/nature.glb`, then
  `node export.mjs <work folder> ../../Assets/WaterRoad/Resources/Intro/CrashSet.bytes`.
- `snd.py`: makes the sound (numpy, scipy): `python snd.py crash.wav`, then
  `ffmpeg -i crash.wav -af volume=0.88 -c:a libvorbis -q:a 6 ../../Assets/WaterRoad/Resources/Intro/CrashSound.ogg`.
