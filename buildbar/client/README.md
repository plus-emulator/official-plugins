# Build bar: client part

The part of the build bar that runs in the Volt client. It draws the bar with its slots and profiles, lets the player choose furni from the Builders Club warehouse, and places them with a click.

Version 1.0.1. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt with plugin API 1.10 or later. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of the build bar in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/buildbar-client-1.0.1.zip
   sudo unzip -o buildbar-client-1.0.1.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/buildbar/plugin.json`. The folder name must stay `buildbar`, because it is the id of the plugin.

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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/buildbar-client-1.0.1.zip -OutFile buildbar-client.zip
   Expand-Archive buildbar-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\buildbar\plugin.json`. The folder name must stay `buildbar`, because it is the id of the plugin.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"buildbar"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["buildbar"],
  ```

  When the list has other plugins already, add it with a comma: `["buildtool", "buildbar"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["buildbar"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save. The installer keeps this setting when you update the hotel.

### Check that it works

1. Load the hotel page again (press `F5`). Players get the plugin the next time they load the page.
2. Go to your own room. The bar shows above the chat bar.
3. As staff, type `:clientplugins` in the chat of any room. The plugin status window opens. The line `Build Bar` must have the state "running".

When the bar does not show, click the build bar button in the room tools. When there is no such button, check `ui-config.json` for a typo, and check that the [server part](../server/README.md#check-in-the-hotel) runs.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/buildbar`
   - Windows: `Remove-Item C:\Hotel\client\plugins\buildbar -Recurse`
2. Download and unpack the new `buildbar-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"buildbar"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Settings

The client part has no settings. The server part sets how many profiles a player may have and how long a name may be.

The browser of the player keeps the place of the bar, the set height, and whether the bar is small or hidden.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The bar matches the standard look of Volt, liquid glass (light and dark) and cyberpunk without a theme file. In liquid glass and cyberpunk it reads the `--lg-*` values of the theme. In another theme it has the standard look, until the theme sets these values in its CSS:

| Value | What it changes |
|---|---|
| `--buildbar-surface` | The background of the bar and its panels. |
| `--buildbar-text` | The text on the bar and its panels. |
| `--buildbar-muted` | Slot numbers, hints and quiet marks. |
| `--buildbar-line` | The edges of slots, fields and buttons. |
| `--buildbar-slot` | The inside of a slot and of a field. |
| `--buildbar-hover` | A slot or a button under the pointer. |
| `--buildbar-accent` | The edge of the slot that places furni. |
| `--buildbar-accent-soft` | The inside of the slot that places furni. |
| `--buildbar-lock` | The height button while the height is set. |
| `--buildbar-menu` | The open list of warehouse pages. |
| `--buildbar-corner` | The corner radius of slots, fields and buttons. |
| `--buildbar-corner-large` | The corner radius of the bar and its panels. |
| `--buildbar-shadow` | The edge and the shadow of the bar and its panels. |

## After an update of Volt

The client part uses open access of Volt (`volt-plugin-sdk/volt` and `volt-plugin-sdk/renderer`) to place furni in the room and to read the Builders Club warehouse. Open access can change in an update of Volt, so check the bar after each one.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/buildbar` (or straight into the client):

```bash
rm -rf ../dist/buildbar && cp -r dist ../dist/buildbar
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
