// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => Object.freeze({
	kind: "request",
	name: e
}), n = (e) => Object.freeze({ ...e }), r = globalThis.__voltSharedModules.react, i = (e, t) => e[t], a = /* @__PURE__ */ i(r, "useEffect"), o = /* @__PURE__ */ i(r, "useLayoutEffect"), s = /* @__PURE__ */ i(r, "useRef"), c = 2, l = (e) => {
	if (!e.startsWith(":") || /\s/.test(e)) return null;
	let t = e.slice(1).toLowerCase();
	return t.length >= c ? t : null;
}, u = (e, t) => e.filter((e) => e.name.startsWith(t)), d = (e) => `:${e.name}${e.usage ? " " : ""}`, f = (e) => e.replace(/%([^%\s]+)%/g, "<$1>").trim(), p = (e) => ({
	text: e,
	highlight: "",
	closed: !1
}), m = (e, t, n, r) => {
	let i = r.text === e ? r : p(e), a = t && !i.closed ? l(e) : null, o = a === null ? [] : u(n, a);
	return {
		open: o.length > 0,
		word: a ?? "",
		options: o,
		active: Math.max(0, o.findIndex((e) => e.name === i.highlight))
	};
}, h = globalThis.__voltSharedModules["react/jsx-runtime"], g = (e, t) => e[t], _ = /* @__PURE__ */ g(h, "Fragment"), v = /* @__PURE__ */ g(h, "jsx"), y = /* @__PURE__ */ g(h, "jsxs"), b = "commandlist-options", x = (e) => `commandlist-option-${e}`, S = ({ volt: e, commands: t, state: n, refresh: r, pick: i, highlight: c }) => {
	let { text: l, focused: u } = e.chat.field.use(), d = m(l, u, t.use(), n.use()), h = d.open ? d.options[d.active].name : "", g = l.startsWith(":"), S = s(null);
	a(() => {
		g && r();
	}, [g, r]), a(() => {
		n.get().text !== l && n.set(p(l));
	}, [n, l]), a(() => e.chat.field.setPopup(h ? {
		listId: b,
		activeId: x(h)
	} : null), [e, h]), a(() => () => e.chat.field.setPopup(null), [e]), o(() => {
		let e = S.current, t = h ? document.getElementById(x(h)) : null;
		e && t && (t.offsetTop < e.scrollTop ? e.scrollTop = t.offsetTop : t.offsetTop + t.offsetHeight > e.scrollTop + e.clientHeight && (e.scrollTop = t.offsetTop + t.offsetHeight - e.clientHeight));
	}, [h]);
	let C = d.options.length;
	return /* @__PURE__ */ y(_, { children: [/* @__PURE__ */ v("div", {
		className: "commandlist-hidden",
		role: "status",
		children: d.open ? C === 1 ? e.text("commandlist.count.one") : e.text("commandlist.count", { count: C }) : ""
	}), d.open && /* @__PURE__ */ v("div", {
		ref: S,
		id: b,
		className: "commandlist",
		role: "listbox",
		"aria-label": e.text("commandlist.label"),
		onPointerDown: (e) => e.preventDefault(),
		children: d.options.map((e, t) => /* @__PURE__ */ y("div", {
			id: x(e.name),
			className: "commandlist-option",
			role: "option",
			"aria-selected": t === d.active,
			onMouseMove: () => t !== d.active && c(l, e.name),
			onClick: () => i(e),
			children: [/* @__PURE__ */ y("div", {
				className: "commandlist-line",
				children: [/* @__PURE__ */ y("span", {
					className: "commandlist-name",
					children: [":", e.name]
				}), e.usage && /* @__PURE__ */ v("span", {
					className: "commandlist-usage",
					children: f(e.usage)
				})]
			}), e.description && /* @__PURE__ */ v("div", {
				className: "commandlist-description",
				children: e.description
			})]
		}, e.name))
	})] });
}, C = n({ commands: t("commandlist.commands") }), w = e({ activate(e) {
	let t = e.store([]), n = e.store(p("")), r = !1, i = async () => {
		if (!r) {
			r = !0;
			try {
				t.set((await e.messages.request(C.commands, {})).commands);
			} catch {} finally {
				r = !1;
			}
		}
	}, a = (t) => e.chat.field.setText(d(t)), o = (e, t) => n.set({
		text: e,
		highlight: t,
		closed: !1
	});
	e.chat.field.onKey(({ key: e, shiftKey: r, text: i }) => {
		let s = m(i, !0, t.get(), n.get());
		if (!s.open || e === "Tab" && r) return !1;
		let c = s.options.length, l = s.options[s.active];
		switch (e) {
			case "ArrowDown": return o(i, s.options[(s.active + 1) % c].name), !0;
			case "ArrowUp": return o(i, s.options[(s.active + c - 1) % c].name), !0;
			case "Tab": return a(l), !0;
			case "Enter": return l.name !== s.word && (a(l), !0);
			case "Escape": return n.set({
				...n.get(),
				text: i,
				closed: !0
			}), !0;
		}
		return !1;
	}), e.screen.add({
		id: "commandlist.list",
		place: "chat-field",
		component: () => /* @__PURE__ */ v(S, {
			volt: e,
			commands: t,
			state: n,
			refresh: i,
			pick: a,
			highlight: o
		})
	});
} });
export { w as default };
