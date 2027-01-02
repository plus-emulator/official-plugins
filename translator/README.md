# Translator

Translates room chat while players talk, and the texts of the hotel itself. Each player has a language.

- **Chat:** when somebody says a line in another language, the hotel sends the translation with the original line.
- **Hotel texts:** the interface, the furni names and the catalogue show in the language of the player.

The setting `mode` turns each of the two on or off. A new install translates only chat. The translations come from Azure Translator, a service of Microsoft.

The Translator has two parts, and you need both. You need PlusEMU v1.28.0 or later and Volt v1.18.0 or later.

![The language settings in English and in Danish](screenshots/settings.png)

- Talk, shout and whispers are translated. A whisper is translated only for the player that it is for. You can turn whispers off.
- A player gets a translation only for a line that the hotel sent to them. This respects tents, the chat distance of the room, Wired rules and ignore lists.
- The hotel sends a line to Azure once, also when many players need it. It remembers translations, so a line that comes again needs no new call and arrives at once.
- The chat never waits for Azure. When Azure is slow or does not answer, the chat goes on without the translation.
- The hotel translates each of its own texts once per language and saves the translation. After that, the text costs nothing. See [Hotel texts](server/README.md#hotel-texts).
- Limits for each player, minute, day and month keep the free plan of Azure from running out by surprise. You can change every limit.
- Players who are idle get no translation of chat, so their chat costs nothing.
- The word filter of the hotel checks each translation of chat before a player sees it. For a talk or a shout, the word filter of the room does too.

## Before you turn it on

- **Chat lines go to Microsoft.** When a player hears a line and reads another language than the speaker, the hotel sends the text of the line to Azure for translation, whispers too. It does not send names or player ids. Tell your players, for example in the privacy text of your website. To keep whispers in the hotel, set `translate_whispers` to `false`.
- **Hotel texts go to Microsoft too**, when `mode` is `Ui` or `Both`. Only the text itself goes there. Nothing about the player who reads it goes with it.
- **Players cannot keep their own lines from Azure.** A player can turn translations off, but then they only stop getting them. Their own lines still go to Azure when a player who hears them needs a translation.
- **The Azure key is plain text in the database**, in the table `server_settings`. Everybody who can read that table can use your key. The plugin never shows the key in the log, in the chat or in the client.

## The parts

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:translator` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. |
| SQL, such as `UPDATE ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Make a Translator resource in Azure and give its key to the plugin: see [Connect to Azure](server/README.md#connect-to-azure).
3. Give your rank the permission key for `:translator`: see [Who may see the state](server/README.md#who-may-see-the-state).
4. Install the [client part](client/README.md#install) in the client.
