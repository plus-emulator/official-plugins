# Array inspector: client part

The part of the array inspector that runs in the Volt client. It adds the **Contents** button to the Variables tab of the Wired tools, next to **Web API explorer**. The button shows for a custom variable, which a variable furni defines. It opens the window **Array contents** for that variable.

Version 1.0.0. It has no server part yet. Volt starts it without one, and the window then says that the hotel sent no contents for the array.

## What you need

- A Volt release with plugin API 1.9 or later. Plugin API 1.9 lets a plugin add buttons to the Variables tab of the Wired tools. An older Volt does not start the plugin and reports it.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../../commandlist/README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/arrayinspector-client-1.0.0.zip
   sudo unzip -o arrayinspector-client-1.0.0.zip -d /var/www/hotel/client/plugins/
   ```

   You now have `/var/www/hotel/client/plugins/arrayinspector/plugin.json`. The folder name must stay `arrayinspector`, because it is the id of the plugin.

2. Open the client settings and make the change in [Turn the plugin on](#turn-the-plugin-on):

   ```bash
   sudo nano /var/www/hotel/client/configuration/ui-config.json
   ```

### Windows

1. Download the client part and unpack it into the `plugins` folder of the client, in PowerShell as Administrator:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/arrayinspector-client-1.0.0.zip -OutFile arrayinspector-client.zip
   Expand-Archive arrayinspector-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

2. Open the client settings and make the change in [Turn the plugin on](#turn-the-plugin-on):

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

### Turn the plugin on

Put `"arrayinspector"` in the list `plugins.enabled` of `ui-config.json`, for example:

```json
"plugins.enabled": ["arrayinspector"],
```

When the list has other plugins already, add it with a comma: `["commandlist", "arrayinspector"]`. When the line is not there, add it as the first line after the `{` at the top of the file, with a comma at the end. Keep all other lines as they are.

### Check that it works

1. Load the hotel page again (press `F5`).
2. Go into a room with a variable furni, such as `wf_var_user`, and type `:wired` in the chat bar.
3. Open the Variables tab, pick the type of the variable and pick the variable. The **Contents** button shows next to **Web API explorer**.
4. Click **Contents**. The window **Array contents** opens.

## Update and remove

To update, delete the folder `plugins/arrayinspector` of the client and unpack the new zip as in [Install](#install) step 1. To remove, take `"arrayinspector"` out of `plugins.enabled` and delete the folder.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The window takes the colours of the theme. A theme can set these values in its CSS:

| Value | Default | What it changes |
|---|---|---|
| `--arrayinspector-line` | the text colour at 18 percent | The lines of the table and of the empty box. |
| `--arrayinspector-muted` | the text colour at 64 percent | The text of the empty box. |
| `--arrayinspector-link` | `--habbo-blue` | A value that the player can change. |
| `--arrayinspector-select` | `--habbo-select` | The edge of the value that the player picked. |

## Messages for the server part

The client part sends two questions on the plugin channel. The server part must answer both. The names and the types are in `source/src/messages.ts`. When the server part exists, its build writes `messages.json`; copy it to `source/server-part/messages.json`, add `serverPart: './server-part/messages.json'` to `vite.config.mjs`, and replace `messages.ts` with the `messages.gen.ts` that the build writes.

`arrayinspector.page` asks for one page of an array. The answer is an `ArrayPage`.

| Field | Type | Meaning |
|---|---|---|
| `holder` | `Furni`, `User`, `Global` or `Context` | Who holds the variable. |
| `variable` | int | The id of the variable furni. |
| `owner` | int | The furni id or the user id that holds the value. 0 for `Global` and `Context`. |
| `page` | int | The page, from 1. The server part decides the page size. |

`ArrayPage` has `found` (false when the variable is no array or the owner has no value), `writable`, `fields` (each with `id` and `name`, in order), `length` (number of indexes), `filled` (indexes with a value), `page`, `pages` and `entries`. Each entry has `index`, `filled` and `values`: one text for each field, in the order of `fields`.

`arrayinspector.set` changes one value. Its body has `holder`, `variable`, `owner`, `index`, `field` (a field id) and `value` (text). The answer has `result`: `Done`, `NotWritable`, `NotFound` or `BadValue`. After the answer, the window asks for the page again.

The server part checks every request: the player needs the right to use the Wired tools in the room, and it changes a value only when the array is writable.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
rm -rf ../dist/arrayinspector && cp -r dist ../dist/arrayinspector
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.
