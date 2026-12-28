// node_modules/volt-plugin-sdk/standins/react.js
var e = globalThis.__voltSharedModules.react, t = (e, t) => e[t], a = /* @__PURE__ */ t(e, "useEffect"), u = /* @__PURE__ */ t(e, "useRef"), i = /* @__PURE__ */ t(e, "useState"), n = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], o = /* @__PURE__ */ n("Input"), s = /* @__PURE__ */ n("Checkbox"), c = /* @__PURE__ */ n("ScrollArea"), l = /* @__PURE__ */ n("LoadingSpinner"), r = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), d = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), 
// src/chatLines.ts
f = 500, p = 14, m = (e) => {
	let t = [], n = null, r = () => {
		t.length && (n ??= e.timers.after(f, i));
	}, i = () => {
		n = null, t = t.map(({ value: e, ticks: t }) => ({
			value: e,
			ticks: t + 1
		})).filter(({ ticks: e }) => e < p), r();
	};
	return {
		add: (e) => {
			t.push({
				value: e,
				ticks: 0
			}), r();
		},
		take: (e) => {
			let n = t.findIndex(({ value: t }) => e(t));
			return n < 0 ? void 0 : t.splice(n, 1)[0].value;
		},
		clear: () => {
			t = [];
		}
	};
}, h = (e, t) => e.userId === t.sender && e.text === t.text, g = (e) => {
	let t = m(e), n = m(e), r = !1, i = () => {
		t.clear(), n.clear();
	};
	return e.events.on("room.entered", i), e.events.on("room.left", i), e.events.on("chat.received", (i) => {
		if (!r) return;
		let a = n.take((e) => h(i, e));
		a ? e.chat.lines.setText(i.id, a.translation) : t.add(i);
	}), {
		setOn: (e) => {
			r = e, e || i();
		},
		translate: (i) => {
			if (!r || i.room !== e.state.room.get()?.roomId) return;
			let a = t.take((e) => h(e, i));
			a ? e.chat.lines.setText(a.id, i.translation) : n.add(i);
		}
	};
}, 
// src/hash.ts
_ = 2 ** 32, v = (e) => {
	let t = 0xcbf29ce4, n = 0x84222325, r = (e) => {
		let r = (n ^ e) >>> 0, i = r * 435;
		t = (t * 435 + Math.floor(i / _) + r * 256) % _, n = i % _;
	};
	for (let t = 0; t < e.length; t++) {
		let n = e.charCodeAt(t);
		r(n & 255), r(n >>> 8);
	}
	return t.toString(16).padStart(8, "0") + n.toString(16).padStart(8, "0");
}, 
// src/messages.gen.ts
y = ((e) => Object.freeze({ ...e }))({
	line: r("translator.line"),
	state: r("translator.state"),
	texts: r("translator.texts"),
	pick: d("translator.pick"),
	textsAsk: d("translator.texts.ask")
}), 
// src/textCache.ts
b = "texts", x = 102400, S = 5e3, C = (e) => Array.isArray(e) && e.length === 2 && e.every((e) => typeof e == "string"), w = (e, t) => `${e} ${t}`, T = (e, t) => JSON.stringify([e, t]).length + 1, ee = (e) => {
	let t = null, n = 0, r = null, i = () => {
		if (t) return t;
		let n = e.storage.get(b, []);
		t = /* @__PURE__ */ new Map();
		for (let [e, t] of Array.isArray(n) ? n.filter(C) : []) o(e, t);
		return t;
	}, a = (e, t) => {
		i().delete(e), n -= T(e, t);
	}, o = (e, t) => {
		let r = i().get(e);
		r !== void 0 && a(e, r), i().set(e, t), n += T(e, t);
	}, s = () => {
		r = null, e.storage.set(b, [...i()]);
	};
	return {
		get: (e, t) => {
			let n = w(e, t), r = i().get(n);
			return r !== void 0 && o(n, r), r;
		},
		put: (t, c, l) => {
			o(w(t, c), l);
			for (let [e, t] of i()) {
				if (n <= x) break;
				a(e, t);
			}
			r ??= e.timers.after(S, s);
		}
	};
}, 
// src/hotelTexts.ts
E = 300, D = 500, O = [3e4, 12e4], k = (e, t, n) => {
	let r = /* @__PURE__ */ new Map(), i = [[], ...O.map(() => [])], a = /* @__PURE__ */ new Set(), o = !1, s = (t, n) => {
		let r = e.timers.after(t, () => {
			a.delete(r), n();
		});
		a.add(r);
	}, c = () => {
		let t = i.findIndex((e) => e.length > 0);
		if (o || t < 0) return;
		let n = i[t].splice(0, E);
		e.messages.send(y.textsAsk, { hashes: n }), o = !0, s(D, () => {
			o = !1, c();
		}), t !== O.length && s(O[t], () => {
			i[t + 1].push(...n.filter((e) => r.has(e))), c();
		});
	}, l = (t) => {
		t.length && e.hotelTexts.replace(Object.fromEntries(t));
	};
	return {
		language: n,
		add: (e) => {
			let a = [];
			for (let o of e) {
				let e = v(o), s = t.get(n, e);
				s === void 0 ? r.has(e) || (r.set(e, o), i[0].push(e)) : a.push([o, s]);
			}
			l(a), c();
		},
		answer: ({ language: e, texts: i }) => {
			if (e !== n) return;
			let a = [];
			for (let { hash: e, text: o } of i) {
				let i = r.get(e);
				i !== void 0 && (r.delete(e), o && (t.put(n, e, o), a.push([i, o])));
			}
			l(a);
		},
		stop: () => {
			for (let e of a) e.cancel();
			return e.hotelTexts.clear(), [...r.values()];
		}
	};
}, A = (e) => {
	let t = ee(e), n = null, r = [], i = null, a = () => {
		i ??= e.hotelTexts.onMissing((e) => n ? n.add(e) : r.push(...e));
	};
	return a(), {
		setState: ({ mode: o, language: s, hotelLanguage: c }) => {
			let l = (o === "Ui" || o === "Both") && c !== "", u = l && s !== c ? s : null;
			if (n && n.language !== u && (r = n.stop(), n = null), !l) {
				i?.remove(), i = null, r = [];
				return;
			}
			if (a(), u === null || n) return;
			let d = r.reverse();
			r = [], n = k(e, t, u), n.add(d);
		},
		answer: (e) => n?.answer(e)
	};
}, 
// src/languages.ts
j = (e, t) => {
	try {
		let n = new Intl.DisplayNames([t], { type: "language" }).of(e) ?? e, [r = ""] = n;
		return r.toLocaleUpperCase(t) + n.slice(r.length);
	} catch {
		return e;
	}
}, M = (e) => {
	try {
		let { language: t, script: n } = new Intl.Locale(e).maximize();
		return {
			language: t,
			script: n
		};
	} catch {
		return {
			language: e.split("-")[0].toLowerCase(),
			script: void 0
		};
	}
}, N = (e, t) => {
	for (let n of t) {
		let { language: t, script: r } = M(n), i = e.filter((e) => M(e).language === t);
		if (i.length) return i.find((e) => e.toLowerCase() === n.toLowerCase()) ?? i.find((e) => M(e).script === r) ?? i[0];
	}
	return null;
}, 
// src/read.ts
P = [
	"Off",
	"Chat",
	"Ui",
	"Both"
], F = /^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$/, I = /^[0-9a-f]{16}$/, L = 1e3, R = (e) => typeof e == "object" && e ? e : {}, z = (e) => typeof e == "string" && F.test(e), B = (e) => Number.isSafeInteger(e) && e > 0, V = (e) => typeof e == "string" && e.length > 0 && e.length <= L, H = (e) => {
	let { mode: t, languages: n, language: r, chat: i, hotelLanguage: a, picked: o } = R(e);
	if (!P.includes(t) || !Array.isArray(n) || !n.every(z) || typeof i != "boolean") return null;
	let s = (e) => z(e) && n.includes(e) ? e : "";
	return t !== "Off" && !s(r) ? null : {
		mode: t,
		languages: [...new Set(n)],
		language: s(r),
		chat: i,
		hotelLanguage: s(a),
		picked: o !== !1
	};
}, U = (e) => {
	let { sender: t, room: n, text: r, translation: i } = R(e);
	return B(t) && B(n) && V(r) && V(i) ? {
		sender: t,
		room: n,
		text: r,
		translation: i
	} : null;
}, W = (e) => {
	let { language: t, texts: n } = R(e);
	if (!z(t) || !Array.isArray(n)) return null;
	let r = n.map((e) => {
		let { hash: t, text: n } = R(e);
		return typeof t == "string" && I.test(t) && typeof n == "string" ? {
			hash: t,
			text: n
		} : null;
	});
	return r.every((e) => e !== null) ? {
		language: t,
		texts: r
	} : null;
}, 
// node_modules/volt-plugin-sdk/standins/react-jsx-runtime.js
G = globalThis.__voltSharedModules["react/jsx-runtime"], K = (e, t) => e[t], q = /* @__PURE__ */ K(G, "jsx"), J = /* @__PURE__ */ K(G, "jsxs"), 
// src/Settings.tsx
Y = 12, X = (e) => e.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase(), Z = (e, t) => {
	let n = j(e, e), r = j(e, t);
	return {
		code: e,
		ownName: n,
		name: r === n ? "" : r,
		searchText: X(`${n} ${r} ${e}`)
	};
}, Q = ({ state: e, picking: t, say: n, pick: r }) => {
	let [d, f] = i(""), p = u(null), m = t?.language ?? e?.language ?? "", h = e !== null, g = () => Array.from(p.current?.querySelectorAll(".translator-row input") ?? []);
	if (a(() => {
		g().find((e) => e.checked)?.closest(".translator-row")?.scrollIntoView({ block: "center" });
	}, [h]), !e) return /* @__PURE__ */ q(l, {});
	let { mode: _, languages: v } = e;
	if (_ === "Off" || !v.length) return /* @__PURE__ */ q("div", {
		className: "translator translator-off",
		children: n("translator.off")
	});
	let y = v.map((t) => Z(t, e.language)).sort((e, t) => e.ownName.localeCompare(t.ownName)).filter(({ searchText: e }) => e.includes(X(d.trim()))), b = v.length >= Y, { row: x, most: S } = matchMedia("(pointer: coarse)").matches ? {
		row: 40,
		most: Math.max(200, Math.round(window.innerHeight * .5))
	} : {
		row: 27,
		most: 256
	}, C = Math.max(1, y.length) * x;
	return /* @__PURE__ */ J("div", {
		className: "translator",
		children: [/* @__PURE__ */ J("div", {
			ref: p,
			className: "translator-languages",
			onKeyDown: (e) => {
				if (e.defaultPrevented) return;
				let t = g(), n = t.indexOf(e.target), i = {
					ArrowDown: n + 1,
					ArrowUp: n - 1,
					Home: n < 0 ? -1 : 0,
					End: n < 0 ? -1 : t.length - 1
				}[e.key];
				if (e.key === "Enter") {
					let e = t[Math.max(n, 0)];
					e && (n >= 0 || d.trim()) && r({ language: e.value });
				} else if (i === void 0) return;
				else i === -1 && n === 0 ? p.current?.querySelector(".translator-search input")?.focus() : t[i]?.focus();
				e.preventDefault();
			},
			children: [
				/* @__PURE__ */ q("div", {
					id: "translator-heading",
					className: "translator-heading",
					children: n("translator.language")
				}),
				/* @__PURE__ */ q("div", {
					className: "translator-note",
					children: n(`translator.language.${_.toLowerCase()}`)
				}),
				b && /* @__PURE__ */ q("label", {
					className: "translator-search",
					"aria-label": n("translator.search"),
					children: /* @__PURE__ */ q(o, {
						value: d,
						placeholder: n("translator.search"),
						maxLength: 40,
						onChange: f
					})
				}),
				/* @__PURE__ */ q("div", {
					className: `translator-list ${C > S ? "translator-list--scrolls" : ""}`,
					role: "radiogroup",
					"aria-labelledby": "translator-heading",
					children: /* @__PURE__ */ J(c, {
						height: Math.min(S, C),
						children: [y.map(({ code: e, ownName: t, name: n }) => /* @__PURE__ */ J("label", {
							className: "translator-row",
							style: { height: x },
							children: [
								/* @__PURE__ */ q("input", {
									type: "radio",
									name: "translator-language",
									value: e,
									checked: e === m,
									onChange: () => r({ language: e })
								}),
								/* @__PURE__ */ q("div", {
									className: "translator-name",
									lang: e,
									dir: "auto",
									children: t
								}),
								/* @__PURE__ */ q("div", {
									className: "translator-other-name",
									children: n
								}),
								/* @__PURE__ */ q("svg", {
									className: "translator-mark",
									viewBox: "0 0 12 12",
									"aria-hidden": "true",
									children: /* @__PURE__ */ q("path", { d: "M2 6.5 5 9.5 10 3" })
								})
							]
						}, e)), !y.length && /* @__PURE__ */ q("div", {
							className: "translator-none",
							style: { height: x },
							children: n("translator.search.none")
						})]
					})
				})
			]
		}), _ !== "Ui" && /* @__PURE__ */ J("div", {
			className: "translator-chat",
			children: [
				/* @__PURE__ */ q(s, {
					checked: t?.chat ?? e.chat,
					label: n("translator.chat"),
					onChange: (e) => r({ chat: e })
				}),
				/* @__PURE__ */ q("div", {
					className: "translator-note translator-note--mouse",
					children: n("translator.original.mouse")
				}),
				/* @__PURE__ */ q("div", {
					className: "translator-note translator-note--touch",
					children: n("translator.original.touch")
				})
			]
		})]
	});
}, 
// plugin.json
te = {
	en: "texts/en.json",
	de: "texts/de.json",
	es: "texts/es.json",
	fi: "texts/fi.json",
	fr: "texts/fr.json",
	it: "texts/it.json",
	nl: "texts/nl.json",
	pt: "texts/pt.json",
	tr: "texts/tr.json"
}, 
// src/words.ts
ne = (e) => typeof e == "object" && !!e && Object.values(e).every((e) => typeof e == "string"), re = async (e) => {
	try {
		let t = await (await fetch(e)).json();
		return ne(t) ? t : {};
	} catch {
		return {};
	}
}, ie = (e) => {
	let t = e.store({}), n = "", r = (n, r = {}) => {
		let i = t.get()[n];
		return i === void 0 ? e.text(n, r) : i.replace(/%(\w+)%/g, (e, t) => r[t] ?? e);
	};
	return {
		say: r,
		use: () => (t.use(), r),
		setLanguage: async (r) => {
			if (r === n) return;
			n = r;
			let i = Object.entries(te).find(([e]) => e === r.split("-")[0])?.[1], a = i ? await re(e.asset(i)) : {};
			r === n && t.set(a);
		}
	};
}, 
// src/index.tsx
$ = "pickedByItself", ae = 3e3, oe = { activate(e) {
	let t = e.store(null), n = e.store(null), r = ie(e), i = g(e), o = A(e), s = null, c = "", l = null, u = "", d = !1, f = (r) => {
		let i = n.get() ?? t.get();
		if (!i) return;
		let a = {
			language: i.language,
			chat: i.chat,
			...r
		};
		n.set(a), s?.cancel(), s = e.timers.after(ae, () => n.set(null)), e.messages.send(y.pick, a);
	}, p = ({ languages: t, hotelLanguage: n, picked: r }) => {
		if (r || e.storage.get($, !1)) return;
		let i = N(t, navigator.languages);
		i && i !== n && (e.storage.set($, !0), c = i, f({ language: i }));
	}, m = () => {
		let t = r.say("translator.title");
		d || t === u || (l?.remove(), u = t, l = e.settings.addTab({
			id: "translator.settings",
			label: t,
			component: _
		}));
	}, h = () => (d = !0, () => {
		d = !1, e.timers.after(0, m);
	}), _ = () => (a(h, []), /* @__PURE__ */ q(Q, {
		state: t.use(),
		picking: n.use(),
		say: r.use(),
		pick: f
	}));
	e.messages.on(y.state, async (a) => {
		let s = H(a);
		s && (t.set(s), n.set(null), i.setOn(s.chat && (s.mode === "Chat" || s.mode === "Both")), o.setState(s), s.mode !== "Off" && (p(s), await r.setLanguage(s.language === s.hotelLanguage ? "" : s.language), m(), c === s.language && (c = "", ((t) => e.notifications.bubble({ message: r.say("translator.started", {
			language: j(t, t),
			settings: e.text("widget.memenu.settings"),
			title: u
		}) }))(s.language))));
	}), e.messages.on(y.line, (e) => {
		let t = U(e);
		t && i.translate(t);
	}), e.messages.on(y.texts, (e) => {
		let t = W(e);
		t && o.answer(t);
	}), m();
} };
export { oe as default };
