# Battle pass: client part

The part of the battle pass that runs in the Volt client. It adds a battle pass button to the toolbar, the battle pass window, a small season bar next to the purse, and notices when a player reaches a tier.

Version 2.0.0. It needs the [server part](../server/README.md) in the emulator: without it, players see no season.

## What you need

- Volt v1.2.0 or later, with Volt Renderer v1.1.0 or later.
- The server part of the battle pass in the emulator.

## Add it to your client

The paths are those of a hotel made with the PlusEMU installer on Linux. On Windows, use `C:\Hotel` in place of `/var/www/hotel`.

1. Copy the folder `dist/battlepass` into the `plugins` folder of the client:

   ```bash
   sudo cp -r dist/battlepass /var/www/hotel/client/plugins/
   ```

   You now have `/var/www/hotel/client/plugins/battlepass/plugin.json`. The folder name must stay `battlepass`, because it is the id of the plugin.

   A hotel without the installer: the `plugins` folder is in the Volt folder of the hotel, next to `index.html`. Make the folder when it is not there.

2. Open `/var/www/hotel/client/configuration/ui-config.json` and add `"battlepass"` to `plugins.enabled`. This is a top-level key:

   ```json
   {
       "plugins.enabled": ["battlepass"]
   }
   ```

   When the list already has other plugins, add `"battlepass"` to it, for example `["clock", "battlepass"]`. Keep all other keys of the file as they are.

3. Players load the hotel page again. The battle pass button is now in the toolbar.

## Check that it works

- In a room, staff type `:clientplugins` in the chat. The plugin status window opens. The line `Battle Pass` must have the state "running".
- Click the battle pass button in the toolbar. The window shows the season, the tiers and both tracks.
- When the window says that there is no season, check the server part: type `plugins list` in the server console of the emulator.

## Update

1. Delete the old folder `client/plugins/battlepass`.
2. Copy the new `dist/battlepass` in its place.
3. Players get the new version when they load the hotel page again.

Delete the old folder first: the file names of the code change with each build, and old files would stay behind.

## Remove

1. Remove `"battlepass"` from `plugins.enabled` in `ui-config.json`.
2. Delete the folder `client/plugins/battlepass`.

## Languages

The plugin has texts in English, German and Dutch (`texts/en.json`, `texts/de.json`, `texts/nl.json`). It picks the language of the hotel, and uses English when it has no texts for that language. To add a language, add a file in `source/public/texts/`, name it in `texts` in `source/plugin.json`, and build again.

## Build from source

You need Node.js 22 or later.

```bash
cd source
npm install
npm run build
```

The build checks the plugin, then writes it to `source/dist/`. Copy that folder to `dist/battlepass` (or straight into the client):

```bash
rm -rf ../dist/battlepass && cp -r dist ../dist/battlepass
```

The plugin SDK comes from npm as `@atom-retros/volt-plugin-sdk`. In `package.json` it has the name `volt-plugin-sdk`, because Volt shares the SDK with plugins under that name.

`source/server-part/messages.json` is a copy of `server/source/messages.json`, which the build of the server part writes. When you change a message in the server part, build the server part, copy that file here, and build the client part again. The build makes the message types in `src/messages.gen.ts` from it.
