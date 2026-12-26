# Lamp glow: client part

The part of Lamp glow that runs in the Volt client. It draws the light of the lamps on the room.

Version 1.2.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt v1.15.0 or later.
- The [server part](../server/README.md) of Lamp glow in the emulator.

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`. `ui-config.json` is in its `configuration` folder.

1. Download the client part and unpack it into the `plugins` folder of the client.

   Linux, in a terminal on the server:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/lampglow-client-1.2.0.zip
   sudo unzip -o lampglow-client-1.2.0.zip -d /var/www/hotel/client/plugins/
   ```

   Windows, in PowerShell as Administrator:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/lampglow-client-1.2.0.zip -OutFile lampglow-client.zip
   Expand-Archive lampglow-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   The folder name must stay `lampglow`, because it is the id of the plugin.

2. Add `"lampglow"` to `plugins.enabled` in `ui-config.json`. The file is `/var/www/hotel/client/configuration/ui-config.json` on Linux and `C:\Hotel\client\configuration\ui-config.json` on Windows:

   ```json
   "plugins.enabled": ["lampglow"],
   ```

   When the list has other plugins already, add it with a comma: `["buildtool", "lampglow"]`.

3. Load the hotel page again. As staff, type `:clientplugins` in the chat of any room. The line `Lamp Glow` must have the state "running".

4. Restart the camera service, so photos show the light too. It reads `plugins.enabled` only when it starts.

   - Linux: `sudo systemctl restart plusemu-camera`
   - Windows, in PowerShell as Administrator: `Restart-Service PlusEMUCamera`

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
- With no lamp on, the plugin hides the light map and does no work for it.
- The camera service draws the light in photos with the file `src/photo.ts`.
- When the plugin gets an error while it draws, it takes its light off the room. The room goes on without it.

The plugin reads private fields of the Volt renderer: `_sortableSprites`, `_container` and `_planes` (see `src/room.ts` in `source/`), and `_animationData` (see `src/lamp.ts`). Check them after a Volt update.

## Build from source

You need Node.js 22 or later, and version 1.10 of the plugin SDK. When npm does not have that version yet, build it from `packages/plugin-sdk` of the [Volt](https://github.com/plus-emulator/Volt) repository.

```bash
cd source
npm install
npm run build
rm -rf ../dist/lampglow && cp -r dist ../dist/lampglow
```
