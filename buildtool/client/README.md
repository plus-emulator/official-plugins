# Build tool: client part

The part of the build tool that runs in the Volt client. It adds "Build tool" to the room tools and draws the build tool window. A click on a floor furni while the window is open adds the furni to the selection.

Version 1.1.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt with plugin API 1.4 or later, with Volt Renderer v1.1.0 or later. Plugin API 1.4 adds the green glow on selected furni and the Shift drag. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of the build tool in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/download/buildtool-v1.1.0/buildtool-client-1.1.0.zip
   sudo unzip -o buildtool-client-1.1.0.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/buildtool/plugin.json`. The folder name must stay `buildtool`, because it is the id of the plugin.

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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/download/buildtool-v1.1.0/buildtool-client-1.1.0.zip -OutFile buildtool-client.zip
   Expand-Archive buildtool-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\buildtool\plugin.json`. The folder name must stay `buildtool`, because it is the id of the plugin.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"buildtool"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["buildtool"],
  ```

  When the list has other plugins already, add it with a comma: `["battlepass", "buildtool"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["buildtool"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save. The installer keeps this setting when you update the hotel.

### Check that it works

1. Load the hotel page again (press `F5`). Players get the plugin the next time they load the page.
2. Enter a room and open the room tools. "Build tool" is now in the list. Click it: the build tool window opens.
3. Click a furni in the room. It glows green and the window counts it as selected.
4. As staff, type `:clientplugins` in the chat of any room. The plugin status window opens. The line `Build Tool` must have the state "running".

When "Build tool" is not in the room tools, check `ui-config.json` for a typo, and check that the [server part](../server/README.md#check-in-the-hotel) runs.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/buildtool`
   - Windows: `Remove-Item C:\Hotel\client\plugins\buildtool -Recurse`
2. Download and unpack the new `buildtool-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"buildtool"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The window is built from the buttons, fields and check box of Volt, so each theme draws them in its own style. The plugin CSS only lays them out. A theme can set these values in its CSS:

| Value | Default | What it changes |
|---|---|---|
| `--buildtool-line` | the text colour at 18 percent | The lines between the parts of the window. |
| `--buildtool-muted` | the text colour at 64 percent | The colour of the notes, such as the result of the last action. |
| `--buildtool-gap` | `8px` | The space between the parts of the window. |
| `--buildtool-key` | `30px` | The size of the arrow buttons. |

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/buildtool` (or straight into the client):

```bash
rm -rf ../dist/buildtool && cp -r dist ../dist/buildtool
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
