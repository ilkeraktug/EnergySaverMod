# Steam Workshop page

## Updating the Workshop item

1. `./build.sh` (1.7 needs the 1.7 game installed), tests green.
2. `bash Steam/prepare-upload.sh` puts the full mod (1.5, 1.6, 1.7) into the game's Mods folder.
   Test runs leave only one version there, so do this right before uploading.
3. Start RimWorld, Mods, select the local (not Workshop) Energy Saver, press "Upload".
   This updates the files, `About/Preview.png`, the version tags, and resets the description to `About.xml`'s.
4. Add a change note (Change Notes tab).

Only claim on the page what was tested.

Screenshots: `Tests/run-tests.sh demo.screenshots` saves in-game shots to `Tests/Profile/ESTests/shots`.
