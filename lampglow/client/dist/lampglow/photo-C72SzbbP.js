import { i, n, o, t } from "./glow-Dfpz3bEo.js";
// src/photo.ts
var e = ({ roomId: e, data: a }) => {
	if (a.room !== e) return;
	let r = new t(!1);
	r.configure({
		brightness: a.brightness / 100,
		reach: a.reach,
		roomDim: a.roomDim / 100
	});
	for (let { id: t, model: s } of n().getRoomObjects(e, i.FLOOR)) {
		let i = s.getValue(o.FURNITURE_TYPE_ID), n = a.reversedLamps.includes(i);
		(n || a.lamps.includes(i)) && r.addLamp(t, n);
	}
	return r.draw(), () => r.destroy();
};
export { e as default };
