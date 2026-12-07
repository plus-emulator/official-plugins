# Fishing: client part

The part of fishing that runs in the Volt client. It shows the fishing button above the chat bar, the fight in a bubble above the own avatar, what other players in the room do, and the fish bucket in the menu of your own avatar.

Version 1.0.1. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt v1.5.0 or later (plugin API 1.6), with Volt Renderer v1.2.1 or later. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of fishing in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/fishing-client-1.0.1.zip
   sudo unzip -o fishing-client-1.0.1.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/fishing/plugin.json`. The folder name must stay `fishing`, because it is the id of the plugin.

2. Turn the plugin on. Open the client settings in a text editor:

   ```bash
   sudo nano /var/www/hotel/client/configuration/ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below. Save with `Ctrl+O`, then `Enter`, and close with `Ctrl+X`.

### Windows

Type these commands in PowerShell as Administrator on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/fishing-client-1.0.1.zip -OutFile fishing-client.zip
   Expand-Archive fishing-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\fishing\plugin.json`. The folder name must stay `fishing`.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"fishing"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["fishing"],
  ```

  When the list has other plugins already, add it with a comma: `["commandlist", "fishing"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["fishing"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save.

### Check that it works

1. Load the hotel page again (press `F5`).
2. Click your own avatar in the toolbar. The menu has "Fish bucket". It opens the bucket with the fish of the hotel as dark shapes.
3. Enter a room with deep water and walk next to it. "Cast your line" shows above the chat bar.

When the button does not show, check that the server part runs, and that the water is a furni named in the setting [`water_furni`](../server/README.md#settings).

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/fishing`
   - Windows: `Remove-Item C:\Hotel\client\plugins\fishing -Recurse`
2. Download and unpack the new `fishing-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"fishing"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Settings

The client part has no settings. The server part decides the water, the fish, the prices and the timing.

## Sounds

The plugin plays a short sound to cast, for a bite, to strike, for a catch and for an escape. They are in `source/public/sounds/`. The sound setting of the hotel turns them off as well. Replace a file with your own `.wav` of the same name and build again.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

The names of the fish come from the server part as the owner wrote them.

## Themes

The frame, the title and the buttons of the fish bucket window come from the theme. The plugin draws the fight bubble, the landed fish, the fish cards and the buttons above the chat bar itself, in a style for each shipped theme. The fish are Habbo furni that the room draws, and they look the same in every theme:

- **Standard:** dark bubbles like the name tags in the room, day water with sand, and the rarity colours of the hotel.
- **Liquid glass light and dark:** frosted bubbles, soft water, round corners. In the dark it is night water with smoked bubbles.
- **Cyberpunk:** black water with a grid, neon edges, square corners, capitals in the mono font.

A theme of your own can set these values in its CSS:

| Value | What it changes |
|---|---|
| `--fishing-common`, `--fishing-uncommon`, `--fishing-rare`, `--fishing-epic`, `--fishing-legendary` | The colour of each rarity. |
| `--fishing-hud`, `--fishing-hud-edge`, `--fishing-hud-radius`, `--fishing-hud-shadow` | The bubble of the fight and of the landed fish. |
| `--fishing-hud-text`, `--fishing-hud-title`, `--fishing-hud-outline`, `--fishing-hooked` | The text in the bubble, its title, the edge of the title, and the colour of "Hooked!". |
| `--fishing-water`, `--fishing-water-edge`, `--fishing-water-radius` | The water in the fight bubble. |
| `--fishing-wave`, `--fishing-wave-light`, `--fishing-floor`, `--fishing-floor-light` | The pixel waves on top and the sand at the bottom. |
| `--fishing-beam`, `--fishing-beam-edge` | The beam of light while the fish is in it. |
| `--fishing-beam-out`, `--fishing-beam-out-edge` | The beam while the fish is out of it. |
| `--fishing-reel`, `--fishing-strain-color`, `--fishing-groove`, `--fishing-track-edge` | The reel bar, the line strain bar, their empty part and their edge. |
| `--fishing-spark`, `--fishing-new`, `--fishing-record` | The stars around a landed fish, and the "New species!" and "New record!" marks. |
| `--fishing-panel`, `--fishing-panel-edge`, `--fishing-text`, `--fishing-muted` | The fish cards and their text. |
| `--fishing-card-top`, `--fishing-card-bottom` | The water behind each fish on a card. The rarity colour is mixed in. |
| `--fishing-card-radius` | The corners of the cards. |
| `--fishing-font`, `--fishing-text-case` | The font and the case (for example `uppercase`) of titles. |
| `--fishing-prompt`, `--fishing-prompt-edge`, `--fishing-prompt-text`, `--fishing-bite` | The button above the chat bar, and its colour at a bite. |

The animations stop when the player asks the system for less motion.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/fishing`:

```bash
rm -rf ../dist/fishing && cp -r dist ../dist/fishing
```

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.

`tools/make-assets.py` makes the icon and the sounds: `python3 -I tools/make-assets.py "$PWD"` from `source/`.
