# Friend categories

Players sort their friends into categories of their own, such as "School" or "Work", just like Habbo shows categories in the friend list. In the console, a player sees when a friend is typing to them.

- A player makes, renames and deletes categories, and puts a friend in one, from the friend menu: right-click a friend and choose "Category".
- The friend list shows each category as its own group. Online friends without a category come first, and offline friends are in their own group at the end.
- The categories stay after a logout and on other devices, because the emulator keeps them.
- While a friend types a message to you in the console, a line "Name is typing..." shows above the text field.

Friend categories have two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

Without the plugin, the friend list works as always, with no categories and no typing line.

## Screenshots

| The category window | The friend list with categories |
|---|---|
| ![The category window](screenshots/window.png) | ![The friend list with categories](screenshots/friend-list.png) |
| **Typing in the console** | |
| ![Typing in the console](screenshots/typing.png) | |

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
3. Players load the hotel page again. In the friend list, they right-click a friend and choose "Category".

Each guide has the steps for a Linux server and for a Windows server. Both use the folders that the PlusEMU installer makes: `/var/www/hotel` on Linux and `C:\Hotel` on Windows.

## How players use it

1. Open the friend list and right-click a friend. Choose "Category".
2. Type a name under "New category" and choose "Add". The friend goes into the new category.
3. To move the friend, pick another category in the list "Put Name in". "No category" takes them out.
4. "Rename" and "Delete" change a category. When you delete a category, its friends go back to no category.

The friend list shows the change at once. A player can have up to 20 categories, with names up to 25 characters. The server part has [settings](server/README.md#settings) for both.

## Themes

The window and the typing line take the colours of the windows of the theme, so they fit the standard look of Volt and every theme without a theme file. See [client/README.md](client/README.md#themes).
