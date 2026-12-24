# HabboRetros votes: client part

The part of the HabboRetros votes that runs in the Volt client. It shows the vote window, the vote icon in the toolbar, the popup at login and the setup window. It also has the page `return.html`, where HabboRetros sends the player back after a vote.

Version 1.1.0. It needs the [server part](../server/README.md) in the emulator: without it, Volt does not start the client part.

## What you need

- Volt v1.5.0 or later (plugin API 1.6). An older Volt does not start the client part and reports it.
- The [server part](../server/README.md) of the HabboRetros votes in the emulator.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`, and `ui-config.json` is in its `configuration` folder.

### Linux

Type these commands in a terminal on the server.

1. Download the client part and unpack it into the `plugins` folder of the client:

   ```bash
   cd /tmp
   curl -fLO https://github.com/plus-emulator/official-plugins/releases/latest/download/habboretros-client-1.1.0.zip
   sudo unzip -o habboretros-client-1.1.0.zip -d /var/www/hotel/client/plugins/
   ```

   When the server says `unzip: command not found`, install it first with `sudo apt install unzip`.

   You now have `/var/www/hotel/client/plugins/habboretros/plugin.json`. The folder name must stay `habboretros`, because it is the id of the plugin.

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
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/releases/latest/download/habboretros-client-1.1.0.zip -OutFile habboretros-client.zip
   Expand-Archive habboretros-client.zip -DestinationPath C:\Hotel\client\plugins -Force
   ```

   You now have `C:\Hotel\client\plugins\habboretros\plugin.json`. The folder name must stay `habboretros`.

