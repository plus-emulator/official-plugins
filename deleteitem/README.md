# Delete item

Players delete furni from their own inventory. A furni in the inventory gets a "Delete" button. For a stack, the player chooses how many to delete, then confirms once more.

- The emulator deletes only furni in the player's own inventory. It never deletes a furni that stands in a room, and nothing while the player trades.
- It deletes all the chosen furni or none of them, and never more than the player has.
- The inventory shows the change at once. The furni stay gone after a reload, because the emulator deletes them from the database.
- One delete takes at most 500 furni.
- Only a player whose rank has the permission key `command.emptyitems` can delete furni. This is the key of the chat command `:emptyitems`. Other players do not see the button.
- The emulator does not delete a Wired chest that still has furni inside. The player empties the chest first.

Delete item has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

Without the plugin, the inventory has no "Delete" button. Players can still delete all their furni with the chat command `:emptyitems`.

## Screenshots

| The "Delete" button | Choose how many |
|---|---|
| ![The Delete button in the inventory](screenshots/inventory-action.png) | ![The delete window](screenshots/window.png) |
| **Confirm** | |
| ![The confirm step](screenshots/confirm.png) | |

## Where you type things

The guides use three places. This is what each one means:

| What you see in the guide | Where you type it |
|---|---|
| A command that starts with `sudo` | **Linux server:** a terminal on the server. From your own PC, log in with SSH, for example `ssh root@203.0.113.7` (use your server's address). |
| A PowerShell command | **Windows server:** PowerShell as Administrator. Open the Start menu, type `PowerShell`, right-click "Windows PowerShell" and choose "Run as administrator". |
| A command that starts with `:`, such as `:plugins list` | **In the hotel:** log in to your hotel as a staff member, enter any room and type it in the chat bar. Other players do not see it. |

A hotel made with the PlusEMU installer runs the emulator as a background service. It has no console window where you can type. To load a new plugin there, you restart the emulator service. The guides show the command.

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Players load the hotel page again. In the inventory, they pick a furni and see "Delete".

## How players use it

1. Open the inventory and pick a furni.
2. Click "Delete". A window shows the furni and how many you have.
3. For a stack, choose how many with `-` and `+`, type a number, or click "Maximum".
4. Click "Delete", then "Delete" again in the confirm step.

A bubble says how many were deleted. When the emulator refuses, for example because the furni is in a room now or you are trading, nothing is deleted and a message says why.

## Themes

The window uses the frame and the buttons of the theme. The box around the furni and the amount field take the colours that the theme sets for its windows. A theme can change them with the `--deleteitem-*` values that [client/README.md](client/README.md#themes) lists.
