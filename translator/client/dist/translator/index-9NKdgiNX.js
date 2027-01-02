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
}, h = {
	Talk: "chat",
	Shout: "shout",
	Whisper: "whisper"
}, g = (e, t) => e.userId === t.sender && e.text === t.text && e.kind === h[t.kind], _ = (e) => {
	let t = m(e), n = m(e), r = !1, i = (t, { translation: n }) => {
		n && e.chat.lines.setText(t.id, n);
	}, a = () => {
		t.clear(), n.clear();
	};
	return e.events.on("room.entered", a), e.events.on("room.left", a), e.events.on("chat.received", (e) => {
		if (!r) return;
		let a = n.take((t) => g(e, t));
		a ? i(e, a) : t.add(e);
	}), {
		setOn: (e) => {
			r = e, e || a();
		},
		translate: (a) => {
			if (!r || a.room !== e.state.room.get()?.roomId) return;
			let o = t.take((e) => g(e, a));
			o ? i(o, a) : n.add(a);
		}
	};
}, 
// src/hash.ts
v = 2 ** 32, y = (e) => {
	let t = 0xcbf29ce4, n = 0x84222325, r = (e) => {
		let r = (n ^ e) >>> 0, i = r * 435;
		t = (t * 435 + Math.floor(i / v) + r * 256) % v, n = i % v;
	};
	for (let t = 0; t < e.length; t++) {
		let n = e.charCodeAt(t);
		r(n & 255), r(n >>> 8);
	}
	return t.toString(16).padStart(8, "0") + n.toString(16).padStart(8, "0");
}, 
// src/messages.gen.ts
b = ((e) => Object.freeze({ ...e }))({
	line: r("translator.line"),
	state: r("translator.state"),
	texts: r("translator.texts"),
	pick: d("translator.pick"),
	textsAsk: d("translator.texts.ask")
}), 
// src/textCache.ts
x = "texts", S = 102400, C = 5e3, w = (e) => Array.isArray(e) && e.length === 2 && e.every((e) => typeof e == "string"), T = (e, t) => `${e} ${t}`, E = (e, t) => JSON.stringify([e, t]).length + 1, ee = (e) => {
	let t = null, n = 0, r = null, i = () => {
		if (t) return t;
		let n = e.storage.get(x, []);
		t = /* @__PURE__ */ new Map();
		for (let [e, t] of Array.isArray(n) ? n.filter(w) : []) o(e, t);
		return t;
	}, a = (e, t) => {
		i().delete(e), n -= E(e, t);
	}, o = (e, t) => {
		let r = i().get(e);
		r !== void 0 && a(e, r), i().set(e, t), n += E(e, t);
	}, s = () => {
		r = null, e.storage.set(x, [...i()]);
	};
	return {
		get: (e, t) => {
			let n = T(e, t), r = i().get(n);
			return r !== void 0 && o(n, r), r;
		},
		put: (t, c, l) => {
			o(T(t, c), l);
			for (let [e, t] of i()) {
				if (n <= S) break;
				a(e, t);
			}
			r ??= e.timers.after(C, s);
		}
	};
}, 
// src/hotelTexts.ts
te = 300, D = 500, O = [
	5e3,
	3e4,
	12e4
], k = 61e3, A = (e, t) => {
	let n = 0, r = 0;
	return {
		limit: (e) => {
			n = e;
		},
		room: (e) => n === 0 ? 1e400 : Math.max((e ? Math.max(Math.floor(n * 2 / 3), 1) : n) - r, 0),
		take: (n) => {
			r += n, e.timers.after(k, () => {
				r -= n, t();
			});
		}
	};
}, j = /^[a-zA-Z\d*]+(?:_[a-zA-Z\d*]+)+ (?:desc|name)$/, M = (e, t, n, r, i) => {
	let a = `${r}>${i}`, o = /* @__PURE__ */ new Map(), s = [[], ...O.map(() => [])], c = /* @__PURE__ */ new Set(), l = !1, u = (t, n) => {
		let r = e.timers.after(t, () => {
			c.delete(r), n();
		});
		c.add(r);
	}, d = () => {
		if (l) return;
		s.forEach((e, t) => {
			s[t] = e.filter((e) => o.has(e));
		});
		let t = s.findIndex((e) => e.length > 0), r = n.room(t > 0);
		if (t < 0 || r === 0) return;
		let i = s[t].splice(0, Math.min(te, r));
		n.take(i.length), e.messages.send(b.textsAsk, { hashes: i }), l = !0, u(D, () => {
			l = !1, d();
		}), t !== O.length && u(O[t], () => {
			s[t + 1].push(...i), d();
		});
	}, f = (t) => {
		t.length && e.hotelTexts.replace(Object.fromEntries(t));
	};
	return {
		hotelLanguage: r,
		language: i,
		askNext: d,
		add: (e, n = !1) => {
			let r = [];
			for (let i of e) {
				if (j.test(i)) continue;
				let e = y(i), c = t.get(a, e);
				c === void 0 ? o.has(e) || (o.set(e, i), s[+!!n].push(e)) : r.push([i, c]);
			}
			f(r);
		},
		answer: ({ hotelLanguage: e, language: n, texts: s }) => {
			if (e !== r || n !== i) return;
			let c = [];
			for (let { hash: e, text: n } of s) {
				let r = o.get(e);
				r !== void 0 && (o.delete(e), n && (t.put(a, e, n), c.push([r, n])));
			}
			f(c);
		},
		stop: () => {
			for (let e of c) e.cancel();
			e.hotelTexts.clear();
			let t = new Set(s[0]), n = [...o];
			return {
				drawn: n.filter(([e]) => t.has(e)).map(([, e]) => e),
				asked: n.filter(([e]) => !t.has(e)).map(([, e]) => e)
			};
		}
	};
}, N = (e) => {
	let t = ee(e), n = A(e, () => r?.askNext()), r = null, i = [], a = [];
	return e.hotelTexts.onMissing((e) => {
		r ? (r.add(e), r.askNext()) : i.push(...e);
	}), {
		setState: ({ mode: o, language: s, hotelLanguage: c, textsPerMinute: l }) => {
			n.limit(l);
			let u = (o === "Ui" || o === "Both") && c !== "" && s !== c ? s : null;
			if (r && (r.language !== u || r.hotelLanguage !== c) && ({drawn: i, asked: a} = r.stop(), r = null), u === null) return;
			if (r) {
				r.askNext();
				return;
			}
			let d = i.reverse(), f = a.reverse();
			i = [], a = [], r = M(e, t, n, c, u), r.add(f, !0), r.add(d), r.askNext();
		},
		answer: (e) => r?.answer(e)
	};
}, 
// src/languages.ts
P = (e, t) => {
	try {
		let n = new Intl.DisplayNames([t], { type: "language" }).of(e) ?? e, [r = ""] = n;
		return r.toLocaleUpperCase(t) + n.slice(r.length);
	} catch {
		return e;
	}
}, F = (e) => {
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
}, ne = (e, t) => {
	for (let n of t) {
		let { language: t, script: r } = F(n), i = e.filter((e) => F(e).language === t);
		if (i.length) return i.find((e) => e.toLowerCase() === n.toLowerCase()) ?? i.find((e) => F(e).script === r) ?? i[0];
	}
	return null;
}, 
// src/read.ts
re = [
	"Off",
	"Chat",
	"Ui",
	"Both"
], I = [
	"Talk",
	"Shout",
	"Whisper"
], L = /^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$/, R = /^[0-9a-f]{16}$/, z = 1e3, B = (e) => typeof e == "object" && e ? e : {}, V = (e) => typeof e == "string" && L.test(e), H = (e) => Number.isSafeInteger(e) && e > 0, U = (e) => typeof e == "string" && e.length <= z, W = (e) => {
	let { mode: t, languages: n, language: r, chat: i, hotelLanguage: a, picked: o, textsPerMinute: s } = B(e);
	if (!re.includes(t) || !Array.isArray(n) || !n.every(V) || typeof i != "boolean") return null;
	let c = (e) => V(e) && n.includes(e) ? e : "";
	return t !== "Off" && !c(r) ? null : {
		mode: t,
		languages: [...new Set(n)],
		language: c(r),
		chat: i,
		hotelLanguage: c(a),
		picked: o !== !1,
		textsPerMinute: H(s) ? s : 0
	};
}, G = (e) => {
	let { sender: t, room: n, kind: r, text: i, translation: a } = B(e);
	return !H(t) || !H(n) || !I.includes(r) || !((e) => U(e) && e.length > 0)(i) || !U(a) ? null : {
		sender: t,
		room: n,
		kind: r,
		text: i,
		translation: a
	};
}, K = (e) => {
	let { hotelLanguage: t, language: n, texts: r } = B(e);
	if (!V(t) || !V(n) || !Array.isArray(r)) return null;
	let i = r.map((e) => {
		let { hash: t, text: n } = B(e);
		return typeof t == "string" && R.test(t) && typeof n == "string" ? {
			hash: t,
			text: n
		} : null;
	});
	return i.every((e) => e !== null) ? {
		hotelLanguage: t,
		language: n,
		texts: i
	} : null;
}, 
// node_modules/volt-plugin-sdk/standins/react-jsx-runtime.js
q = globalThis.__voltSharedModules["react/jsx-runtime"], J = (e, t) => e[t], Y = /* @__PURE__ */ J(q, "jsx"), X = /* @__PURE__ */ J(q, "jsxs"), 
// src/Settings.tsx
ie = 12, ae = () => {
	let e = matchMedia("(pointer: coarse)").matches, t = e ? 40 : 27;
	return {
		row: t,
		most: t * (e ? Math.max(5, Math.floor(window.innerHeight * .5 / t)) : 11)
	};
}, Z = (e) => e.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase(), oe = (e, t) => {
	let n = P(e, e), r = P(e, t);
	return {
		code: e,
		ownName: n,
		name: r === n ? "" : r,
		searchText: Z(`${n} ${r} ${e}`)
	};
}, se = ({ state: e, picking: t, say: n, pick: r }) => {
	let [d, f] = i(""), p = u(null), m = t?.language ?? e?.language ?? "", h = e !== null, g = () => Array.from(p.current?.querySelectorAll(".translator-row input") ?? []);
	if (a(() => {
		g().find((e) => e.checked)?.closest(".translator-row")?.scrollIntoView({ block: "center" });
	}, [h]), !e) return /* @__PURE__ */ Y(l, {});
	let { mode: _, languages: v } = e;
	if (_ === "Off" || !v.length) return /* @__PURE__ */ Y("div", {
		className: "translator translator-off",
		children: n("translator.off")
	});
	let y = v.map((t) => oe(t, e.language)).sort((e, t) => e.ownName.localeCompare(t.ownName)).filter(({ searchText: e }) => e.includes(Z(d.trim()))), b = v.length >= ie, { row: x, most: S } = ae(), C = Math.max(1, y.length) * x;
	return /* @__PURE__ */ X("div", {
		className: "translator",
		children: [/* @__PURE__ */ X("div", {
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
				/* @__PURE__ */ Y("div", {
					id: "translator-heading",
					className: "translator-heading",
					children: n("translator.language")
				}),
				/* @__PURE__ */ Y("div", {
					className: "translator-note",
					children: n(`translator.language.${_.toLowerCase()}`)
				}),
				b && /* @__PURE__ */ Y("label", {
					className: "translator-search",
					"aria-label": n("translator.search"),
					children: /* @__PURE__ */ Y(o, {
						value: d,
						placeholder: n("translator.search"),
						maxLength: 40,
						onChange: f
					})
				}),
				/* @__PURE__ */ Y("div", {
					className: `translator-list ${C > S ? "translator-list--scrolls" : ""}`,
					role: "radiogroup",
					"aria-labelledby": "translator-heading",
					children: /* @__PURE__ */ X(c, {
						height: Math.min(S, C),
						children: [y.map(({ code: e, ownName: t, name: n }) => /* @__PURE__ */ X("label", {
							className: "translator-row",
							style: { height: x },
							children: [
								/* @__PURE__ */ Y("input", {
									type: "radio",
									name: "translator-language",
									value: e,
									checked: e === m,
									onChange: () => r({ language: e })
								}),
								/* @__PURE__ */ Y("div", {
									className: "translator-name",
									lang: e,
									dir: "auto",
									children: t
								}),
								/* @__PURE__ */ Y("div", {
									className: "translator-other-name",
									children: n
								}),
								/* @__PURE__ */ Y("svg", {
									className: "translator-mark",
									viewBox: "0 0 12 12",
									"aria-hidden": "true",
									children: /* @__PURE__ */ Y("path", { d: "M2 6.5 5 9.5 10 3" })
								})
							]
						}, e)), !y.length && /* @__PURE__ */ Y("div", {
							className: "translator-none",
							style: { height: x },
							children: n("translator.search.none")
						})]
					})
				})
			]
		}), _ !== "Ui" && /* @__PURE__ */ X("div", {
			className: "translator-chat",
			children: [
				/* @__PURE__ */ Y(s, {
					checked: t?.chat ?? e.chat,
					label: n("translator.chat"),
					onChange: (e) => r({ chat: e })
				}),
				/* @__PURE__ */ Y("div", {
					className: "translator-note translator-note--mouse",
					children: n("translator.original.mouse")
				}),
				/* @__PURE__ */ Y("div", {
					className: "translator-note translator-note--touch",
					children: n("translator.original.touch")
				})
			]
		})]
	});
}, 
// plugin.json
Q = {
	en: "texts/en.json",
	da: "texts/da.json",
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
ce = (e) => typeof e == "object" && !!e && Object.values(e).every((e) => typeof e == "string"), le = async (e) => {
	try {
		let t = await (await fetch(e)).json();
		return ce(t) ? t : {};
	} catch {
		return {};
	}
}, ue = (e) => {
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
			let i = Object.entries(Q).find(([e]) => e === r.split("-")[0])?.[1], a = i ? await le(e.asset(i)) : {};
			r === n && t.set(a);
		}
	};
}, 
// src/index.tsx
$ = "pickedByItself", de = 3e3, et = { activate(e) {
	let t = e.store(null), n = e.store(null), r = ue(e), i = _(e), o = N(e), s = null, c = "", l = null, u = "", d = !1, f = (r) => {
		let i = n.get() ?? t.get();
		if (!i) return;
		let a = {
			language: i.language,
			chat: i.chat,
			...r
		};
		n.set(a), s?.cancel(), s = e.timers.after(de, () => n.set(null)), e.messages.send(b.pick, a);
	}, p = ({ languages: t, hotelLanguage: n, picked: r }) => {
		if (r || e.storage.get($, !1)) return;
		let i = ne(t, navigator.languages);
		i && i !== n && (e.storage.set($, !0), c = i, f({ language: i }));
	}, m = () => {
		let t = r.say("translator.title");
		d || t === u || (l?.remove(), u = t, l = e.settings.addTab({
			id: "translator.settings",
			label: t,
			component: g
		}));
	}, h = () => (d = !0, () => {
		d = !1, e.timers.after(0, m);
	}), g = () => (a(h, []), /* @__PURE__ */ Y(se, {
		state: t.use(),
		picking: n.use(),
		say: r.use(),
		pick: f
	})), v = ({ language: t, mode: n }) => e.notifications.bubble({ message: r.say("translator.started", {
		language: P(t, t),
		settings: n === "Chat" ? e.text("widget.memenu.settings") : r.say("translator.settings"),
		title: u
	}) });
	e.messages.on(b.state, async (e) => {
		let a = W(e);
		a && (t.set(a), n.set(null), i.setOn(a.chat && (a.mode === "Chat" || a.mode === "Both")), o.setState(a), a.mode !== "Off" && (p(a), await r.setLanguage(a.language === a.hotelLanguage ? "" : a.language), m(), c === a.language && (c = "", v(a))));
	}), e.messages.on(b.line, (e) => {
		let t = G(e);
		t && i.translate(t);
	}), e.messages.on(b.texts, (e) => {
		let t = K(e);
		t && o.answer(t);
	}), m();
} };
export { et as default };