2. Turn the plugin on. Open the client settings in Notepad:

   ```powershell
   notepad C:\Hotel\client\configuration\ui-config.json
   ```

   Make the change in [Turn the plugin on](#turn-the-plugin-on) below, then save with `Ctrl+S` and close Notepad.

### Turn the plugin on

`ui-config.json` is a long list of settings between `{` and `}`. Look for the line with `"plugins.enabled"`:

- **The line is there**, for example `"plugins.enabled": [],` - put `"habboretros"` between the brackets. Keep the rest of the line as it was, also a comma at the end:

  ```json
  "plugins.enabled": ["habboretros"],
  ```

  When the list has other plugins already, add it with a comma: `["commandlist", "habboretros"]`.

- **The line is not there** - add it as the first line after the `{` at the top of the file, with a comma at the end:

  ```json
  {
      "plugins.enabled": ["habboretros"],
      ...the other settings stay as they are...
  ```

Keep all other lines as they are. A missing comma or quote breaks the whole file, so check your change once more before you save.

### Check that it works

1. Load the hotel page again (press `F5`).
2. Enter a room and type `:habboretros setup` with a rank that has the setup key. The setup window opens.
3. The tab "Connection" shows the **Return URL**: the address of `return.html` in this folder, such as `https://your-hotel.com/client/plugins/habboretros/return.html`. Open it in the browser: it must show "Thanks for voting". Paste it on the HabboRetros API page, as in [Connect to HabboRetros](../README.md#connect-to-habboretros).

## The return page

HabboRetros sends the player to `return.html` after the vote, with a one-time token in the address. The page passes the token to the hotel and does nothing else:

- In the vote window, it hands the token only to the hotel window around it.
- In a browser tab of its own, it hands the token only to the hotel tab that opened the vote.
- When that browser tab lost its link to the hotel tab, it uses a `BroadcastChannel` of the browser. The name of the channel has the id of this vote, so only the hotel tab that opened the vote gets the token.
- A test vote starts on HabboRetros, so no hotel tab opened it. When no hotel tab took the token after half a second, the page offers it to an open setup window of the plugin in the same browser.
- When no hotel takes the token within 2 seconds, for example because the hotel was closed or another player logged in, it shows "Thanks for voting. Open the hotel to collect your reward." and a link to the hotel. The hotel pays that vote when the player logs in within 24 hours.

The token stays in the memory of the page. The plugin never saves it in the browser. The browser keeps only the id of the vote, for as long as the tab is open. Version 1.0.1 saved tokens in the browser. The new version deletes them at the next login.

When HabboRetros counted a vote and the hotel could not pay it at login, the vote window shows "Collect reward". It opens the vote page again for a new token of the same vote. When HabboRetros cannot be reached, asks to wait, or the hotel takes too long, "Try again" sends the same token once more.

A vote link is signed for 10 minutes. After that, HabboRetros counts the vote without the player, and it cannot pay. So the vote window gets a fresh link each time it shows the vote page. It leaves the vote page when the window closes, and it loads a fresh link when the page has been open for 8 minutes.

The page removes the token from the address bar at once, and never writes it to the log. It must stay on the same address as the hotel: a token from another address does not count.

When the vote page of HabboRetros does not load in the vote window, set "Open the vote page in" to "A new browser tab" on the tab "Behaviour" of the setup window.

## Update

1. Delete the old folder:
   - Linux: `sudo rm -r /var/www/hotel/client/plugins/habboretros`
   - Windows: `Remove-Item C:\Hotel\client\plugins\habboretros -Recurse`
2. Download and unpack the new `habboretros-client-<version>.zip` from the [releases](https://github.com/plus-emulator/official-plugins/releases), as in [Install](#install) step 1.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind. The Return URL stays the same.

## Remove

1. Remove `"habboretros"` from `plugins.enabled` in `ui-config.json` (see [Turn the plugin on](#turn-the-plugin-on)).
2. Delete the folder, as in Update step 1.
3. Remove the server part too: see the [server README](../server/README.md#remove).

## Settings

The client part has no settings of its own. The server part keeps the settings, and the setup window changes them.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. `return.html` picks the language of the browser. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Themes

The frame, the title and the buttons of the windows come from the theme. The plugin draws the rest itself, in a style for each shipped theme:

- **Standard:** a blue stage with turning light rays, like the Habbo AIR panels, and green streak days.
- **Liquid glass light:** a sunset stage from orange to violet, white glass cards and round shapes.
- **Liquid glass dark:** a night stage with a warm glow, smoked glass and gold accents.
- **Cyberpunk:** a black stage with a thin grid, neon edges, square corners and capitals in the mono font.

A theme of your own can set these values in its CSS:

| Value | What it changes |
|---|---|
| `--habboretros-stage`, `--habboretros-stage-edge` | The background and the edge of the stage at the top. |
| `--habboretros-stage-text`, `--habboretros-stage-shadow` | The text on the stage and its shadow. |
| `--habboretros-rays`, `--habboretros-glow` | The turning light rays and the glow behind each reward picture. |
| `--habboretros-amount`, `--habboretros-amount-fill`, `--habboretros-amount-edge` | The text, the background and the edge of the label under each reward. |
| `--habboretros-bonus`, `--habboretros-bonus-fill`, `--habboretros-bonus-edge` | The colour, the fill and the label edge of streak bonuses. |
| `--habboretros-bonus-bar`, `--habboretros-bonus-bar-edge` | The bar with the streak bonus of today and its edge. |
| `--habboretros-panel`, `--habboretros-panel-edge` | The streak card, the lists of the setup window and their edges. |
| `--habboretros-text`, `--habboretros-muted` | The text and the quiet text. |
| `--habboretros-accent` | The day of today on the streak track. |
| `--habboretros-done`, `--habboretros-done-edge` | The days of the streak that are done. |
| `--habboretros-node`, `--habboretros-node-edge`, `--habboretros-line` | The days still to come and the line between the days. |
| `--habboretros-flame`, `--habboretros-flame-edge` | The best streak mark and its edge. |
| `--habboretros-good`, `--habboretros-bad` | Messages that went well or went wrong in the setup window. |
| `--habboretros-radius`, `--habboretros-round` | The corners of cards, and of labels. |
| `--habboretros-font-strong`, `--habboretros-case` | The font and the case (for example `uppercase`) of titles. |

The animations stop when the player asks the system for less motion.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/habboretros`:

```bash
rm -rf ../dist/habboretros && cp -r dist ../dist/habboretros
```

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.

`tools/make-assets.py` makes the pixel icons in `source/public/img/`: `python3 -I tools/make-assets.py "$PWD"` from `source/`.
