# Command list: client part

The part of the command list that runs in the Volt client. While a player types a command in the chat bar of a room, it shows the matching commands above the chat bar and lets the player pick one with the keyboard, the mouse or touch.

Version 1.0.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt v1.5.0 or later (plugin API 1.6), with Volt Renderer v1.2.1 or later. Plugin API 1.6 lets a plugin read the chat bar and draw above it. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of the command list in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/commandlist-client-1.0.0.zip
   sudo unzip -o commandlist-client-1.0.0.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/commandlist/plugin.json`. The folder name must stay `commandlist`, because it is the id of the plugin.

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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/commandlist-client-1.0.0.zip -OutFile commandlist-client.zip
   Expand-Archive commandlist-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\commandlist\plugin.json`. The folder name must stay `commandlist`, because it is the id of the plugin.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"commandlist"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["commandlist"],
  ```

  When the list has other plugins already, add it with a comma: `["buildtool", "commandlist"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["commandlist"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save. The installer keeps this setting when you update the hotel.

### Check that it works

1. Load the hotel page again (press `F5`). Players get the plugin the next time they load the page.
2. Enter a room and type `:ab` in the chat bar. The list of commands opens above the chat bar, with `:about`.
3. Press Escape, then delete the text.
4. As staff, type `:clientplugins` in the chat of any room. The plugin status window opens. The line `Command List` must have the state "running".

When no list opens, check `ui-config.json` for a typo, and check that the [server part](../server/README.md#check-in-the-hotel) runs.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/commandlist`
   - Windows: `Remove-Item C:\Hotel\client\plugins\commandlist -Recurse`
2. Download and unpack the new `commandlist-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"commandlist"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Settings

The client part has no settings. The server part decides which commands a player sees.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`): the name of the list and the number of commands that a screen reader reads out. It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

The names, words and descriptions of the commands come from the emulator as they are.

## Themes

The list takes the colours of the windows of the theme: the window fill, its edge, its text, its corner and the colour of a selection. So the standard look of Volt and the themes Liquid glass (light and dark) and Cyberpunk draw it in their own style, and so does a theme of your own. A theme can set these values in its CSS:

| Value | Default | What it changes |
|---|---|---|
| `--commandlist-surface` | `--volt-card-surface` | The fill of the list. |
| `--commandlist-edge` | `--volt-card-border` | The edge of the list. |
| `--commandlist-text` | `--volt-card-text` | The names of the commands. |
| `--commandlist-muted` | the text colour at 74 percent | The words and the descriptions. |
| `--commandlist-select` | `--habbo-select` | The edge of the highlighted command. |
| `--commandlist-highlight` | the select colour at 24 percent on the fill | The fill of the highlighted command. |
| `--commandlist-radius` | `--volt-card-radius` | The corner of the list. |

The list opens with a short fade, and without it when the player asks the system for less motion.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/commandlist` (or straight into the client):

```bash
rm -rf ../dist/commandlist && cp -r dist ../dist/commandlist
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
