# Fishing

Players fish in deep water in a room. They cast, wait for a bite, strike in time, and then fight the fish with the mouse, right above their avatar in the room. Each fish they land goes into their fish bucket, where they see what they caught and sell it. Each fish is a real Habbo furni, such as the Salmon, the Catfish or the hanging shark, drawn by the room just like in the catalogue. The Sea Turtle is the plugin's own picture, made from the Habbo pet turtle.

- A player who stands next to deep water gets a "Cast your line" button above the chat bar. Casting gives their avatar the rod effect and turns it to the water.
- The float waits in the water. When a fish bites, the player has a moment to strike, with a click or with Space.
- Then the fight starts in a bubble above the avatar, with no window. The player keeps a beam of light over the fish with the mouse (or the arrow keys). In the beam, the reel fills. Outside the beam, the line strains. When the line strains too long, the fish escapes.
- Every fish has a rarity, a weight and a difficulty. Hard fish swim faster, dash more and need a longer fight. A new kind or a heavier fish than before gets a mark.
- A landed fish jumps up above the avatar with its name, weight, price and a "New species!" or "New record!" mark. A notification links to the fish bucket.
- The room sees it too: a float above the player who waits, a "!" during the fight, the landed fish with its name and weight, or a splash when it escaped.
- The fish bucket opens from the menu of your own avatar in the toolbar. It shows each kind of fish: how many you have, your heaviest one, and the price of one. Fish you never caught show as a dark shape. You sell one kind or all fish at once.
- Each fish has its own price and currency: credits, duckets, diamonds, or any other currency of the hotel, such as seasonal points.
- The hotel owner adds their own fish in a table: name, rarity, weight, price, difficulty, shape, pattern and colours, or an own picture. A fish can live in one kind of water only.

The fishing plugin has two parts. You need both.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Server part | the PlusEMU emulator | 1.1.0 | [server/README.md](server/README.md) |
| Client part | the Volt client | 1.1.0 | [client/README.md](client/README.md) |

What must match is the message version: both parts say `"messages": 2`.

## Screenshots

Next to deep water, the avatar holds the rod and the "Cast your line" button shows above the chat bar:

![A player waits for a bite: the float above the avatar and the waiting button above the chat bar](screenshots/room.png)

The fight above the avatar, the landed fish, and the fish bucket, in the standard look of Volt and in the themes.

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

The plugin comes with 14 example fish. 13 of them are Habbo furni, and the Sea Turtle is the plugin's own picture, made from the Habbo pet turtle. They go from the Sardine (common, credits) to the Great White Shark and the Kraken (legendary, diamonds). Change them or add your own: see [Your own fish](server/README.md#your-own-fish).

## How players fish

1. Walk next to deep water. The "Cast your line" button shows above the chat bar.
2. Press it. The avatar turns to the water and holds the rod, and the float lands in the water. "Reel in" stops fishing.
3. Wait. When the float goes under, the button turns orange and says "Strike!": press it, or press Space, before the bar runs out. Too early or too late, and the fish is gone.
4. The fight starts in a bubble above your avatar. Move the mouse left and right, anywhere over the room: the beam of light follows it. The arrow keys move the beam too. The green bar fills while the fish is in the beam. The red bar fills while it is not. A full green bar lands the fish. A full red bar lets it escape. Escape lets the fish go.
5. The landed fish jumps up above your avatar with its weight and price. "Cast your line" shows again to fish on. The fish bucket is in the menu of your avatar.

A player who walks away from the water puts the rod away. During the fight, a click in the room does not walk the avatar, so the fish stays on the line.

## Themes

The water, the meters, the cards and the buttons take the look of the theme: the standard look of Volt, Liquid glass (light and dark) and Cyberpunk each have their own style. A theme of your own can change it with the `--fishing-*` values that [client/README.md](client/README.md#themes) lists.
