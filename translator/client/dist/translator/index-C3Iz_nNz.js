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
b = "texts", x = 102400, S = 5e3, C = (e) => Array.isArray(e) && e.length === 2 && e.every((e) => typeof e == "string"), w = (e, t) => `${e} ${t}`, T = (e, t) => JSON.stringify([e, t]).length + 1, E = (e) => {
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
D = 300, O = 500, k = [3e4, 12e4], A = 61e3, j = (e, t) => {
	let n = 0, r = 0;
	return {
		limit: (e) => {
			n = e;
		},
		room: () => n === 0 ? 1e400 : Math.max(n - r, 0),
		take: (n) => {
			r += n, e.timers.after(A, () => {
				r -= n, t();
			});
		}
	};
}, M = /^[a-zA-Z\d*]+(?:_[a-zA-Z\d*]+)+ (?:desc|name)$/, N = (e, t, n, r, i) => {
	let a = `${r}>${i}`, o = /* @__PURE__ */ new Map(), s = [[], ...k.map(() => [])], c = /* @__PURE__ */ new Set(), l = !1, u = (t, n) => {
		let r = e.timers.after(t, () => {
			c.delete(r), n();
		});
		c.add(r);
	}, d = () => {
		let t = s.findIndex((e) => e.length > 0);
		if (l || t < 0 || n.room() === 0) return;
		let r = s[t].splice(0, Math.min(D, n.room()));
		n.take(r.length), e.messages.send(y.textsAsk, { hashes: r }), l = !0, u(O, () => {
			l = !1, d();
		}), t !== k.length && u(k[t], () => {
			s[t + 1].push(...r.filter((e) => o.has(e))), d();
		});
	}, f = (t) => {
		t.length && e.hotelTexts.replace(Object.fromEntries(t));
	};
	return {
		hotelLanguage: r,
		language: i,
		askNext: d,
		add: (e) => {
			let n = [];
			for (let r of e) {
				if (M.test(r)) continue;
				let e = v(r), i = t.get(a, e);
				i === void 0 ? o.has(e) || (o.set(e, r), s[0].push(e)) : n.push([r, i]);
			}
			f(n), d();
		},
		answer: ({ language: e, texts: n }) => {
			if (e !== i) return;
			let r = [];
			for (let { hash: e, text: i } of n) {
				let n = o.get(e);
				n !== void 0 && (o.delete(e), i && (t.put(a, e, i), r.push([n, i])));
			}
			f(r);
		},
		stop: () => {
			for (let e of c) e.cancel();
			return e.hotelTexts.clear(), [...o.values()];
		}
	};
}, P = (e) => {
	let t = E(e), n = j(e, () => r?.askNext()), r = null, i = [], a = null, o = () => {
		a ??= e.hotelTexts.onMissing((e) => r ? r.add(e) : i.push(...e));
	};
	return o(), {
		setState: ({ mode: s, language: c, hotelLanguage: l, textsPerMinute: u }) => {
			n.limit(u);
			let d = (s === "Ui" || s === "Both") && l !== "", f = d && c !== l ? c : null;
			if (r && (r.language !== f || r.hotelLanguage !== l) && (i = r.stop(), r = null), !d) {
				a?.remove(), a = null, i = [];
				return;
			}
			if (o(), f === null) return;
			if (r) {
				r.askNext();
				return;
			}
			let p = i.reverse();
			i = [], r = N(e, t, n, l, f), r.add(p);
		},
		answer: (e) => r?.answer(e)
	};
}, 
// src/languages.ts
F = (e, t) => {
	try {
		let n = new Intl.DisplayNames([t], { type: "language" }).of(e) ?? e, [r = ""] = n;
		return r.toLocaleUpperCase(t) + n.slice(r.length);
	} catch {
		return e;
	}
}, I = (e) => {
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
}, ee = (e, t) => {
	for (let n of t) {
		let { language: t, script: r } = I(n), i = e.filter((e) => I(e).language === t);
		if (i.length) return i.find((e) => e.toLowerCase() === n.toLowerCase()) ?? i.find((e) => I(e).script === r) ?? i[0];
	}
	return null;
}, 
// src/read.ts
te = [
	"Off",
	"Chat",
	"Ui",
	"Both"
], ne = /^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$/, L = /^[0-9a-f]{16}$/, R = 1e3, z = (e) => typeof e == "object" && e ? e : {}, B = (e) => typeof e == "string" && ne.test(e), V = (e) => Number.isSafeInteger(e) && e > 0, H = (e) => typeof e == "string" && e.length > 0 && e.length <= R, U = (e) => {
	let { mode: t, languages: n, language: r, chat: i, hotelLanguage: a, picked: o, textsPerMinute: s } = z(e);
	if (!te.includes(t) || !Array.isArray(n) || !n.every(B) || typeof i != "boolean") return null;
	let c = (e) => B(e) && n.includes(e) ? e : "";
	return t !== "Off" && !c(r) ? null : {
		mode: t,
		languages: [...new Set(n)],
		language: c(r),
		chat: i,
		hotelLanguage: c(a),
		picked: o !== !1,
		textsPerMinute: V(s) ? s : 0
	};
}, W = (e) => {
	let { sender: t, room: n, text: r, translation: i } = z(e);
	return V(t) && V(n) && H(r) && H(i) ? {
		sender: t,
		room: n,
		text: r,
		translation: i
	} : null;
}, G = (e) => {
	let { language: t, texts: n } = z(e);
	if (!B(t) || !Array.isArray(n)) return null;
	let r = n.map((e) => {
		let { hash: t, text: n } = z(e);
		return typeof t == "string" && L.test(t) && typeof n == "string" ? {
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
K = globalThis.__voltSharedModules["react/jsx-runtime"], q = (e, t) => e[t], J = /* @__PURE__ */ q(K, "jsx"), Y = /* @__PURE__ */ q(K, "jsxs"), 
// src/Settings.tsx
X = 12, re = () => {
	let e = matchMedia("(pointer: coarse)").matches, t = e ? 40 : 27;
	return {
		row: t,
		most: t * (e ? Math.max(5, Math.floor(window.innerHeight * .5 / t)) : 11)
	};
}, Z = (e) => e.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase(), ie = (e, t) => {
	let n = F(e, e), r = F(e, t);
	return {
		code: e,
		ownName: n,
		name: r === n ? "" : r,
		searchText: Z(`${n} ${r} ${e}`)
	};
}, ae = ({ state: e, picking: t, say: n, pick: r }) => {
	let [d, f] = i(""), p = u(null), m = t?.language ?? e?.language ?? "", h = e !== null, g = () => Array.from(p.current?.querySelectorAll(".translator-row input") ?? []);
	if (a(() => {
		g().find((e) => e.checked)?.closest(".translator-row")?.scrollIntoView({ block: "center" });
	}, [h]), !e) return /* @__PURE__ */ J(l, {});
	let { mode: _, languages: v } = e;
	if (_ === "Off" || !v.length) return /* @__PURE__ */ J("div", {
		className: "translator translator-off",
		children: n("translator.off")
	});
	let y = v.map((t) => ie(t, e.language)).sort((e, t) => e.ownName.localeCompare(t.ownName)).filter(({ searchText: e }) => e.includes(Z(d.trim()))), b = v.length >= X, { row: x, most: S } = re(), C = Math.max(1, y.length) * x;
	return /* @__PURE__ */ Y("div", {
		className: "translator",
		children: [/* @__PURE__ */ Y("div", {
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
				/* @__PURE__ */ J("div", {
					id: "translator-heading",
					className: "translator-heading",
					children: n("translator.language")
				}),
				/* @__PURE__ */ J("div", {
					className: "translator-note",
					children: n(`translator.language.${_.toLowerCase()}`)
				}),
				b && /* @__PURE__ */ J("label", {
					className: "translator-search",
					"aria-label": n("translator.search"),
					children: /* @__PURE__ */ J(o, {
						value: d,
						placeholder: n("translator.search"),
						maxLength: 40,
						onChange: f
					})
				}),
				/* @__PURE__ */ J("div", {
					className: `translator-list ${C > S ? "translator-list--scrolls" : ""}`,
					role: "radiogroup",
					"aria-labelledby": "translator-heading",
					children: /* @__PURE__ */ Y(c, {
						height: Math.min(S, C),
						children: [y.map(({ code: e, ownName: t, name: n }) => /* @__PURE__ */ Y("label", {
							className: "translator-row",
							style: { height: x },
							children: [
								/* @__PURE__ */ J("input", {
									type: "radio",
									name: "translator-language",
									value: e,
									checked: e === m,
									onChange: () => r({ language: e })
								}),
								/* @__PURE__ */ J("div", {
									className: "translator-name",
									lang: e,
									dir: "auto",
									children: t
								}),
								/* @__PURE__ */ J("div", {
									className: "translator-other-name",
									children: n
								}),
								/* @__PURE__ */ J("svg", {
									className: "translator-mark",
									viewBox: "0 0 12 12",
									"aria-hidden": "true",
									children: /* @__PURE__ */ J("path", { d: "M2 6.5 5 9.5 10 3" })
								})
							]
						}, e)), !y.length && /* @__PURE__ */ J("div", {
							className: "translator-none",
							style: { height: x },
							children: n("translator.search.none")
						})]
					})
				})
			]
		}), _ !== "Ui" && /* @__PURE__ */ Y("div", {
			className: "translator-chat",
			children: [
				/* @__PURE__ */ J(s, {
					checked: t?.chat ?? e.chat,
					label: n("translator.chat"),
					onChange: (e) => r({ chat: e })
				}),
				/* @__PURE__ */ J("div", {
					className: "translator-note translator-note--mouse",
					children: n("translator.original.mouse")
				}),
				/* @__PURE__ */ J("div", {
					className: "translator-note translator-note--touch",
					children: n("translator.original.touch")
				})
			]
		})]
	});
}, 
// plugin.json
oe = {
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
se = (e) => typeof e == "object" && !!e && Object.values(e).every((e) => typeof e == "string"), Q = async (e) => {
	try {
		let t = await (await fetch(e)).json();
		return se(t) ? t : {};
	} catch {
		return {};
	}
}, ce = (e) => {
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
			let i = Object.entries(oe).find(([e]) => e === r.split("-")[0])?.[1], a = i ? await Q(e.asset(i)) : {};
			r === n && t.set(a);
		}
	};
}, 
// src/index.tsx
$ = "pickedByItself", le = 3e3, ue = { activate(e) {
	let t = e.store(null), n = e.store(null), r = ce(e), i = g(e), o = P(e), s = null, c = "", l = null, u = "", d = !1, f = (r) => {
		let i = n.get() ?? t.get();
		if (!i) return;
		let a = {
			language: i.language,
			chat: i.chat,
			...r
		};
		n.set(a), s?.cancel(), s = e.timers.after(le, () => n.set(null)), e.messages.send(y.pick, a);
	}, p = ({ languages: t, hotelLanguage: n, picked: r }) => {
		if (r || e.storage.get($, !1)) return;
		let i = ee(t, navigator.languages);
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
	}), _ = () => (a(h, []), /* @__PURE__ */ J(ae, {
		state: t.use(),
		picking: n.use(),
		say: r.use(),
		pick: f
	})), v = ({ language: t, mode: n }) => e.notifications.bubble({ message: r.say("translator.started", {
		language: F(t, t),
		settings: n === "Chat" ? e.text("widget.memenu.settings") : r.say("translator.settings"),
		title: u
	}) });
	e.messages.on(y.state, async (e) => {
		let a = U(e);
		a && (t.set(a), n.set(null), i.setOn(a.chat && (a.mode === "Chat" || a.mode === "Both")), o.setState(a), a.mode !== "Off" && (p(a), await r.setLanguage(a.language === a.hotelLanguage ? "" : a.language), m(), c === a.language && (c = "", v(a))));
	}), e.messages.on(y.line, (e) => {
		let t = W(e);
		t && i.translate(t);
	}), e.messages.on(y.texts, (e) => {
		let t = G(e);
		t && o.answer(t);
	}), m();
} };
export { ue as default };
