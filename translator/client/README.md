# Translator: client part

The part of the Translator that runs in the Volt client. It shows the translations in the room, and gives each player a settings tab to pick a language.

Version 1.0.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What the player sees

- **Chat.** A line in another language changes to the language of the player, in the same bubble. Whispers and the chat history change too. To see the original text, the player holds the mouse over the line. On a phone, the chat history shows the original text under the translation.
- **Texts of the hotel.** Windows, buttons and menus show in the language of the player. This works only when the server part offers it, and only for a player whose language is not the language of the hotel.
- **The first time.** The client looks for the first language of the browser that the hotel offers. When that is not the language of the hotel, the client picks it and shows one notification about it. It does this once on each device, and never when the player picked a language before.

A translation arrives a moment after the text. Until then, the player sees the original text. When the translation of a chat line does not come within about 7 seconds, the line stays as it is.

## What you need

- Volt v1.18.0 or later. It has plugin API 1.11. An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of the Translator in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`. `ui-config.json` is in its `configuration` folder.

1. Download the client part and unpack it into the `plugins` folder of the client.

   Linux, in a terminal on the server:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/translator-client-1.0.0.zip
   sudo unzip -o translator-client-1.0.0.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   Windows, in PowerShell as Administrator:

   ```powershell
   cd $env:TEMP
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/translator-client-1.0.0.zip -OutFile translator-client.zip
   Expand-Archive translator-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   The folder name must stay `translator`, because it is the id of the plugin.

2. Add `"translator"` to `plugins.enabled` in `ui-config.json`. The file is `/var/www/hotel/client/configuration/ui-config.json` on Linux and `C:\Hotel\client\configuration\ui-config.json` on Windows:

   ```json
   "plugins.enabled": ["translator"],
   ```

   When the list has other plugins already, add it with a comma: `["buildtool", "translator"]`. When the line is not in the file, add it as the first line after the `{` at the top.

3. Load the hotel page again. As staff, type `:clientplugins` in the chat of any room. The line `Translator` must have the state "running".
4. Click the button with the gear at the top right and choose **Translation**. The list shows the languages of your hotel. Pick a language that is not yours, and let another player say something.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/translator`
   - Windows: `Remove-Item C:\Hotel\client\plugins\translator -Recurse`
2. Download and unpack the new version, as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"translator"` from `plugins.enabled` in `ui-config.json`.
2. Delete the folder, as in Update step 1.

## Settings

The player finds the tab **Translation** in the settings menu:

- **Your language.** The languages that the hotel offers, each with its own name. From 12 languages, the list has a search field.
- **Translate chat.** Turns the translation of chat on or off for this player. It shows only when the hotel translates chat.

The server part keeps both choices, so they count on every device of the player. When the hotel turned translation off, the tab says so.

You choose the languages and the limits in the [server part](../server/README.md).

## Privacy

The client part sends two things, both only to your own emulator:

- the language and the chat choice of the player
- hashes of texts of the hotel. A hash is a short code made from a text. These are texts of windows and buttons, never of the chat.

It sends nothing to Microsoft or to another website. The server part does send texts to Azure: see [Before you turn it on](../README.md#before-you-turn-it-on).

## Limits

- The device keeps the translated texts of the hotel, so the next visit needs no new request. They take at most 200 KB of the 256 KB that Volt gives a plugin. When they are full, the texts that were not used for the longest time go first.
- The client asks for at most 300 texts in one message, and sends at most 2 of these messages in a second.
- The server part tells the client how many texts it can ask for in a minute (`player_texts_per_minute`, by default 3,000). The other texts wait in the client and are asked later.
- When no answer comes, the client asks again after 5 seconds, then 30 seconds later, and a last time 2 minutes after that. After that, the text stays in the language of the hotel until the player loads the page again.
- Volt refuses a translation that is not safe to show, for example one that changes a link. The player then sees the original text.

## Languages

The settings tab has texts in English, Danish, German, Spanish, Finnish, French, Italian, Dutch, Portuguese and Turkish. It uses the language of the player, or the language of the hotel when it has no texts for that language. English is the last choice.

To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The tab takes the colours of the windows of the theme. A theme can set these values in its CSS:

| Value | What it changes |
|---|---|
| `--translator-text` | The names of the languages. |
| `--translator-muted` | The second name of a language and the help text. |
| `--translator-line` | The edge of the list. |
| `--translator-list` | The fill of the list. |
| `--translator-select` | The language under the mouse, and the picked language. |

## Build from source

You need Node.js 22 or later, and version 1.11 of the plugin SDK. When npm does not have that version yet, build it from `packages/plugin-sdk` of the [Volt](https://github.com/plus-emulator/Volt) repository.

```bash
cd source
npm install
npm run build
rm -rf ../dist/translator && cp -r dist ../dist/translator
```

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
