# Translator: server part

The part of the Translator that runs in the PlusEMU emulator. It keeps the language of each player, asks Azure for the translation of chat lines, counts the characters and sends each translation to the players who need it. A player gets a translation only for a line that the hotel sent to them. This respects tents, the chat distance of the room, Wired rules and ignore lists.

Version 1.0.0.

## What you need

- PlusEMU with plugin SDK 1.9 or later. An emulator with an older SDK does not load the plugin, and its log says which SDK it needs.
- An Azure account with a Translator resource. The free plan is enough to start.
- The emulator server must reach `https://api.cognitive.microsofttranslator.com` (outgoing HTTPS, port 443), or the address of your own resource. The plugin connects directly and does not use a proxy.
- Access to the server: SSH on Linux, Remote Desktop on Windows.

The client part for Volt is not released yet. Until it is, players see no translations. The plugin can still make calls to Azure: it translates for each player whose client says that it is ready, and a player can change their client to say so. The [limits](#limits-and-cost) protect you, so keep them on.

Not sure where to type a command? See [Where you type things](../README.md#where-you-type-things).

## Install

The steps use the folders that the PlusEMU installer makes. A hotel without the installer: the `plugins` folder is next to `Plus Emulator.dll`. Make the folder when it is not there.

1. Download `translator.dll` into the `plugins` folder of the emulator, and restart the emulator. Players are disconnected for a few seconds.

   Linux, in a terminal on the server:

   ```bash
   sudo curl -fL -o /var/www/hotel/emulator/plugins/translator.dll https://github.com/plus-emulator/official-plugins/raw/main/translator/server/dist/translator.dll
   sudo systemctl restart plusemu
   ```

   Windows, in PowerShell as Administrator:

   ```powershell
   Invoke-WebRequest https://github.com/plus-emulator/official-plugins/raw/main/translator/server/dist/translator.dll -OutFile C:\Hotel\emulator\plugins\translator.dll
   Restart-Service PlusEMU
   ```

2. Type `:plugins list` in the chat of any room, as staff. The line `translator` must show version 1.0.0 and the state `Active`.

The first start adds the settings to the table `server_settings` and makes the tables of the plugin. Nothing goes to Azure until you set a key.

## Connect to Azure

1. Log in to the [Azure portal](https://portal.azure.com), choose **Create a resource**, search for `Translator` and create it.
   - **Region:** `Global`, or a region near your server.
   - **Pricing tier:** `Free F0` to start. An Azure subscription can have one free Translator resource.
2. Open the new resource and go to **Keys and Endpoint**. Copy **KEY 1** and look at **Location/Region**.
3. Save the key. These two ways keep it out of the history of your commands.

   **On a Linux server**, in a terminal. Paste the key when the command asks for it, and press Enter. The terminal does not show the key.

   ```bash
   read -rsp 'Azure key: ' key && echo "UPDATE server_settings SET value = '$key' WHERE \`key\` = 'plugin.translator.azure_key';" | sudo mariadb plus; unset key
   ```

   `plus` is the database name that the installer uses.

   **In HeidiSQL**, for Windows and Linux servers. Open the table `server_settings`, go to the **Data** tab, find the row `plugin.translator.azure_key`, put the key in the column `value` and save the row.

   The key is then in the database and in every backup of it. Other ways leave more copies:

   - SQL that you type in the `mariadb` program stays in `.mariadb_history` or `.mysql_history` in your home folder.
   - A command with the key in it, such as `mariadb -e "..."`, stays in the history of the terminal, for example `.bash_history`.
   - A query that you run in HeidiSQL can stay in its query history.

   If the key is in one of these places, choose **Regenerate Key 1** in the Azure portal and save the new key.

4. When **Location/Region** is not `global`, save it too, for example:

   ```sql
   UPDATE server_settings SET value = 'westeurope' WHERE `key` = 'plugin.translator.azure_region';
   ```

5. Set your languages. `hotel_language` is the language of a player who did not pick one:

   ```sql
   UPDATE server_settings SET value = 'en,nl,de' WHERE `key` = 'plugin.translator.languages';
   UPDATE server_settings SET value = 'nl' WHERE `key` = 'plugin.translator.hotel_language';
   ```

6. Type `:update settings` in the hotel chat. The plugin uses the new values at once, without a restart.
7. Type `:translator`. The first line must say `Chat translation: on`. For other answers, see [What the state means](#what-the-state-means). The plugin finds out whether Azure accepts the key at the first line that it translates.

### The endpoint

Keep the default of `azure_endpoint` unless you need another address:

| Address | Use it when |
|---|---|
| `https://api.cognitive.microsofttranslator.com` | The default. Azure chooses the data centre. |
| `https://api-eur.cognitive.microsofttranslator.com` | Azure must handle the chat lines in Europe. `api-nam` is for the Americas and `api-apc` for Asia Pacific. |
| `https://<name>.cognitiveservices.azure.com/translator/text/v3.0` | Your resource has its own address. Add the path `/translator/text/v3.0` to the address that the portal shows. |

The plugin sends the key only to an `https` address that ends in `.microsofttranslator.com` or `.cognitiveservices.azure.com`. The address must have only plain ASCII characters. The plugin refuses every other address, except an `http` address of the server itself, which is for tests.

## Who may see the state

`:translator` needs the permission key `translator.status`. The emulator adds the key at the start. Give it to a rank with a row in `role_permissions`, then type `:update permissions` in the hotel chat:

```sql
INSERT INTO role_permissions (role_id, permission_key) VALUES (9, 'translator.status');
```

Use the id of your rank from the table `roles`: for example 9 is "Owner" in a new hotel. To take the key away, delete the row and type `:update permissions` again:

```sql
DELETE FROM role_permissions WHERE role_id = 9 AND permission_key = 'translator.status';
```

## Command

| Command | Who | What it does |
|---|---|---|
| `:translator` | ranks with `translator.status` | Whispers the state of chat translation, the mode, whether a key is set, the languages, the characters and calls of this month, and the characters of this day. |

### What the state means

The first line of `:translator` starts with `Chat translation:` and one of these states:

| State | What it means |
|---|---|
| `on` | New lines are translated. |
| `off, because ...` | A setting stops the translation. The line names the setting. |
| `at the limit in monthly_characters` | A line did not fit in the rest of the month. Until the next month, players get only translations that the plugin remembers. |
| `at the limit in daily_characters` | The same for the day. New lines are translated again after midnight, UTC time. |
| `paused until ...` | Azure refused a call or did not answer well. See [When Azure says no](#when-azure-says-no). |

The state does not show the limits of a minute, because they end by themselves.

## Settings

The settings are in the table `server_settings` with the key `plugin.translator.<name>`. After a change, type `:update settings` in the hotel chat.

| Setting | Default | What it does |
|---|---|---|
| `mode` | `Chat` | `Chat` and `Both` translate chat, `Off` and `Ui` do not. `Ui` is for the texts of the client. The plugin does not translate these yet. |
| `azure_key` | empty | The key of your Translator resource. It is plain text in the database. Without a key, nothing is translated. |
| `azure_region` | empty | The region of the resource, such as `westeurope`. Leave it empty for a global resource. |
| `azure_endpoint` | `https://api.cognitive.microsofttranslator.com` | The address of Azure Translator. See [The endpoint](#the-endpoint). |
| `languages` | `en,de,es,fi,fr,it,nl,pt,tr` | The languages that players can pick, as [language codes of Azure](https://learn.microsoft.com/azure/ai-services/translator/language-support) with commas between them. The plugin leaves out a code that is not a language code. Once Azure has sent its list of languages, the plugin also leaves out codes that are not in it. The log names each code that is left out. For a text of 32 characters or more, it shows only the length, because the text can be a key in the wrong setting. When Azure does not send the list, the plugin asks again about once a minute. |
| `hotel_language` | `en` | The language of a player who did not pick one. The plugin offers it also when it is missing in `languages`. |
| `monthly_characters` | 1900000 | The most characters that go to Azure in a month. 0 means no limit. |
| `daily_characters` | 100000 | The most characters that go to Azure in a day, in UTC time. 0 means no limit. |
| `characters_per_minute` | 30000 | The most characters that go to Azure in 60 seconds. 0 means no limit. |
| `player_characters_per_minute` | 600 | The most characters of the lines of one player that go to Azure in 60 seconds. A line counts once here, also when it is translated to many languages. 0 means no limit. |
| `translate_whispers` | `true` | `false` keeps whispers out of Azure. |
| `timeout_ms` | 1500 | How long a translation may take, in milliseconds: 300 to 5000. A later answer is dropped, because the chat has moved on. |
| `cache_lines` | 20000 | How many translations the plugin remembers, 0 to 200000. One line in two languages counts as two. A high number needs more memory. |
| `cache_minutes` | 720 | How long the plugin remembers a translation, in minutes. Older ones leave the memory within a minute. |

## Limits and cost

Azure counts the characters of each line once for each language that it is translated to. "Hello" for players who read German and Italian is 10 characters. The plugin counts the same way.

Two limits stay just below the limits of the free plan (F0):

| Limit of the free plan | Setting | Default |
|---|---|---|
| 2,000,000 characters a month | `monthly_characters` | 1,900,000 |
| about 33,300 characters a minute | `characters_per_minute` | 30,000 |

When a line does not fit in the rest of the day or the month, that limit is reached. From then on no new line is translated, also not a shorter one, until the next day or month or until you change the limit. Lines that the plugin remembers are still translated, and they cost nothing. A new month starts at 0, in UTC time. With a paid plan, set `monthly_characters` to the amount that you want to pay for, and raise `daily_characters` too. 0 means that the limit is off. Check the current limits and prices on the [Azure page about Translator limits](https://learn.microsoft.com/azure/ai-services/translator/service-limits).

### How much chat this is

These numbers are for lines of 30 characters that are translated to one language. With two languages, the characters last half as long.

| Characters | Chat lines |
|---|---|
| 2,000,000, the free plan for a month | about 66,000 a month, or 2,200 a day |
| 100,000, the default for a day | about 3,300 a day |

### How the limits stop misuse

A few players can say long lines on purpose to use up your characters. Two limits are there for that:

- `player_characters_per_minute` is for one player. With the default of 600, a player gets 3 lines of 200 characters translated in a minute, or 20 lines of 30.
- `daily_characters` is for a group. It takes 34 players to say 100 translated lines of 200 characters a minute. That is 20,000 characters a minute for one other language. Without this limit, the 1,900,000 characters of the month are gone after 95 minutes. With it, the group uses up the 100,000 characters of the day after 5 minutes. Then the whole hotel gets no new translations until the next day, but the rest of the month stays.

When every day reaches its limit, the characters of the month last 19 days.

### What counts

- A call counts when it goes to Azure. When Azure says how many characters it counted, the plugin takes that number over, up to two times its own number.
- A call does not count when Azure refuses it (400, 401, 403, 404 or 429) or when the plugin cannot connect to Azure.
- A call without an answer in time, a lost connection and an error of Azure (500 and higher) do count, because Azure may have translated the line.

These lines never go to Azure:

- a line that only players with the language of the speaker hear
- a line for which every player who hears it and needs a translation is idle
- a line with fewer than two letters, such as `?` or a smiley
- a line that starts with `:`, because it looks like a command

## When Azure says no

The plugin does not try the call for a line again. After these answers it stops asking for a while. `:translator` shows the pause and the reason:

| What happened | Pause |
|---|---|
| Azure got too many calls (429) | as long as Azure says, between 1 second and 1 hour, or 60 seconds when Azure does not say |
| The free plan is used up, or the resource is blocked (403) | 1 hour |
| Azure did not accept the key (401) | 10 minutes, with one warning in the log |
| Five failures in a row, such as no answer in time | 30 seconds |

A change of the key, the region or the endpoint ends the pause.

## When a translation is not sent

Azure can translate a line that a player then does not get. These are the reasons:

- The player left the room, became idle, turned translations off or picked another language before the answer came.
- The translation has a word that the hotel bans players for.
- The word filter cannot check the translation. The log then has a warning, at most one a minute.
- The hotel cannot send the message to the client of a player. The log then has a warning, at most one a minute. The other players still get the translation.

The characters of the line count, because Azure translated it.

## Where the data is

| Table | What it has |
|---|---|
| `plg_translator_choice` | One row for each player who picked a language: the language, and whether the player wants translations of chat. |
| `plg_translator_usage` | One row for each month: the characters and the calls. The plugin saves it once a minute and when it stops. |
| `plg_translator_usage_day` | One row for each day: the characters. The plugin saves it at the same times. |

The plugin remembers chat lines and their translations in memory, for as long as `cache_minutes` says. It never writes them to disk, and they are gone after a restart.

## Update

1. Download the new `translator.dll` over the old one, and restart the emulator, as in [Install](#install) step 1.
2. Check with `:plugins list` in the hotel chat that the new version is `Active`.

## Remove

1. Delete the plugin:
   - Linux: `sudo rm /var/www/hotel/emulator/plugins/translator.dll`
   - Windows: `Remove-Item C:\Hotel\emulator\plugins\translator.dll`
2. Restart the emulator: `sudo systemctl restart plusemu` on Linux, `Restart-Service PlusEMU` on Windows.
3. Delete the key from the database, because it stays there:

   ```sql
   DELETE FROM server_settings WHERE `key` = 'plugin.translator.azure_key';
   ```

The tables `plg_translator_*` stay in the database. Delete them when you do not use the plugin any more.

## Messages between the parts

| Name | Direction | Content |
|---|---|---|
| `translator.state` | server to client | The mode, the languages that the player can pick, the language of the player, and whether the player wants translations of chat. |
| `translator.pick` | client to server | The language that the player picked, and whether the player wants translations of chat. A language that is not offered changes nothing. |
| `translator.line` | server to client | The player who said the line, the room, the line as the room saw it, the translation as plain text, and the language that Azure detected. |

No message to a client has the Azure key.

## Build and test from source

You need the .NET SDK 11.0.100 or a later patch. From the root of this repository:

```bash
dotnet test translator/server/tests
dotnet build translator/server/source -c Release
cp translator/server/source/bin/Release/net11.0/translator.dll translator/server/dist/
```

The build uses the plugin SDK and test packages in `packages/` of this repository (see `nuget.config`). The tests run the plugin in the fake hotel of `Plus.Plugin.Testing`, with a fake Azure on a local port. The DLL has `plugin.json` inside it, so you copy only the one file. The build also writes `source/messages.json`.
