# Command list

Shows the chat commands above the chat bar while a player types one. A player who types `:ha` sees `:ha` and `:hal`, each with the words it takes and what it does. The player picks a command with the arrow keys, Tab, Enter or the mouse.

- Each player sees only the commands that their rank may use. It is the same list as the chat command `:commands` shows, so the commands of plugins are in it too.
- The list opens from two letters after the colon. A smiley such as `:D` or `:P` still goes to the room with Enter.
- It works with the keyboard, the mouse, touch screens and screen readers.

The command list has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

## Screenshots

The command list in the standard look of Volt and in the themes. The player typed `:ma`, and the first command is highlighted.

| Standard | Liquid glass light |
|---|---|
| ![Standard](screenshots/standard.png) | ![Liquid glass light](screenshots/glass-light.png) |
| **Liquid glass dark** | **Cyberpunk** |
| ![Liquid glass dark](screenshots/glass-dark.png) | ![Cyberpunk](screenshots/cyberpunk.png) |

## Where you type things

The guides use four places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:plugins list` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |
| SQL, such as `INSERT ...` | **A database tool:** HeidiSQL on your PC, or `mariadb` on the server. The [installer README](https://github.com/plus-emulator/plusemu-installer#retrieve-passwords-and-connect-to-mariadb) shows how to connect. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Players load the hotel page again. In a room, they type `:` and two letters in the chat bar.

Each guide has the steps for a Linux server and for a Windows server. Both use the folders that the PlusEMU installer makes: `/var/www/hotel` on Linux and `C:\Hotel` on Windows.

## How players use it

Type a colon and at least two letters in the chat bar of a room, for example `:ha`. The list above the chat bar shows every command that starts with those letters, sorted by name. The first one is highlighted.

| Key | What it does |
|---|---|
| Up and Down arrows | Move the highlight. After the last command it goes back to the first one. |
| Tab | Puts the highlighted command in the chat bar. A command that takes words gets a space after it, so you type on. Shift+Tab moves the focus away as always. |
| Enter | Puts the highlighted command in the chat bar when it is not what you typed. When you typed the whole command, Enter sends it, as always. |
| Escape | Closes the list. The text stays. The list opens again when you type. |
| Mouse or touch | Point at a command to highlight it. Click or tap it to put it in the chat bar. |

While the list is closed, every key works as before: Enter sends the chat, Shift+Enter shouts, and the arrow keys walk when the chat bar is empty.

Words in `<` and `>` are words you type after the command. For example `:ha <message>` means `:ha Hello everyone`. Words in `[` and `]` may be left out.

## Who sees which command

The emulator decides. A player sees a command when the command needs no permission key, or when their rank has the key of the command, such as `command.ha`. When you give a rank a new key, its players see the new command the next time they start typing a command. See [server/README.md](server/README.md#who-sees-which-command).

## Themes

The list paints itself with the colours that the theme sets for its windows, so it looks right in the standard look of Volt and in the themes Liquid glass (light and dark) and Cyberpunk without a theme file. A theme can change it with the `--commandlist-*` values that [client/README.md](client/README.md#themes) lists.
