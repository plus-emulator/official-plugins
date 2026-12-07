# Fishing

Players fish in deep water in a room. They cast, wait for a bite, strike in time, and then fight the fish with the mouse. Each fish they land goes into their fish bucket, where they see what they caught and sell it.

- A player who stands next to deep water gets a "Cast your line" button above the chat bar. Casting gives their avatar the rod effect.
- The float waits in the water. When a fish bites, the player has a moment to strike, with a click or with Space.
- Then the fight starts. The player keeps a beam of light over the fish with the mouse (or the arrow keys). In the beam, the reel fills. Outside the beam, the line strains. When the line strains too long, the fish escapes.
- Every fish has a rarity, a weight and a difficulty. Hard fish swim faster, dash more and need a longer fight. A new kind or a heavier fish than before gets a mark.
- The room sees it too: a float above the player who waits, a "!" during the fight, the landed fish with its name and weight, or a splash when it escaped.
- The fish bucket opens from the menu of your own avatar in the toolbar. It shows each kind of fish: how many you have, your heaviest one, and the price of one. Fish you never caught show as a dark shape. You sell one kind or all fish at once.
- Each fish has its own price and currency: credits, duckets, diamonds, or any other currency of the hotel, such as seasonal points.
- The hotel owner adds their own fish in a table: name, rarity, weight, price, difficulty, shape, pattern and colours, or an own picture. A fish can live in one kind of water only.

The fishing plugin has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.0.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 1`.

## Screenshots

Next to deep water, the avatar holds the rod and the "Cast your line" button shows above the chat bar:

![A player next to deep water with the rod and the cast button](screenshots/room.png)

The fight, the catch and the fish bucket in the standard look of Volt and in the themes.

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

## Install

1. Install the [server part](server/README.md#install) in the emulator.
2. Install the [client part](client/README.md#install) in the client.
3. Place deep water in a room: the furni "Deep Water Patch" (`bw_water_2`). Other water furni work too, see [Settings](server/README.md#settings).
4. Players load the hotel page again, walk next to the water and press "Cast your line".

The plugin comes with 14 example fish, from the Pebble Minnow (common, credits) to the Crowned Leviathan (legendary, diamonds). Change them or add your own: see [Your own fish](server/README.md#your-own-fish).

## How players fish

1. Walk next to deep water. The "Cast your line" button shows above the chat bar.
2. Press it. The avatar holds the rod, and the float lands in the water. "Reel in" stops fishing.
3. Wait. When the float goes under, the button turns orange and says "Strike!": press it, or press Space, before the bar runs out. Too early or too late, and the fish is gone.
4. The fight window opens. Move the mouse left and right over the water to keep the beam of light over the fish. The ring fills while the fish is in the beam. The line bar fills while it is not. A full ring lands the fish. A full line bar lets it escape.
5. The landed fish shows with its weight and price. "Cast again" fishes on, "Fish bucket" opens the bucket.

A player who walks away from the water puts the rod away. Closing the fight window lets the fish go.

## Themes

The water, the meters, the cards and the buttons take the look of the theme: the standard look of Volt, Liquid glass (light and dark) and Cyberpunk each have their own style. A theme of your own can change it with the `--fishing-*` values that [client/README.md](client/README.md#themes) lists.
