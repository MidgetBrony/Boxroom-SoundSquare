# Sound Square

Sound Square is a BOXROOM placeable that plays a spatial chime when the player
steps into its region.

## Beta 1.0 behaviour

- Appears in the Mods placeables catalogue as **Sound Square**.
- Shows a cyan speaker-marked square while any construction tool is active.
- Becomes visually invisible during normal play, while its sound region remains active.
- Plays once on entry and rearms after the player leaves the square.
- Supports BOXROOM placement scaling, moving, deletion, saving and loading.

The trigger footprint follows the square's placed scale. This beta uses a built-in
spatial chime and does not require an asset bundle.

### Beta 1.0 update 2

Construction visibility now follows BOXROOM's tool change directly and uses an
opaque cyan material so committed squares remain visible after the placement
preview material is removed.

### Beta 1.0 update 3

Right-click a visible Sound Square while a construction tool is active to open
its configuration menu. Each square can select an MP3, loop while the player is
inside, set volume, choose entry and exit playback, and tune full-volume range,
audible distance, and distance falloff. Imported MP3s are copied to
`UserData/SoundSquare/Audio`, while all per-square configuration is stored in
the room save. MP3 playback uses BOXROOM's native FMOD loading and 3D channel
positioning, matching the game's music player path.

### Beta 1.0 update 4

Sound Square playback is routed through BOXROOM's existing `bus:/SFX` bus and
SFX volume mix rather than the music bus.

### Beta 1.0 update 5

The configuration screen now uses ModsPanel's established full modal path rather
than its previously unused compact-window mode. Setting changes, MP3 selection,
FMOD loading, and playback now emit targeted diagnostics to the MelonLoader log.
Placement-preview clones are explicitly excluded so the menu always edits the
committed square and its linked room-save state.

### Beta 1.0 update 6

Audio selection now supports the same four formats as BOXROOM's album library:
MP3, WAV, FLAC, and OGG. Sound Square previews have a zero overlap-blocking mask,
so they can always be placed through furniture or on top of other regions while
retaining their collider for later configuration and deletion.

### Beta 1.0 update 7

The configuration menu now includes **Open audio cache folder**, which creates
`UserData/SoundSquare/Audio` when necessary and opens it directly in Windows
Explorer.

