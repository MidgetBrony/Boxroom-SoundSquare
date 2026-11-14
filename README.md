# Sound Square

Sound Square adds configurable spatial sound regions to BOXROOM. Place one anywhere—even through furniture or another region—then choose the sound and how it behaves.

## Features

- Supports MP3, WAV, FLAC, and OGG audio.
- Plays on entering the region, leaving it, or both.
- Optional looping while the player remains inside.
- Per-square volume, full-volume radius, maximum distance, and natural or linear falloff.
- Uses BOXROOM's FMOD `bus:/SFX` route and follows the game's SFX volume.
- Visible as a cyan speaker-marked square while construction tools are active and invisible during normal play.
- Saves every square and its settings with the room.
- Overlap never blocks placement.

## Use

1. Choose **Sound Square** from the Mods placeables catalogue and place it.
2. While a construction tool is active, right-click the committed square.
3. Choose an audio file and adjust its trigger, loop, volume, and distance settings.

Imported audio is copied to `UserData/SoundSquare/Audio`. The configuration menu also provides **Open audio cache folder** for quick access.

## Installation

Install **Sound Square** through [BoxMate](https://github.com/MidgetBrony/BoxMate), or place `Boxroom_SoundSquare.dll` in BOXROOM's `Mods` folder.

Requires MelonLoader 0.7.0 or later and ModsPanel 2.7.3 or later.

## License

Sound Square is released under the MIT License.
