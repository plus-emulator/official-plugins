# Delete item: client part

The part of Delete item that runs in the Volt client. It adds "Delete" to a furni in the inventory, with a window to choose how many and a confirm step.

Version 1.0.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt with plugin API 1.8 or later. Plugin API 1.8 gives a plugin the ids of all furni in an inventory stack. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of Delete item in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/deleteitem-client-1.0.0.zip
   sudo unzip -o deleteitem-client-1.0.0.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/deleteitem/plugin.json`. The folder name must stay `deleteitem`, because it is the id of the plugin.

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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/deleteitem-client-1.0.0.zip -OutFile deleteitem-client.zip
   Expand-Archive deleteitem-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\deleteitem\plugin.json`. The folder name must stay `deleteitem`, because it is the id of the plugin.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"deleteitem"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["deleteitem"],
  ```

  When the list has other plugins already, add it with a comma: `["buildtool", "deleteitem"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["deleteitem"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save. The installer keeps this setting when you update the hotel.

### Check that it works

1. Load the hotel page again (press `F5`). Players get the plugin the next time they load the page.
2. Open the inventory and pick a furni. The button "Delete" shows under "Sell in Marketplace".
3. As staff, type `:clientplugins` in the chat of any room. The plugin status window opens. The line `Delete Item` must have the state "running".

When no button shows, check `ui-config.json` for a typo, and check that the [server part](../server/README.md#check-in-the-hotel) runs.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/deleteitem`
   - Windows: `Remove-Item C:\Hotel\client\plugins\deleteitem -Recurse`
2. Download and unpack the new `deleteitem-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"deleteitem"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Settings

The client part has no settings. One delete takes at most 500 furni; the window says so when a stack is larger.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The frame, the title, the close button and the buttons of the window come from the theme. The box around the furni and the amount field take the colours that the theme sets for its windows. A theme can set these values in its CSS:

| Value | Default | What it changes |
|---|---|---|
| `--deleteitem-panel` | `--habbo-panel` | The fill of the box around the furni and of the amount field. |
| `--deleteitem-edge` | `--catalog-standard-border` | The edge of the box and of the amount field. |
| `--deleteitem-radius` | the window corner minus 2 pixels | The corner of the box and of the amount field. |

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/deleteitem` (or straight into the client):

```bash
rm -rf ../dist/deleteitem && cp -r dist ../dist/deleteitem
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
