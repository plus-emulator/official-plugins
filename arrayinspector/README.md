# Array inspector

Shows what a Wired array variable holds. In the Wired tools, a builder picks a custom variable in the Variables tab and clicks **Contents**. A window opens with the indexes of the array and the value of each field, page by page. When the array can be changed, the builder clicks a value, types a new one and saves it.

The array inspector has only a client part for now. PlusEMU has no array variables yet, so the window shows that the hotel sent no contents. The server part comes with array variables in the emulator. It answers the [messages](client/README.md#messages-for-the-server-part) that the client part already sends.

| Part | Runs in | Version | Install guide |
|---|---|---|---|
| Client part | the Volt client | 1.0.0 | [client/README.md](client/README.md) |

## Screenshots

| The Contents button in the Variables tab | The window without array data |
|---|---|
| ![Contents button](screenshots/button.png) | ![Window](screenshots/window.png) |
