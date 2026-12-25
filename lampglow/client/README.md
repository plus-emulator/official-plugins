# Lamp glow: client part

The part of Lamp glow that runs in the Volt client. It draws the light of the lamps on the room.

Version 1.0.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt with plugin API 1.5 or later.
- The [server part](../server/README.md) of Lamp glow in the emulator.

## Install

1. Copy the folder `dist/lampglow` into the `plugins` folder of the client:
   - Linux: `sudo cp -r lampglow /var/www/hotel/client/plugins/`
   - Windows: `Copy-Item lampglow C:\Hotel\client\plugins\ -Recurse`

   The folder name must stay `lampglow`, because it is the id of the plugin.

2. Add `"lampglow"` to `plugins.enabled` in `configuration/ui-config.json` of the client:

   ```json
   "plugins.enabled": ["lampglow"],
   ```

   When the list has other plugins already, add it with a comma: `["buildtool", "lampglow"]`.

3. Load the hotel page again. As staff, type `:clientplugins` in the chat of any room. The line `Lamp Glow` must have the state "running".

## Remove

1. Remove `"lampglow"` from `plugins.enabled`.
2. Delete the folder `lampglow` from the `plugins` folder.

## Settings

A player can turn the light off in the settings window, in the tab of Lamp glow. The choice counts for that player only.

## Languages

The plugin has texts in English, German and Dutch.

## How the light works

The plugin draws one picture over the room, the light map. Volt multiplies the room with it. For each pixel, the graphics card works out which point of the room it shows and which way the surface faces, and adds the light of each lamp.

- The plugin measures a thing in the room again only after that thing changed.
- The graphics card draws the light map again only when a value in it changed.
- With no lamp on, the plugin removes the light map from the room.

The plugin reads the private fields `_sortableSprites`, `_container` and `_planes` of the Volt renderer (see `src/room.ts` in `source/`). Check them after a Volt update.

## Build from source

You need Node.js 22 or later, and `volt-plugin-sdk` 1.8.

```bash
cd source
npm install
npm run build
rm -rf ../dist/lampglow && cp -r dist ../dist/lampglow
```
