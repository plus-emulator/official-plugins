import { definePluginConfig } from 'volt-plugin-sdk/vite';

// server-part/messages.json is a copy of the messages.json that the build of the server part writes (server/source/messages.json). Copy it again when a message changes.
export default definePluginConfig({ root: import.meta.dirname, serverPart: './server-part/messages.json' });
