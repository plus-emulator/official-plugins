import { a as e, i, n, o, r, t } from "./glow-Dfpz3bEo.js";
var a = globalThis.__voltSharedModules["volt-plugin-sdk"].Checkbox, 
// src/messages.gen.ts
s = ((e) => Object.freeze({ ...e }))({ lamps: Object.freeze({
	kind: "request",
	name: "lampglow.lamps"
}) }), c = /* @__PURE__ */ ((e, i) => e[i])(globalThis.__voltSharedModules["react/jsx-runtime"], "jsx"), 
// src/index.tsx
l = 250, u = 4, d = (e) => e >= 0x7ffec000 && e <= 0x7ffeffff, f = null, p = {
	activate(p) {
		let m = f = new t(), h = /* @__PURE__ */ new Map(), g = /* @__PURE__ */ new Map(), _ = /* @__PURE__ */ new Map(), v = /* @__PURE__ */ new Set(), y = 0, b = 0, x = null, S = () => {
			x || _.size || !g.size || (x = p.timers.after(l * 4 ** Math.min(b, u), () => void C()));
		}, C = async () => {
			let e = _ = g;
			x = null, g = /* @__PURE__ */ new Map();
			let i = await p.messages.request(s.lamps, {}).catch(() => null);
			if (e === _) {
				if (_ = /* @__PURE__ */ new Map(), i?.room === y) {
					b = 0, m.configure({
						brightness: i.brightness / 100,
						reach: i.reach,
						roomDim: i.roomDim / 100
					});
					for (let e of i.lamps) h.set(e, "lamp");
					for (let e of i.reversedLamps) h.set(e, "reversed");
					for (let [i, n] of e) !h.has(n) && !d(i) && h.set(n, "other");
					T();
				} else b++, g = new Map([...e, ...g]);
				S();
			}
		}, w = (e, i) => {
			let n = h.get(i);
			if (n === "lamp" || n === "reversed") return m.addLamp(e, n === "reversed");
			n || d(e) && v.has(i) || (d(e) && v.add(i), g.set(e, i), S());
		}, T = () => {
			let r = n().getSelectedRoomObjectData(y);
			for (let { id: t, model: a } of n().getRoomObjects(y, i.FLOOR)) (r?.operation !== e.OBJECT_PLACE || r.id !== t) && w(t, a.getValue(o.FURNITURE_TYPE_ID));
		}, E = (e) => {
			x?.cancel(), x = null, g = /* @__PURE__ */ new Map(), _ = /* @__PURE__ */ new Map(), v.clear(), y = e, b = 0, m.clear();
		};
		p.events.on("room.entered", ({ roomId: e }) => {
			e !== y && E(e);
		}), p.events.on("room.left", () => E(0)), p.events.on("furni.removed", ({ id: e, kind: i }) => {
			i === "floor" && (g.delete(e), _.delete(e), m.removeLamp(e));
		}), p.events.on("furni.placed", ({ id: e, kind: i, typeId: n }) => {
			i === "floor" && w(e, n);
		}), m.setEnabled(p.settings.get("light", !0)), y = r().viewerSession?.roomId ?? 0, T(), p.settings.addTab({
			id: "lampglow.settings",
			label: "lampglow.settings",
			component: () => /* @__PURE__ */ c(a, {
				checked: p.settings.use("light", !0),
				label: p.text("lampglow.settings.light"),
				onChange: (e) => {
					p.settings.set("light", e), m.setEnabled(e);
				}
			})
		});
	},
	deactivate() {
		f?.destroy(), f = null;
	}
};
export { p as default };
