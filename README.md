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

