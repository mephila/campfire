after the first launch with the mod, `UserData/MelonPreferences.cfg` (melonloader) or `BepInEx/config/mephila.cozyunlock.cfg` (bepinex) has a toggle for each part and the money amount under `[cozyunlock]`. changes apply next launch.


to undo, delete `cozyunlock.dll` or `cozyunlock-bepinex.dll`. the full game items lock again. unlocked levels and owned cosmetics are saved in your save, so those stay.


troubleshooting: check `MelonLoader/Latest.log` or `BepInEx/LogOutput.log` for lines from `cozyunlock`. it logs how many items it opened, and warns if a game update renamed something.
