// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("CurrencyIcon"), a = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), o = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = globalThis.__voltSharedModules["@volt/renderer"], u = (e, t) => e[t], d = /* @__PURE__ */ u(l, "GetCommunication"), f = /* @__PURE__ */ u(l, "GetRoomEngine"), p = /* @__PURE__ */ u(l, "GetSessionDataManager"), m = /* @__PURE__ */ u(l, "RoomUnitLookComposer"), h = /* @__PURE__ */ u(l, "Vector3d"), g = globalThis.__voltSharedModules.react, _ = (e, t) => e[t], v = /* @__PURE__ */ _(g, "useEffect"), y = /* @__PURE__ */ _(g, "useRef"), b = /* @__PURE__ */ _(g, "useState"), x = (e) => /^[a-z0-9_*]+$/i.test(e), S = (e, t, n) => new Promise((r) => {
	let i = !1, a = 0, o = async (e) => {
		i || (i = !0, window.clearTimeout(a), r(e?.data ? await e.getImage() : null));
	}, s = f(), c = s.isRoomContentTypeLoaded(e), l = s.getFurnitureFloorImage(t, new h(2), n, {
		imageReady: (e) => void o(e),
		imageFailed: () => void o(null)
	});
	a = window.setTimeout(() => void o(null), 1e4), l ? c && l.data && o(l) : o(null);
}), C = (e, t) => {
	let n = document.createElement("canvas");
	n.width = e.width, n.height = e.height;
	let r = n.getContext("2d");
	if (!r || !n.width || !n.height) return null;
	r.drawImage(e, 0, 0);
	let i = r.getImageData(0, 0, n.width, n.height), a = t ? [
		parseInt(t.slice(1, 3), 16),
		parseInt(t.slice(3, 5), 16),
		parseInt(t.slice(5, 7), 16)
	] : null, o = n.width, s = n.height, c = -1, l = -1;
	for (let e = 0; e < n.height; e++) for (let t = 0; t < n.width; t++) {
		let r = (e * n.width + t) * 4;
		i.data[r + 3] < 128 ? i.data[r + 3] = 0 : (a && ([i.data[r], i.data[r + 1], i.data[r + 2]] = a), i.data[r + 3] = 255, o = Math.min(o, t), c = Math.max(c, t), s = Math.min(s, e), l = Math.max(l, e));
	}
	if (c < 0) return null;
	let u = c - o + 1, d = l - s + 1, f = document.createElement("canvas");
	return f.width = u, f.height = d, r.putImageData(i, 0, 0), f.getContext("2d")?.drawImage(n, o, s, u, d, 0, 0, u, d), {
		src: f.toDataURL("image/png"),
		width: u,
		height: d
	};
}, w = /* @__PURE__ */ new Map(), T = (e) => e, ee = (e) => {
	T = e;
}, E = (e) => !x(e) && !/^([a-z]+:|\/)/i.test(e), D = (e, t) => new Promise((n) => {
	let r = new Image();
	t && (r.crossOrigin = "anonymous"), r.onload = () => n(r), r.onerror = () => n(null), r.src = e;
}), te = async (e, t, n) => {
	let r = p().getFloorItemDataByName(e);
	if (!r) return null;
	let i = await S(e, r.id, 64), a = i && C(i, n);
	if (!a || a.width <= t && a.height <= t) return a;
	let o = await S(e, r.id, 32);
	return (o && C(o, n)) ?? a;
}, ne = async (e, t) => {
	let n = E(e) ? T(`img/${e}`) : e, r = await D(n, !0);
	if (r) try {
		return C(r, t);
	} catch {}
	if (t) return null;
	let i = await D(n, !1);
	return i && {
		src: n,
		width: i.width,
		height: i.height
	};
}, re = (e, t, n) => {
	let r = `${e}|${t}|${n ?? ""}`, i = w.get(r);
	return i || (i = (x(e) ? te(e, t, n) : ne(e, n)).catch(() => null), w.set(r, i), x(e) && i.then((e) => e || w.delete(r))), i;
}, ie = (e, t, n) => {
	let [r, i] = b(void 0);
	return v(() => {
		let r = !0;
		if (i(void 0), e) return re(e, t, n).then((e) => {
			r && i(e);
		}), () => {
			r = !1;
		};
	}, [
		e,
		t,
		n
	]), r;
}, ae = [
	"Common",
	"Uncommon",
	"Rare",
	"Epic",
	"Legendary"
], O = (e) => ae.indexOf(e), k = (e) => e < 1e3 ? `${e} g` : `${(e / 1e3).toFixed(2)} kg`, oe = (e, t) => {
	let n = new Map(t.map((e) => [e.fishId, e]));
	return e.map((e) => ({
		fish: e,
		row: n.get(e.id) ?? null
	})).filter((e) => e.row !== null || e.fish.catchable).sort((e, t) => {
		let n = +((e.row?.caught ?? 0) > 0);
		return +((t.row?.caught ?? 0) > 0) - n || O(t.fish.rarity) - O(e.fish.rarity) || e.fish.name.localeCompare(t.fish.name);
	});
}, se = (e) => {
	let t = /* @__PURE__ */ new Map();
	for (let { fish: n, row: r } of e) !r || r.count === 0 || n.price.amount <= 0 || t.set(n.price.currency, (t.get(n.price.currency) ?? 0) + r.count * n.price.amount);
	return [...t].sort(([e], [t]) => e - t).map(([e, t]) => ({
		currency: e,
		amount: t
	}));
}, ce = (e) => {
	let t = e >>> 0 || 1;
	return () => {
		t = t + 0x6d2b79f5 >>> 0;
		let e = t;
		return e = Math.imul(e ^ e >>> 15, e | 1), e ^= e + Math.imul(e ^ e >>> 7, e | 61), ((e ^ e >>> 14) >>> 0) / 4294967296;
	};
}, A = {
	Slim: [
		"...........oo.............",
		".........ooffo............",
		"oo......offffoooooo.......",
		"ofo...oohhhhhhhhhhhhoo....",
		"offo.ohhhhhhhhhhhhhhhhoo..",
		"offfobbbbbbbbbbbbbsbbepbo.",
		"offffbbbbbbbbbbbbbsbbppbbo",
		"offfosbbbbbbbbbbbbsbbbbboo",
		"offo.oswwwwwwwwwwwwwwwwwo.",
		"ofo...oosswwwwwwwwwwssoo..",
		"oo......ooosfffsssooo.....",
		"..........offo............",
		"..........oo.............."
	],
	Round: [
		"...........oo...........",
		".........oofo...........",
		"........offffoooooo.....",
		"......oohhhhhhhhhhhoo...",
		"oo...ohhhhhhhhhhhhhhho..",
		"ofo.ohhbbbbbbbbsbepbbho.",
		"offoobbbbbbbbbbsbppbbbbo",
		"offffbbbbbbbbbbbsbbbbboo",
		"offffbbbbbbbbbbbsbbbbbo.",
		"offoosbbbbbbbbbsbbbbbo..",
		"ofo.oswwwwwwwwwwwwwwso..",
		"oo...oswwwwwwwwwwwwso...",
		".....oosswwwwwwwwssoo...",
		".......ooofsssfooo......",
		".........offoffo........",
		".........oo..oo........."
	],
	Long: [
		"..............oo..................",
		"oo..........ooffo.................",
		"ofo........offfffooooooooooo......",
		"offo....oohhhhhhhhhhhhhhhhhhhooo..",
		"offfoooobbbbbbbbbbbbbbbbbbsbbephoo",
		"offffbbbbbbbbbbbbbbbbbbbbsbbppbbbo",
		"offfosswwwwwwwwwwwwwwwwwwwwwwwwwoo",
		"offo..oosswwwwwwwwwwwwwwwwwssooo..",
		"ofo......ooooffoooooooooooooo.....",
		"oo..........offo..................",
		".............oo..................."
	],
	Eel: [
		"...................ooooooo........",
		".oo..............oohhhhhhhoo......",
		"offo...........oohhbbbbbbbbhoo....",
		"offho.........ohbbbbbbbbbbsbbepo..",
		"obbbho.......ohbbbbbbbbbbbsbbppboo",
		"owwbbbo.....obbbbwwwwwwwwwwwwwwwwo",
		".owwbbbooooobbbbwwsoooooooooooooo.",
		"..owwwbbbbbbbbbwwso...............",
		"...oowwwwwwwwwwsoo................",
		".....ooooooooooo.................."
	],
	Flat: [
		".................ooo........",
		"...............oohhho.......",
		".............oohhhhhho......",
		"...........oohhhhhhhhho.....",
		".........oohhbbbbbbbbhho....",
		".......oohbbbbbbbbbbbbbho...",
		".....oohbbbbbbbbbbbbbepbho..",
		"...oobbbbbbbbbbbbbbbbbbbbbo.",
		"oooffbbbbbbbbbbbbbbbbbbbbbbo",
		"...oobbbbbbbbbbbbbbbbbbbbso.",
		".....oosbbbbbbbbbbbbbepbso..",
		".......oosbbbbbbbbbbbbbso...",
		".........oossbbbbbbbbsso....",
		"...........oossbbbbbsoo.....",
		".............oosssssoo......",
		"...............oosso........",
		".................oo........."
	]
}, le = /^#[0-9a-f]{6}$/i, j = (e, t) => {
	let n = le.test(e) ? e : t;
	return {
		r: parseInt(n.slice(1, 3), 16),
		g: parseInt(n.slice(3, 5), 16),
		b: parseInt(n.slice(5, 7), 16)
	};
}, M = (e, t, n) => ({
	r: Math.round(e.r + (t.r - e.r) * n),
	g: Math.round(e.g + (t.g - e.g) * n),
	b: Math.round(e.b + (t.b - e.b) * n)
}), N = {
	r: 255,
	g: 255,
	b: 255
}, P = {
	r: 0,
	g: 0,
	b: 0
}, ue = (e, t) => {
	let [n, r, i] = e.split(",").map((e) => e.trim()), a = j(n ?? "", "#8a96a3"), o = j(r ?? "", "#5d6874"), s = j(i ?? "", "#dfe5ea");
	return {
		o: M(o, P, .62),
		h: M(a, N, t === "Glow" ? .55 : .32),
		b: a,
		s: M(a, P, .24),
		w: s,
		f: o,
		e: N,
		p: {
			r: 20,
			g: 20,
			b: 24
		},
		mark: o,
		markLight: M(o, N, .25),
		scale: M(a, P, .14),
		scaleLight: M(a, N, .12)
	};
}, de = (e, t) => {
	let n = e[0].length, r = Math.round(n * .24), i = Math.round(n * .74);
	return e.map((e, n) => [...e].map((e, a) => e !== "h" && e !== "b" && e !== "s" || a < r || a > i ? e : t === "Stripes" && Math.floor((a - r) / 3) % 2 == 1 ? e === "h" ? "M" : "m" : t === "Spots" && (a * 5 + n * 3) % 9 == 0 && e !== "h" ? "m" : t === "Spots" && (a * 5 + n * 3) % 9 == 0 ? "M" : t === "Scales" && e !== "h" && (a + n % 2 * 2) % 4 == 0 ? "c" : t === "Scales" && e === "h" && (a + n % 2 * 2) % 4 == 0 ? "C" : e).join(""));
};
Object.keys(A);
var fe = (e) => {
	let t = A[e] ?? A.Round;
	return {
		width: t[0].length,
		height: t.length
	};
}, pe = (e, t = null) => {
	let n = de(A[e.shape] ?? A.Round, e.pattern), r = ue(e.colors, e.pattern), i = {
		...r,
		m: r.mark,
		M: r.markLight,
		c: r.scale,
		C: r.scaleLight
	};
	return n.map((e) => [...e].map((e) => e === "." ? null : t ?? i[e] ?? r.b));
}, F = /* @__PURE__ */ new Map(), me = (e, t = null) => {
	let n = `${e.shape}|${e.pattern}|${e.colors}|${t ?? ""}`, r = F.get(n);
	if (r) return r;
	let i = pe(e, t ? j(t, "#000000") : null), a = document.createElement("canvas");
	a.width = i[0].length, a.height = i.length;
	let o = a.getContext("2d");
	if (!o) return "";
	let s = o.createImageData(a.width, a.height);
	i.forEach((e, t) => e.forEach((e, n) => {
		if (!e) return;
		let r = (t * a.width + n) * 4;
		s.data[r] = e.r, s.data[r + 1] = e.g, s.data[r + 2] = e.b, s.data[r + 3] = 255;
	})), o.putImageData(s, 0, 0);
	let c = a.toDataURL("image/png");
	return F.set(n, c), c;
}, I = [
	"...o...",
	"..oro..",
	".orhro.",
	"orrrrro",
	"owwwwwo",
	".owwwo.",
	"..ooo..",
	"...o..."
], he = {
	o: "#2b1a14",
	r: "#e8382f",
	h: "#ff9a8c",
	w: "#f4f4f4"
}, L = "", R = () => {
	if (L) return L;
	let e = document.createElement("canvas");
	e.width = I[0].length, e.height = I.length;
	let t = e.getContext("2d");
	return t ? (I.forEach((e, n) => [...e].forEach((e, r) => {
		e !== "." && (t.fillStyle = he[e], t.fillRect(r, n, 1, 1));
	})), L = e.toDataURL("image/png"), L) : "";
}, z = {
	width: I[0].length,
	height: I.length
}, B = globalThis.__voltSharedModules["react/jsx-runtime"], V = (e, t) => e[t], ge = /* @__PURE__ */ V(B, "Fragment"), H = /* @__PURE__ */ V(B, "jsx"), U = /* @__PURE__ */ V(B, "jsxs"), W = ({ fish: e, scale: t = 2, box: n = 96, shadow: r, zoom: i = !1, className: a, style: o }) => {
	let s = ie(e.image, n, r ?? null), c = [
		"fishing-art",
		r ? "fishing-art--shadow" : "",
		!r && e.pattern === "Glow" ? "fishing-art--glow" : "",
		a ?? ""
	].filter(Boolean).join(" ");
	if (e.image && s === void 0) return /* @__PURE__ */ H("span", {
		className: `${c} fishing-art--loading`,
		style: o
	});
	if (s) {
		let t = i && s.width * 2 <= n && s.height * 2 <= n ? 2 : 1;
		return /* @__PURE__ */ H("img", {
			className: `${c} fishing-art--furni`,
			src: s.src,
			alt: r ? "" : e.name,
			width: s.width * t,
			height: s.height * t,
			style: {
				maxWidth: n,
				maxHeight: n,
				objectFit: "contain",
				...o
			},
			draggable: !1
		});
	}
	let { width: l, height: u } = fe(e.shape);
	return /* @__PURE__ */ H("img", {
		className: c,
		src: me(e, r ?? null),
		alt: r ? "" : e.name,
		width: l * t,
		height: u * t,
		style: o,
		draggable: !1
	});
}, G = ({ scale: e = 2, className: t }) => /* @__PURE__ */ H("img", {
	className: `fishing-float ${t ?? ""}`,
	src: R(),
	alt: "",
	width: z.width * e,
	height: z.height * e,
	draggable: !1
}), _e = ({ prices: e }) => /* @__PURE__ */ H("div", {
	className: "fishing-prices",
	children: e.map((e) => /* @__PURE__ */ U("div", {
		className: "fishing-price",
		children: [/* @__PURE__ */ H(i, { type: e.currency }), /* @__PURE__ */ H("div", { children: e.amount.toLocaleString() })]
	}, e.currency))
}), ve = ({ volt: e, entry: t, busy: n, sell: a }) => {
	let { fish: o, row: s } = t, c = (s?.caught ?? 0) > 0, l = s?.count ?? 0;
	return c ? /* @__PURE__ */ U("div", {
		className: "fishing-card",
		"data-rarity": o.rarity,
		"data-empty": l === 0 || void 0,
		children: [
			/* @__PURE__ */ U("div", {
				className: "fishing-card__art",
				children: [/* @__PURE__ */ H(W, {
					fish: o,
					scale: 3,
					box: 60
				}), /* @__PURE__ */ U("div", {
					className: "fishing-card__count",
					children: ["×", l.toLocaleString()]
				})]
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-card__name",
				title: o.name,
				children: o.name
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-card__line",
				children: e.text("fishing.bucket.best", { weight: k(s.bestGrams) })
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-card__foot",
				children: o.price.amount > 0 ? /* @__PURE__ */ U(ge, { children: [/* @__PURE__ */ U("div", {
					className: "fishing-price",
					title: e.text("fishing.bucket.each"),
					children: [/* @__PURE__ */ H(i, { type: o.price.currency }), /* @__PURE__ */ H("div", { children: o.price.amount.toLocaleString() })]
				}), /* @__PURE__ */ H(r, {
					variant: "secondary",
					disabled: n || l === 0,
					onClick: () => a(o.id),
					children: e.text("fishing.bucket.sell")
				})] }) : /* @__PURE__ */ H("div", {
					className: "fishing-card__line",
					children: e.text("fishing.bucket.no_price")
				})
			})
		]
	}) : /* @__PURE__ */ U("div", {
		className: "fishing-card",
		"data-unknown": "true",
		"data-rarity": o.rarity,
		children: [
			/* @__PURE__ */ H("div", {
				className: "fishing-card__art",
				children: /* @__PURE__ */ H(W, {
					fish: o,
					scale: 3,
					box: 60,
					shadow: "#5d636c"
				})
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-card__name",
				children: e.text("fishing.bucket.unknown")
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-card__line",
				children: e.text(`fishing.rarity.${o.rarity.toLowerCase()}`)
			})
		]
	});
}, ye = ({ volt: e, fish: t, rows: n, busy: i, sell: a }) => {
	let o = oe(t.use(), n.use()), s = i.use(), c = o.filter((e) => (e.row?.caught ?? 0) > 0).length, l = o.filter((e) => e.fish.catchable || (e.row?.caught ?? 0) > 0).length, u = o.reduce((e, t) => e + (t.row?.count ?? 0), 0), d = se(o);
	return /* @__PURE__ */ U("div", {
		className: "fishing-bucket",
		children: [
			/* @__PURE__ */ U("div", {
				className: "fishing-bucket__head",
				children: [
					/* @__PURE__ */ U("div", {
						className: "fishing-stat",
						children: [/* @__PURE__ */ U("div", {
							className: "fishing-stat__value",
							children: [
								c,
								"/",
								l
							]
						}), /* @__PURE__ */ H("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.species")
						})]
					}),
					/* @__PURE__ */ U("div", {
						className: "fishing-stat",
						children: [/* @__PURE__ */ H("div", {
							className: "fishing-stat__value",
							children: u.toLocaleString()
						}), /* @__PURE__ */ H("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.fish")
						})]
					}),
					/* @__PURE__ */ U("div", {
						className: "fishing-stat fishing-stat--worth",
						children: [d.length ? /* @__PURE__ */ H(_e, { prices: d }) : /* @__PURE__ */ H("div", {
							className: "fishing-stat__value",
							children: "-"
						}), /* @__PURE__ */ H("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.worth")
						})]
					}),
					/* @__PURE__ */ H(r, {
						variant: "primary",
						disabled: s !== null || d.length === 0,
						onClick: () => a(0),
						children: e.text("fishing.bucket.sell_all")
					})
				]
			}),
			o.length === 0 ? /* @__PURE__ */ H("div", {
				className: "fishing-bucket__empty",
				children: e.text("fishing.bucket.empty")
			}) : /* @__PURE__ */ H("div", {
				className: "fishing-bucket__grid",
				children: o.map((t) => /* @__PURE__ */ H(ve, {
					volt: e,
					entry: t,
					busy: s !== null,
					sell: a
				}, t.fish.id))
			}),
			c === 0 && o.length > 0 && /* @__PURE__ */ H("div", {
				className: "fishing-bucket__tip",
				children: e.text("fishing.bucket.tip")
			})
		]
	});
}, be = (e) => {
	let t = ce(e.seed), n = (e.difficulty - 1) / 9, r = .12 + n * .2, i = e.zone / 2, a = .5, o = 0, s = 600, c = 0, l = 0, u = {
		fish: .5,
		facing: 1,
		dashing: !1,
		zone: .5,
		aim: .5,
		reel: 0,
		strain: 0,
		inZone: !0,
		tug: 0,
		ended: null
	}, d = () => {
		let e = t();
		if (e < .1 + n * .22) c = 380 + t() * 320, a = u.fish < .5 ? .62 + t() * .32 : .06 + t() * .32;
		else if (e < .28 - n * .12) l = 500 + t() * 700;
		else {
			let e = .18 + t() * (.3 + n * .25);
			a = Math.min(.95, Math.max(.05, u.fish + (t() < .5 ? -e : e)));
		}
		s = 700 + t() * (1500 - n * 700);
	};
	return {
		state: u,
		step: (t) => {
			if (u.ended) return u;
			let f = Math.min(t, 50);
			s -= f, s <= 0 && d(), l > 0 && (l -= f), c = Math.max(0, c - f), u.dashing = c > 0;
			let p = l > 0 ? r * .15 : u.dashing ? r * 2.6 : r, m = Math.max(-p, Math.min(p, (a - u.fish) * 3.2));
			o += (m - o) * Math.min(1, f / 160), u.fish = Math.min(.97, Math.max(.03, u.fish + o * f / 1e3)), Math.abs(o) > .01 && (u.facing = o < 0 ? -1 : 1);
			let h = u.dashing ? -u.facing * .04 * (.5 + n) : 0;
			return u.zone += (u.aim - u.zone) * Math.min(1, f / 90) + h * f / 1e3, u.zone = Math.min(1 - i, Math.max(i, u.zone)), u.inZone = Math.abs(u.fish - u.zone) <= i, u.tug += ((u.dashing ? 1 : u.inZone ? 0 : .45) - u.tug) * Math.min(1, f / 120), u.inZone ? (u.reel = Math.min(1, u.reel + f / e.fillMs), u.strain = Math.max(0, u.strain - f / (e.escapeMs * 1.6))) : (u.reel = Math.max(0, u.reel - f / (e.fillMs * 5)), u.strain = Math.min(1, u.strain + f / e.escapeMs)), u.reel >= 1 ? u.ended = "caught" : u.strain >= 1 && (u.ended = "escaped"), u;
		}
	};
}, xe = 900, Se = "#0b2a3c", K = /* @__PURE__ */ new Map(), q = null, J = null, Ce = (e, t) => {
	let n = K.get(e);
	return n || (K.clear(), n = be(t), K.set(e, n)), n;
}, Y = (e) => {
	if (!q || !J) return;
	let t = q.getBoundingClientRect();
	t.width && (J.state.aim = Math.min(1, Math.max(0, (e - t.left) / t.width)));
}, we = (e) => {
	J && (J.state.aim = Math.min(1, Math.max(0, J.state.aim + e)));
}, Te = ({ volt: e, cast: t, view: n, landing: r, onEnd: i }) => {
	let a = y(null), o = y(null), s = y(null), c = y(null), l = y(null), u = y(null), d = y(i), [f, p] = b(!1);
	d.current = i, v(() => {
		let e = Ce(t, n), { state: r, step: i } = e, f = 0, m = performance.now(), h = m + xe, g = !1;
		J = e, q = o.current;
		let _ = 0, v = (e) => {
			let t = o.current?.clientWidth ?? 0;
			t !== _ && a.current && (_ = t, a.current.style.setProperty("--fishing-water-width", `${t}px`)), a.current && (a.current.dataset.in = String(e.inZone), a.current.dataset.dash = String(e.dashing)), s.current && (s.current.style.transform = `translateX(${Math.round(e.fish * t)}px) scaleX(${e.facing})`), c.current && (c.current.style.transform = `translateX(${Math.round(e.zone * t)}px)`), l.current && (l.current.style.transform = `scaleX(${e.reel.toFixed(3)})`), u.current && (u.current.style.transform = `scaleX(${e.strain.toFixed(3)})`);
		}, y = (e) => {
			let t = e - m;
			m = e, e >= h && !g && (g = !0, p(!0)), g && i(t), v(r), r.ended ? d.current(r.ended === "caught") : f = requestAnimationFrame(y);
		};
		return f = requestAnimationFrame(y), () => {
			cancelAnimationFrame(f), J === e && (J = null, q = null);
		};
	}, [t, n]);
	let m = r ? "fishing.hud.landing" : f ? "fishing.hud.hint" : "fishing.hud.hooked";
	return /* @__PURE__ */ U("div", {
		ref: a,
		className: "fishing-hud",
		"data-rarity": n.rarity,
		"data-in": "true",
		style: { "--fishing-zone": n.zone },
		children: [
			/* @__PURE__ */ H("div", {
				className: `fishing-hud__title ${f ? "" : "fishing-hud__title--pop"}`,
				children: e.text(m)
			}),
			/* @__PURE__ */ U("div", {
				ref: o,
				className: "fishing-hud__water",
				children: [
					/* @__PURE__ */ H("i", { className: "fishing-hud__waves" }),
					/* @__PURE__ */ H("i", { className: "fishing-hud__floor" }),
					/* @__PURE__ */ U("div", {
						ref: c,
						className: "fishing-hud__zone",
						children: [/* @__PURE__ */ H("i", { className: "fishing-hud__beam" }), /* @__PURE__ */ H(G, { className: "fishing-hud__float" })]
					}),
					/* @__PURE__ */ H("div", {
						ref: s,
						className: "fishing-hud__fish",
						children: /* @__PURE__ */ H(W, {
							fish: {
								shape: n.shape,
								pattern: "Plain",
								colors: "",
								image: n.image,
								name: ""
							},
							scale: 2,
							box: 40,
							shadow: Se
						})
					})
				]
			}),
			/* @__PURE__ */ U("div", {
				className: "fishing-hud__bars",
				children: [/* @__PURE__ */ U("div", {
					className: "fishing-hud__bar fishing-hud__bar--reel",
					title: e.text("fishing.meter.reel"),
					children: [/* @__PURE__ */ H("i", { className: "fishing-hud__icon fishing-hud__icon--reel" }), /* @__PURE__ */ H("div", {
						className: "fishing-hud__track",
						children: /* @__PURE__ */ H("div", {
							ref: l,
							className: "fishing-hud__fill"
						})
					})]
				}), /* @__PURE__ */ U("div", {
					className: "fishing-hud__bar fishing-hud__bar--strain",
					title: e.text("fishing.meter.strain"),
					children: [/* @__PURE__ */ H("i", { className: "fishing-hud__icon fishing-hud__icon--strain" }), /* @__PURE__ */ H("div", {
						className: "fishing-hud__track",
						children: /* @__PURE__ */ H("div", {
							ref: u,
							className: "fishing-hud__fill"
						})
					})]
				})]
			})
		]
	});
}, X = ({ volt: e, fish: t, caught: n }) => /* @__PURE__ */ U("div", {
	className: "fishing-pop",
	"data-rarity": t.rarity,
	children: [/* @__PURE__ */ U("div", {
		className: "fishing-pop__fish",
		children: [
			/* @__PURE__ */ H("i", {
				className: "fishing-pop__rays",
				"aria-hidden": "true"
			}),
			Array.from({ length: 6 }, (e, t) => /* @__PURE__ */ H("i", {
				className: "fishing-pop__spark",
				style: { "--i": t },
				"aria-hidden": "true"
			}, t)),
			/* @__PURE__ */ H(W, {
				fish: t,
				scale: 3,
				box: 110,
				zoom: !0
			})
		]
	}), /* @__PURE__ */ U("div", {
		className: "fishing-pop__card",
		children: [
			(n.newSpecies || n.record) && /* @__PURE__ */ H("div", {
				className: `fishing-pop__tag ${n.newSpecies ? "fishing-pop__tag--new" : "fishing-pop__tag--record"}`,
				children: e.text(n.newSpecies ? "fishing.new_species" : "fishing.record")
			}),
			/* @__PURE__ */ H("div", {
				className: "fishing-pop__name",
				children: t.name
			}),
			/* @__PURE__ */ U("div", {
				className: "fishing-pop__facts",
				children: [
					/* @__PURE__ */ H("div", {
						className: "fishing-chip",
						"data-rarity": t.rarity,
						children: e.text(`fishing.rarity.${t.rarity.toLowerCase()}`)
					}),
					/* @__PURE__ */ H("div", { children: k(n.grams) }),
					t.price.amount > 0 && /* @__PURE__ */ U("div", {
						className: "fishing-price",
						children: [/* @__PURE__ */ H(i, { type: t.price.currency }), /* @__PURE__ */ H("div", { children: t.price.amount.toLocaleString() })]
					})
				]
			})
		]
	})]
}), Ee = () => /* @__PURE__ */ H("div", {
	className: "fishing-aim",
	onPointerMove: (e) => Y(e.clientX),
	onPointerDown: (e) => {
		e.preventDefault(), e.currentTarget.setPointerCapture(e.pointerId), Y(e.clientX);
	},
	onContextMenu: (e) => e.preventDefault()
}), Z = c({
	angler: a("fishing.angler"),
	bucket: a("fishing.bucket"),
	fish: a("fishing.fish"),
	spot: a("fishing.spot"),
	reel: o("fishing.reel"),
	cast: s("fishing.cast"),
	land: s("fishing.land"),
	sell: s("fishing.sell"),
	strike: s("fishing.strike")
}), De = ({ volt: e, session: t, fish: n, land: r }) => {
	let i = t.use(), a = n.use();
	if (i.phase === "fight" || i.phase === "landing") return /* @__PURE__ */ H(Te, {
		volt: e,
		cast: i.cast,
		view: i.fight,
		landing: i.phase === "landing",
		onEnd: (e) => r(i.cast, e)
	});
	if (i.phase === "caught") {
		let t = a.find((e) => e.id === i.catch.fishId);
		return t ? /* @__PURE__ */ H(X, {
			volt: e,
			fish: t,
			caught: i.catch
		}) : null;
	}
	return null;
}, Oe = ({ volt: e, target: t, anglers: n, fish: r, session: i, land: a }) => {
	let o = n.use().get(t.id), s = r.use(), c = i.use();
	if (t.kind !== "user") return null;
	if (t.isOwn && (c.phase === "fight" || c.phase === "landing" || c.phase === "caught")) return /* @__PURE__ */ H(De, {
		volt: e,
		session: i,
		fish: r,
		land: a
	});
	if (!o) return null;
	switch (o.phase) {
		case "Waiting": return /* @__PURE__ */ H("div", {
			className: "fishing-over",
			"data-phase": "waiting",
			"aria-hidden": "true",
			children: /* @__PURE__ */ H(G, { className: "fishing-over__float" })
		});
		case "Fighting": return /* @__PURE__ */ H("div", {
			className: "fishing-over",
			"data-phase": "fighting",
			"aria-hidden": "true",
			children: /* @__PURE__ */ H("div", {
				className: "fishing-over__alert",
				children: "!"
			})
		});
		case "Caught": {
			let e = s.find((e) => e.id === o.fishId);
			return e ? /* @__PURE__ */ U("div", {
				className: "fishing-over",
				"data-phase": "caught",
				"data-rarity": e.rarity,
				children: [/* @__PURE__ */ H(W, {
					fish: e,
					scale: 2,
					box: 80
				}), /* @__PURE__ */ U("div", {
					className: "fishing-over__label",
					children: [
						e.name,
						" · ",
						k(o.grams)
					]
				})]
			}) : null;
		}
		case "Escaped": return /* @__PURE__ */ U("div", {
			className: "fishing-over",
			"data-phase": "escaped",
			"aria-hidden": "true",
			children: [/* @__PURE__ */ U("div", {
				className: "fishing-over__splash",
				children: [
					/* @__PURE__ */ H("i", {}),
					/* @__PURE__ */ H("i", {}),
					/* @__PURE__ */ H("i", {})
				]
			}), /* @__PURE__ */ H("div", {
				className: "fishing-over__label",
				children: e.text("fishing.over.escaped")
			})]
		});
		default: return null;
	}
}, ke = () => /* @__PURE__ */ U("div", {
	className: "fishing-bobber",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ H("i", { className: "fishing-bobber__ripple" }),
		/* @__PURE__ */ H("i", { className: "fishing-bobber__ripple fishing-bobber__ripple--late" }),
		/* @__PURE__ */ H(G, { scale: 2 })
	]
}), Ae = ({ volt: e, spot: t, session: n, cast: r, strike: i, reelIn: a }) => {
	let { near: o } = t.use(), s = n.use(), { text: c } = e.chat.field.use();
	if (!e.state.room.use() || c.startsWith(":")) return null;
	switch (s.phase) {
		case "idle":
		case "caught":
		case "casting": return o ? /* @__PURE__ */ H("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ U("button", {
				type: "button",
				className: "fishing-prompt",
				"data-kind": "cast",
				disabled: s.phase === "casting",
				onClick: r,
				children: [/* @__PURE__ */ H("img", {
					className: "fishing-prompt__icon",
					src: e.asset("img/icon.png"),
					alt: "",
					width: 32,
					height: 32
				}), /* @__PURE__ */ U("div", {
					className: "fishing-prompt__text",
					children: [/* @__PURE__ */ H("div", {
						className: "fishing-prompt__title",
						children: e.text("fishing.cast")
					}), /* @__PURE__ */ H("div", {
						className: "fishing-prompt__sub",
						children: e.text("fishing.cast.sub")
					})]
				})]
			})
		}) : null;
		case "waiting": return /* @__PURE__ */ H("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ U("div", {
				className: "fishing-prompt",
				"data-kind": "waiting",
				role: "status",
				children: [
					/* @__PURE__ */ H(ke, {}),
					/* @__PURE__ */ U("div", {
						className: "fishing-prompt__text",
						children: [/* @__PURE__ */ H("div", {
							className: "fishing-prompt__title",
							children: e.text("fishing.waiting")
						}), /* @__PURE__ */ H("div", {
							className: "fishing-prompt__sub",
							children: e.text("fishing.waiting.sub")
						})]
					}),
					/* @__PURE__ */ H("button", {
						type: "button",
						className: "fishing-prompt__small",
						onClick: a,
						children: e.text("fishing.reel_in")
					})
				]
			})
		});
		case "bite":
		case "striking": return /* @__PURE__ */ H("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ U("button", {
				type: "button",
				className: "fishing-prompt",
				"data-kind": "bite",
				disabled: s.phase === "striking",
				onClick: i,
				style: { "--fishing-strike-ms": `${s.phase === "bite" ? s.strikeMs : 0}ms` },
				children: [
					/* @__PURE__ */ H("div", {
						className: "fishing-prompt__alert",
						"aria-hidden": "true",
						children: "!"
					}),
					/* @__PURE__ */ U("div", {
						className: "fishing-prompt__text",
						children: [/* @__PURE__ */ H("div", {
							className: "fishing-prompt__title",
							children: e.text("fishing.bite")
						}), /* @__PURE__ */ H("div", {
							className: "fishing-prompt__sub",
							children: e.text("fishing.bite.sub")
						})]
					}),
					/* @__PURE__ */ H("i", { className: "fishing-prompt__timer" })
				]
			})
		});
		case "missed": return /* @__PURE__ */ H("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ H("div", {
				className: "fishing-prompt",
				"data-kind": "missed",
				role: "status",
				children: /* @__PURE__ */ H("div", {
					className: "fishing-prompt__text",
					children: /* @__PURE__ */ H("div", {
						className: "fishing-prompt__title",
						children: e.text(s.reason)
					})
				})
			})
		});
		default: return null;
	}
}, Q = 4500, je = 2500, Me = 2600, $ = () => {}, Ne = e({
	activate(e) {
		ee((t) => e.asset(t));
		let t = e.store([]), r = e.store([]), i = e.store({
			near: !1,
			rodOut: !1
		}), a = e.store({ phase: "idle" }), o = e.store(/* @__PURE__ */ new Map()), s = e.store(null), c = 0, l = (t) => e.sounds.playFile(`sounds/${t}.wav`), u = (t) => {
			let n = ++c;
			a.set({
				phase: "missed",
				reason: t
			}), e.timers.after(Me, () => {
				c === n && a.get().phase === "missed" && a.set({ phase: "idle" });
			});
		}, f = (t) => {
			let n = `fishing.error.${t}`;
			return e.text(n) === n ? "fishing.error.other" : n;
		}, p = async () => {
			let t = a.get().phase;
			if (t !== "idle" && t !== "missed" && t !== "caught") return;
			let n = ++c;
			a.set({ phase: "casting" });
			try {
				let t = await e.messages.request(Z.cast, {});
				if (c !== n) return;
				if (!t.ok) return u(f(t.error));
				d().connection.send(new m(t.waterX, t.waterY)), l("cast");
				let r = ++c, i = performance.now() + t.biteInMs;
				a.set({
					phase: "waiting",
					cast: t.cast,
					biteAt: i,
					strikeMs: t.strikeMs
				}), e.timers.after(t.biteInMs, () => {
					let t = a.get();
					c === r && t.phase === "waiting" && (l("bite"), a.set({
						phase: "bite",
						cast: t.cast,
						until: performance.now() + t.strikeMs,
						strikeMs: t.strikeMs
					}), e.timers.after(t.strikeMs + 300, () => {
						let e = a.get();
						c === r && e.phase === "bite" && u("fishing.missed.late");
					}));
				});
			} catch {
				c === n && u("fishing.error.no_answer");
			}
		}, h = async () => {
			let t = a.get();
			if (t.phase !== "bite" && t.phase !== "waiting") return;
			let n = t.cast, r = ++c;
			a.set({
				phase: "striking",
				cast: n
			});
			try {
				let t = await e.messages.request(Z.strike, { cast: n });
				if (c !== r) return;
				if (!t.ok) return u(t.error === "too_early" ? "fishing.missed.early" : t.error === "too_late" ? "fishing.missed.late" : f(t.error));
				l("strike"), a.set({
					phase: "fight",
					cast: n,
					fight: t.fight
				});
			} catch {
				c === r && u("fishing.error.no_answer");
			}
		}, g = async (n, r) => {
			let i = a.get();
			if (i.phase !== "fight" || i.cast !== n) return;
			let o = c;
			a.set({
				phase: "landing",
				cast: n,
				fight: i.fight,
				caught: r
			});
			try {
				let i = await e.messages.request(Z.land, {
					cast: n,
					caught: r
				});
				if (c !== o) return;
				if (i.ok && i.catch.fishId > 0) {
					let n = ++c, r = t.get().find((e) => e.id === i.catch.fishId);
					l("catch"), a.set({
						phase: "caught",
						catch: i.catch
					}), e.timers.after(Q, () => {
						c === n && a.get().phase === "caught" && a.set({ phase: "idle" });
					}), r && e.notifications.bubble({
						message: e.text("fishing.caught_bubble", { name: r.name }),
						image: e.asset("img/icon.png"),
						link: "fishing/bucket"
					});
				} else l("escape"), u("fishing.missed.escaped");
			} catch {
				c === o && u("fishing.missed.escaped");
			}
		}, _ = () => {
			let e = a.get();
			e.phase === "fight" && g(e.cast, !1);
		}, v = () => {
			a.get().phase === "waiting" && (c++, e.messages.send(Z.reel, {}), a.set({ phase: "idle" }));
		}, y = async (n) => {
			if (s.get() !== null) return;
			let r = t.get().find((e) => e.id === n), i = n === 0 ? e.text("fishing.sell.all_confirm") : e.text("fishing.sell.confirm", { name: r?.name ?? "" });
			s.set(n);
			try {
				if (!await e.dialogs.confirm({
					title: e.text("fishing.bucket.title"),
					message: i,
					confirmText: e.text("fishing.bucket.sell")
				})) return;
				let t = await e.messages.request(Z.sell, { fishId: n });
				if (t.ok) {
					e.sounds.play("credits");
					let n = t.paid.map((t) => `${t.amount.toLocaleString()} ${e.gameData.currency(t.currency).name}`).join(", ");
					e.notifications.bubble({
						message: e.text("fishing.sold", {
							count: t.sold,
							paid: n
						}),
						image: e.asset("img/icon.png"),
						link: "fishing/bucket"
					});
				}
				(!t.ok || t.error) && await e.dialogs.alert({
					title: e.text("fishing.bucket.title"),
					message: e.text(f(t.error || "other"))
				});
			} catch {
				await e.dialogs.alert({
					title: e.text("fishing.bucket.title"),
					message: e.text("fishing.error.no_answer")
				});
			} finally {
				s.set(null);
			}
		};
		e.messages.on(Z.fish, (e) => t.set(e.fish)), e.messages.on(Z.bucket, (e) => r.set(e.rows)), e.messages.on(Z.spot, (e) => {
			i.set(e), !e.rodOut && [
				"waiting",
				"bite",
				"striking",
				"fight"
			].includes(a.get().phase) && (c++, a.set({ phase: "idle" }));
		}), e.messages.on(Z.angler, (t) => {
			let n = new Map(o.get()), r = Date.now();
			t.phase === "None" ? n.delete(t.player) : n.set(t.player, {
				phase: t.phase,
				fishId: t.fishId,
				grams: t.grams,
				at: r
			}), o.set(n);
			let i = t.phase === "Caught" ? Q : t.phase === "Escaped" ? je : 0;
			i && e.timers.after(i, () => {
				if (o.get().get(t.player)?.at !== r) return;
				let e = new Map(o.get());
				e.delete(t.player), o.set(e);
			});
		}), e.events.on("room.left", () => {
			c++, o.set(/* @__PURE__ */ new Map()), i.set({
				near: !1,
				rodOut: !1
			}), a.set({ phase: "idle" });
		});
		let b = (e) => {
			let t = e.target, n = t instanceof HTMLInputElement || t instanceof HTMLTextAreaElement ? t : null, r = n !== null && n.value.trim() !== "" || t instanceof HTMLElement && t.isContentEditable, i = a.get().phase;
			if (r || e.isComposing || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
			let o = () => {
				e.preventDefault(), e.stopImmediatePropagation();
			};
			i === "bite" && e.code === "Space" ? (o(), h()) : i === "fight" && (e.key === "ArrowLeft" || e.key === "ArrowRight") ? (o(), we(e.key === "ArrowLeft" ? -.06 : .06)) : i === "fight" && (e.key === "ArrowUp" || e.key === "ArrowDown") ? o() : i === "fight" && e.key === "Escape" && (o(), _());
		};
		$(), window.addEventListener("keydown", b, !0), $ = () => window.removeEventListener("keydown", b, !0), e.windows.register("fishing.bucket", () => /* @__PURE__ */ H(n, {
			title: e.text("fishing.bucket.title"),
			width: 520,
			children: /* @__PURE__ */ H(ye, {
				volt: e,
				fish: t,
				rows: r,
				busy: s,
				sell: (e) => void y(e)
			})
		})), e.menus.add({
			id: "fishing.bucket",
			menu: "me",
			label: "fishing.bucket.title",
			icon: e.asset("img/icon.png"),
			onClick: () => e.windows.toggle("fishing.bucket")
		}), e.links.register("fishing/bucket", () => e.windows.open("fishing.bucket")), e.screen.add({
			id: "fishing.prompt",
			place: "chat-field",
			component: () => /* @__PURE__ */ H(Ae, {
				volt: e,
				spot: i,
				session: a,
				cast: () => void p(),
				strike: () => void h(),
				reelIn: v
			})
		}), e.screen.add({
			id: "fishing.over",
			place: "avatar",
			component: ({ target: n }) => /* @__PURE__ */ H(Oe, {
				volt: e,
				target: n,
				anglers: o,
				fish: t,
				session: a,
				land: (e, t) => void g(e, t)
			})
		}), e.screen.add({
			id: "fishing.aim",
			place: "room",
			component: () => a.use().phase === "fight" ? /* @__PURE__ */ H(Ee, {}) : null
		});
	},
	deactivate() {
		$();
	}
});
export { Ne as default };
