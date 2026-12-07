// node_modules/volt-plugin-sdk/standins/react.js
var e = globalThis.__voltSharedModules.react, t = (e, t) => e[t], n = /* @__PURE__ */ t(e, "useEffect"), r = /* @__PURE__ */ t(e, "useId"), i = /* @__PURE__ */ t(e, "useRef"), a = /* @__PURE__ */ t(e, "useState"), o = (e) => e, s = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], c = /* @__PURE__ */ s("Window"), l = /* @__PURE__ */ s("Button"), u = /* @__PURE__ */ s("CurrencyIcon"), d = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), f = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), p = (e) => Object.freeze({
	kind: "request",
	name: e
}), m = (e) => Object.freeze({ ...e }), h = [
	"Common",
	"Uncommon",
	"Rare",
	"Epic",
	"Legendary"
], g = (e) => h.indexOf(e), _ = (e) => e < 1e3 ? `${e} g` : `${(e / 1e3).toFixed(2)} kg`, v = /^#[0-9a-f]{3}([0-9a-f]{3})?$/i, y = (e) => {
	let [t, n, r] = e.colors.split(",").map((e) => e.trim());
	return {
		body: v.test(t ?? "") ? t : "#8a96a3",
		fin: v.test(n ?? "") ? n : "#5d6874",
		belly: v.test(r ?? "") ? r : "#dfe5ea"
	};
}, b = (e, t) => {
	let n = new Map(t.map((e) => [e.fishId, e]));
	return e.map((e) => ({
		fish: e,
		row: n.get(e.id) ?? null
	})).filter((e) => e.row !== null || e.fish.catchable).sort((e, t) => {
		let n = +((e.row?.caught ?? 0) > 0);
		return +((t.row?.caught ?? 0) > 0) - n || g(t.fish.rarity) - g(e.fish.rarity) || e.fish.name.localeCompare(t.fish.name);
	});
}, x = (e) => {
	let t = /* @__PURE__ */ new Map();
	for (let { fish: n, row: r } of e) !r || r.count === 0 || n.price.amount <= 0 || t.set(n.price.currency, (t.get(n.price.currency) ?? 0) + r.count * n.price.amount);
	return [...t].sort(([e], [t]) => e - t).map(([e, t]) => ({
		currency: e,
		amount: t
	}));
}, S = (e) => {
	let t = e >>> 0 || 1;
	return () => {
		t = t + 0x6d2b79f5 >>> 0;
		let e = t;
		return e = Math.imul(e ^ e >>> 15, e | 1), e ^= e + Math.imul(e ^ e >>> 7, e | 61), ((e ^ e >>> 14) >>> 0) / 4294967296;
	};
}, C = globalThis.__voltSharedModules["react/jsx-runtime"], w = (e, t) => e[t], T = /* @__PURE__ */ w(C, "Fragment"), E = /* @__PURE__ */ w(C, "jsx"), D = /* @__PURE__ */ w(C, "jsxs"), O = {
	Slim: {
		body: "M10 20C14 11 30 8 44 11C52 13 57 17 58 20C57 23 52 27 44 29C30 32 14 29 10 20Z",
		tail: "M13 20L2 9C5 15 5 25 2 31Z",
		fins: ["M26 10.5C29 4 38 4 42 11Z", "M29 28.5C32 34 36 34 38 28Z"],
		belly: {
			cx: 35,
			cy: 27,
			rx: 22,
			ry: 6
		},
		eyes: [{
			x: 51,
			y: 18,
			r: 2.2
		}],
		gill: "M46 13.5C43.5 18 43.5 22 46 26.5"
	},
	Round: {
		body: "M12 20C14 7 34 3 46 9C54 13 58 17 58 20C58 24 54 28 46 31C34 37 14 33 12 20Z",
		tail: "M15 20C9 12 5 9 2 8C5 14 5 26 2 32C5 31 9 28 15 20Z",
		fins: ["M23 8.5C27 1 40 1 44 8.5Z", "M27 32.5C30 38.5 36 38.5 38 31.5Z"],
		belly: {
			cx: 36,
			cy: 29.5,
			rx: 20,
			ry: 7
		},
		eyes: [{
			x: 50,
			y: 17,
			r: 2.4
		}],
		gill: "M44 11C41 17 41 24 44 29"
	},
	Long: {
		body: "M8 20C12 15 26 13 44 14C54 15 60 18 62 20C60 22 54 24 44 25C26 26 12 25 8 20Z",
		tail: "M10 20L1 12L4 20L1 28Z",
		fins: ["M13 15.5C15 10 21 10 24 14.5Z", "M15 24.5C17 30 21 30 24 25Z"],
		belly: {
			cx: 37,
			cy: 24,
			rx: 25,
			ry: 3.4
		},
		eyes: [{
			x: 54,
			y: 18.4,
			r: 1.8
		}],
		gill: "M47 15.5C45.5 18.5 45.5 21.5 47 24.5"
	},
	Eel: {
		body: "M3 25C9 15 16 14 22 19C28 25 34 26 40 21C46 15 52 14 58 16.5C62.5 18.5 62.5 22.5 58 23.5C52 25 47 22.5 42 26C35 31 27 31 20 26C15 22.5 10 23 5 28Z",
		tail: "M3 25L1 27.5L5 28Z",
		fins: ["M8 19C14 11 20 12 24 17C29 22 34 22 39 17C44 12.5 50 12 54 13.5C49 13.5 45 15 41 19C35 25 28 25 22 20.5C17 16.5 12 17 8 19Z"],
		belly: {
			cx: 50,
			cy: 23.5,
			rx: 9,
			ry: 2
		},
		eyes: [{
			x: 56,
			y: 18.6,
			r: 1.6
		}]
	},
	Flat: {
		body: "M14 20C22 2 38 0 50 14C54 17 56 19 56 20C56 21 54 23 50 26C38 40 22 38 14 20Z",
		tail: "M16 19.2L1 19.6L1 20.4L16 20.8Z",
		fins: ["M20 20C24 14 26 14 30 20C26 26 24 26 20 20Z"],
		belly: {
			cx: 36,
			cy: 20,
			rx: 13,
			ry: 8
		},
		eyes: [{
			x: 47,
			y: 15.5,
			r: 1.5
		}, {
			x: 47,
			y: 24.5,
			r: 1.5
		}]
	}
}, k = {
	Stripes: (e) => e === "Long" ? "M22 12h3v16h-3zM32 12h3v16h-3zM42 12h3v16h-3z" : "M24 4h3.5v34h-3.5zM33 4h3.5v34h-3.5zM42 4h3v34h-3z",
	Spots: () => "M26 15a2 2 0 1 0 4 0a2 2 0 1 0-4 0zM35 12a1.6 1.6 0 1 0 3.2 0a1.6 1.6 0 1 0-3.2 0zM40 19a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0-4.4 0zM30 22a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0-3 0zM21 19a1.4 1.4 0 1 0 2.8 0a1.4 1.4 0 1 0-2.8 0zM46 14a1.2 1.2 0 1 0 2.4 0a1.2 1.2 0 1 0-2.4 0z",
	Scales: () => "M18 14q3 3 6 0M24 14q3 3 6 0M30 14q3 3 6 0M36 14q3 3 6 0M21 19q3 3 6 0M27 19q3 3 6 0M33 19q3 3 6 0M39 19q3 3 6 0M18 24q3 3 6 0M24 24q3 3 6 0M30 24q3 3 6 0M36 24q3 3 6 0"
}, A = ({ fish: e, size: t = 64, shadow: n = !1, className: i }) => {
	let a = r().replace(/:/g, ""), o = O[e.shape] ?? O.Slim, s = Math.round(t * 40 / 64), c = [
		"fishing-art",
		n ? "fishing-art--shadow" : "",
		!n && e.pattern === "Glow" ? "fishing-art--glow" : "",
		i ?? ""
	].filter(Boolean).join(" ");
	if (e.image && !n) return /* @__PURE__ */ E("img", {
		className: c,
		src: e.image,
		alt: e.name,
		width: t,
		height: s,
		draggable: !1
	});
	if (n) return /* @__PURE__ */ D("svg", {
		className: c,
		width: t,
		height: s,
		viewBox: "0 0 64 40",
		"aria-hidden": "true",
		children: [
			/* @__PURE__ */ E("path", { d: o.tail }),
			o.fins.map((e) => /* @__PURE__ */ E("path", { d: e }, e)),
			/* @__PURE__ */ E("path", { d: o.body })
		]
	});
	let { body: l, fin: u, belly: d } = y(e), f = e.pattern === "Plain" || e.pattern === "Glow" ? null : k[e.pattern]?.(e.shape);
	return /* @__PURE__ */ D("svg", {
		className: c,
		width: t,
		height: s,
		viewBox: "0 0 64 40",
		role: "img",
		"aria-label": e.name,
		children: [
			/* @__PURE__ */ D("defs", { children: [/* @__PURE__ */ E("clipPath", {
				id: `${a}b`,
				children: /* @__PURE__ */ E("path", { d: o.body })
			}), /* @__PURE__ */ D("linearGradient", {
				id: `${a}l`,
				x1: "0",
				y1: "0",
				x2: "0",
				y2: "1",
				children: [
					/* @__PURE__ */ E("stop", {
						offset: "0",
						stopColor: "#ffffff",
						stopOpacity: "0.45"
					}),
					/* @__PURE__ */ E("stop", {
						offset: "0.45",
						stopColor: "#ffffff",
						stopOpacity: "0"
					}),
					/* @__PURE__ */ E("stop", {
						offset: "1",
						stopColor: "#000000",
						stopOpacity: "0.22"
					})
				]
			})] }),
			/* @__PURE__ */ D("g", {
				className: "fishing-art__fins",
				fill: u,
				children: [/* @__PURE__ */ E("path", { d: o.tail }), o.fins.map((e) => /* @__PURE__ */ E("path", { d: e }, e))]
			}),
			/* @__PURE__ */ E("path", {
				className: "fishing-art__body",
				d: o.body,
				fill: l
			}),
			/* @__PURE__ */ D("g", {
				clipPath: `url(#${a}b)`,
				children: [
					/* @__PURE__ */ E("ellipse", {
						cx: o.belly.cx,
						cy: o.belly.cy,
						rx: o.belly.rx,
						ry: o.belly.ry,
						fill: d
					}),
					f && (e.pattern === "Scales" ? /* @__PURE__ */ E("path", {
						d: f,
						fill: "none",
						stroke: u,
						strokeWidth: "1",
						strokeOpacity: "0.55"
					}) : /* @__PURE__ */ E("path", {
						d: f,
						fill: u,
						fillOpacity: "0.62"
					})),
					/* @__PURE__ */ E("rect", {
						x: "0",
						y: "0",
						width: "64",
						height: "40",
						fill: `url(#${a}l)`
					})
				]
			}),
			o.gill && /* @__PURE__ */ E("path", {
				d: o.gill,
				fill: "none",
				stroke: u,
				strokeWidth: "1",
				strokeLinecap: "round",
				strokeOpacity: "0.8"
			}),
			/* @__PURE__ */ E("path", {
				className: "fishing-art__edge",
				d: o.body,
				fill: "none"
			}),
			o.eyes.map((e) => /* @__PURE__ */ D("g", { children: [/* @__PURE__ */ E("circle", {
				cx: e.x,
				cy: e.y,
				r: e.r,
				fill: "#ffffff"
			}), /* @__PURE__ */ E("circle", {
				cx: e.x + e.r * .25,
				cy: e.y,
				r: e.r * .55,
				fill: "#16181d"
			})] }, `${e.x}:${e.y}`))
		]
	});
}, j = ({ prices: e }) => /* @__PURE__ */ E("div", {
	className: "fishing-prices",
	children: e.map((e) => /* @__PURE__ */ D("div", {
		className: "fishing-price",
		children: [/* @__PURE__ */ E(u, { type: e.currency }), /* @__PURE__ */ E("div", { children: e.amount.toLocaleString() })]
	}, e.currency))
}), M = ({ volt: e, entry: t, busy: n, sell: r }) => {
	let { fish: i, row: a } = t, o = (a?.caught ?? 0) > 0, s = a?.count ?? 0;
	return o ? /* @__PURE__ */ D("div", {
		className: "fishing-card",
		"data-rarity": i.rarity,
		"data-empty": s === 0 || void 0,
		children: [
			/* @__PURE__ */ D("div", {
				className: "fishing-card__art",
				children: [/* @__PURE__ */ E(A, {
					fish: i,
					size: 72
				}), /* @__PURE__ */ D("div", {
					className: "fishing-card__count",
					children: ["×", s.toLocaleString()]
				})]
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-card__name",
				title: i.name,
				children: i.name
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-card__line",
				children: e.text("fishing.bucket.best", { weight: _(a.bestGrams) })
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-card__foot",
				children: i.price.amount > 0 ? /* @__PURE__ */ D(T, { children: [/* @__PURE__ */ D("div", {
					className: "fishing-price",
					title: e.text("fishing.bucket.each"),
					children: [/* @__PURE__ */ E(u, { type: i.price.currency }), /* @__PURE__ */ E("div", { children: i.price.amount.toLocaleString() })]
				}), /* @__PURE__ */ E(l, {
					variant: "secondary",
					disabled: n || s === 0,
					onClick: () => r(i.id),
					children: e.text("fishing.bucket.sell")
				})] }) : /* @__PURE__ */ E("div", {
					className: "fishing-card__line",
					children: e.text("fishing.bucket.no_price")
				})
			})
		]
	}) : /* @__PURE__ */ D("div", {
		className: "fishing-card",
		"data-unknown": "true",
		"data-rarity": i.rarity,
		children: [
			/* @__PURE__ */ E("div", {
				className: "fishing-card__art",
				children: /* @__PURE__ */ E(A, {
					fish: i,
					size: 72,
					shadow: !0
				})
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-card__name",
				children: e.text("fishing.bucket.unknown")
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-card__line",
				children: e.text(`fishing.rarity.${i.rarity.toLowerCase()}`)
			})
		]
	});
}, N = ({ volt: e, fish: t, rows: n, busy: r, sell: i }) => {
	let a = b(t.use(), n.use()), o = r.use(), s = a.filter((e) => (e.row?.caught ?? 0) > 0).length, c = a.filter((e) => e.fish.catchable).length, u = a.reduce((e, t) => e + (t.row?.count ?? 0), 0), d = x(a);
	return /* @__PURE__ */ D("div", {
		className: "fishing-bucket",
		children: [
			/* @__PURE__ */ D("div", {
				className: "fishing-bucket__head",
				children: [
					/* @__PURE__ */ D("div", {
						className: "fishing-stat",
						children: [/* @__PURE__ */ D("div", {
							className: "fishing-stat__value",
							children: [
								s,
								"/",
								c
							]
						}), /* @__PURE__ */ E("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.species")
						})]
					}),
					/* @__PURE__ */ D("div", {
						className: "fishing-stat",
						children: [/* @__PURE__ */ E("div", {
							className: "fishing-stat__value",
							children: u.toLocaleString()
						}), /* @__PURE__ */ E("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.fish")
						})]
					}),
					/* @__PURE__ */ D("div", {
						className: "fishing-stat fishing-stat--worth",
						children: [d.length ? /* @__PURE__ */ E(j, { prices: d }) : /* @__PURE__ */ E("div", {
							className: "fishing-stat__value",
							children: "-"
						}), /* @__PURE__ */ E("div", {
							className: "fishing-stat__label",
							children: e.text("fishing.bucket.worth")
						})]
					}),
					/* @__PURE__ */ E(l, {
						variant: "primary",
						disabled: o !== null || d.length === 0,
						onClick: () => i(0),
						children: e.text("fishing.bucket.sell_all")
					})
				]
			}),
			a.length === 0 ? /* @__PURE__ */ E("div", {
				className: "fishing-bucket__empty",
				children: e.text("fishing.bucket.empty")
			}) : /* @__PURE__ */ E("div", {
				className: "fishing-bucket__grid",
				children: a.map((t) => /* @__PURE__ */ E(M, {
					volt: e,
					entry: t,
					busy: o !== null,
					sell: i
				}, t.fish.id))
			}),
			s === 0 && a.length > 0 && /* @__PURE__ */ E("div", {
				className: "fishing-bucket__tip",
				children: e.text("fishing.bucket.tip")
			})
		]
	});
}, P = (e) => {
	let t = S(e.seed), n = (e.difficulty - 1) / 9, r = .12 + n * .2, i = e.zone / 2, a = .5, o = 0, s = 600, c = 0, l = 0, u = {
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
}, F = ({ volt: e, session: t, fish: n, land: r, castAgain: i, openBucket: a, close: o }) => {
	let s = t.use(), c = n.use();
	if (s.phase === "fight" || s.phase === "landing") return /* @__PURE__ */ E(L, {
		volt: e,
		fight: s.fight,
		landing: s.phase === "landing",
		onEnd: (e) => r(s.cast, e)
	}, s.cast);
	if (s.phase === "caught") {
		let t = c.find((e) => e.id === s.catch.fishId);
		return t ? /* @__PURE__ */ E(R, {
			volt: e,
			fish: t,
			caught: s.catch,
			castAgain: i,
			openBucket: a
		}) : null;
	}
	return s.phase === "escaped" ? /* @__PURE__ */ D("div", {
		className: "fishing-result fishing-result--escaped",
		children: [
			/* @__PURE__ */ E("div", {
				className: "fishing-result__splash",
				"aria-hidden": "true",
				children: Array.from({ length: 9 }, (e, t) => /* @__PURE__ */ E("i", { style: { "--i": t } }, t))
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-result__title",
				children: e.text("fishing.escaped.title")
			}),
			/* @__PURE__ */ E("div", {
				className: "fishing-result__line",
				children: e.text("fishing.escaped.text")
			}),
			/* @__PURE__ */ D("div", {
				className: "fishing-result__actions",
				children: [/* @__PURE__ */ E(l, {
					variant: "primary",
					onClick: i,
					children: e.text("fishing.cast_again")
				}), /* @__PURE__ */ E(l, {
					variant: "secondary",
					onClick: o,
					children: e.text("fishing.close")
				})]
			})
		]
	}) : null;
}, I = 900, L = ({ volt: e, fight: t, landing: r, onEnd: o }) => {
	let s = i(null), c = i(null), l = i(null), u = i(null), d = i(null), f = i(null), p = i(null), m = i(null), h = i(o), [g, _] = a(!1);
	h.current = o, m.current ??= P(t), n(() => {
		let { state: e, step: t } = m.current, n = 0, r = performance.now(), i = r + I, a = 0, o = !1, g = (e, t) => {
			if (e.key !== "ArrowLeft" && e.key !== "ArrowRight" || e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return;
			e.preventDefault();
			let n = e.key === "ArrowLeft" ? 1 : 2;
			a = t ? a | n : a & ~n;
		}, v = (e) => g(e, !0), y = (e) => g(e, !1);
		window.addEventListener("keydown", v), window.addEventListener("keyup", y);
		let b = (s) => {
			let c = s - r;
			r = s, s >= i && (o || (o = !0, _(!0)), a & 1 && (e.aim = Math.max(0, e.aim - c / 1100)), a & 2 && (e.aim = Math.min(1, e.aim + c / 1100)), t(c)), x(e), e.ended ? h.current(e.ended === "caught") : n = requestAnimationFrame(b);
		}, x = (e) => {
			let t = s.current;
			if (!t) return;
			let n = t.clientWidth;
			if (t.dataset.in = String(e.inZone), t.dataset.dash = String(e.dashing), t.style.setProperty("--fishing-tug", e.tug.toFixed(3)), t.style.setProperty("--fishing-strain", e.strain.toFixed(3)), c.current && (c.current.style.transform = `translateX(${(e.fish * n).toFixed(1)}px) scaleX(${e.facing})`), l.current && (l.current.style.transform = `translateX(${(e.zone * n).toFixed(1)}px)`), u.current) {
				let t = e.zone * n, r = 18 - e.tug * 16;
				u.current.setAttribute("d", `M 6 0 Q ${((6 + t) / 2).toFixed(1)} ${r.toFixed(1)} ${t.toFixed(1)} 30`);
			}
			d.current && (d.current.style.strokeDashoffset = String((1 - e.reel) * 100)), f.current && (f.current.textContent = `${Math.floor(e.reel * 100)}%`), p.current && (p.current.style.transform = `scaleX(${e.strain.toFixed(3)})`);
		};
		return n = requestAnimationFrame(b), () => {
			cancelAnimationFrame(n), window.removeEventListener("keydown", v), window.removeEventListener("keyup", y);
		};
	}, []);
	let v = (e) => {
		let t = s.current;
		if (!t || !m.current) return;
		let n = t.getBoundingClientRect();
		m.current.state.aim = Math.min(1, Math.max(0, (e.clientX - n.left) / n.width));
	};
	return /* @__PURE__ */ D("div", {
		className: "fishing-fight",
		"data-rarity": t.rarity,
		children: [
			/* @__PURE__ */ D("div", {
				className: "fishing-fight__top",
				children: [
					/* @__PURE__ */ E("div", {
						className: "fishing-chip",
						"data-rarity": t.rarity,
						children: e.text(`fishing.rarity.${t.rarity.toLowerCase()}`)
					}),
					/* @__PURE__ */ E("div", {
						className: "fishing-fight__stars",
						title: e.text("fishing.difficulty", { level: t.difficulty }),
						children: Array.from({ length: 5 }, (e, n) => /* @__PURE__ */ E("i", { "data-on": n < Math.ceil(t.difficulty / 2) || void 0 }, n))
					}),
					/* @__PURE__ */ E("div", {
						className: "fishing-fight__hint",
						children: e.text(r ? "fishing.fight.landing" : g ? "fishing.fight.hint" : "fishing.fight.strike")
					})
				]
			}),
			/* @__PURE__ */ D("div", {
				ref: s,
				className: "fishing-stage",
				style: { "--fishing-zone": t.zone },
				onPointerMove: v,
				onPointerDown: (e) => {
					e.currentTarget.setPointerCapture(e.pointerId), v(e);
				},
				"data-in": "true",
				children: [
					/* @__PURE__ */ E("div", { className: "fishing-stage__sky" }),
					/* @__PURE__ */ D("div", {
						className: "fishing-stage__water",
						children: [
							/* @__PURE__ */ E("div", { className: "fishing-stage__rays" }),
							/* @__PURE__ */ E("div", { className: "fishing-stage__floor" }),
							/* @__PURE__ */ E("div", { className: "fishing-stage__weed fishing-stage__weed--a" }),
							/* @__PURE__ */ E("div", { className: "fishing-stage__weed fishing-stage__weed--b" }),
							/* @__PURE__ */ E("div", { className: "fishing-stage__weed fishing-stage__weed--c" }),
							Array.from({ length: 7 }, (e, t) => /* @__PURE__ */ E("i", {
								className: "fishing-stage__bubble",
								style: { "--i": t }
							}, t))
						]
					}),
					/* @__PURE__ */ D("div", {
						ref: l,
						className: "fishing-zone",
						children: [/* @__PURE__ */ E("div", { className: "fishing-zone__beam" }), /* @__PURE__ */ E("div", { className: "fishing-zone__ring" })]
					}),
					/* @__PURE__ */ E("div", {
						ref: c,
						className: "fishing-shadow",
						children: /* @__PURE__ */ E(A, {
							fish: {
								shape: t.shape,
								pattern: "Plain",
								colors: "",
								image: "",
								name: ""
							},
							size: 58,
							shadow: !0
						})
					}),
					/* @__PURE__ */ E("svg", {
						className: "fishing-line",
						"aria-hidden": "true",
						children: /* @__PURE__ */ E("path", {
							ref: u,
							d: "M 6 0 Q 100 18 200 30"
						})
					}),
					!g && /* @__PURE__ */ E("div", {
						className: "fishing-stage__strike",
						children: e.text("fishing.fight.strike")
					})
				]
			}),
			/* @__PURE__ */ D("div", {
				className: "fishing-meters",
				children: [/* @__PURE__ */ D("div", {
					className: "fishing-meter fishing-meter--reel",
					children: [
						/* @__PURE__ */ D("svg", {
							viewBox: "0 0 40 40",
							"aria-hidden": "true",
							children: [/* @__PURE__ */ E("circle", {
								className: "fishing-meter__groove",
								cx: "20",
								cy: "20",
								r: "15.9",
								pathLength: 100
							}), /* @__PURE__ */ E("circle", {
								ref: d,
								className: "fishing-meter__fill",
								cx: "20",
								cy: "20",
								r: "15.9",
								pathLength: 100
							})]
						}),
						/* @__PURE__ */ E("div", {
							className: "fishing-meter__value",
							ref: f,
							children: "0%"
						}),
						/* @__PURE__ */ E("div", {
							className: "fishing-meter__label",
							children: e.text("fishing.meter.reel")
						})
					]
				}), /* @__PURE__ */ D("div", {
					className: "fishing-meter fishing-meter--strain",
					children: [/* @__PURE__ */ E("div", {
						className: "fishing-meter__label",
						children: e.text("fishing.meter.strain")
					}), /* @__PURE__ */ E("div", {
						className: "fishing-strain",
						children: /* @__PURE__ */ E("div", {
							ref: p,
							className: "fishing-strain__fill"
						})
					})]
				})]
			})
		]
	});
}, R = ({ volt: e, fish: t, caught: n, castAgain: r, openBucket: i }) => /* @__PURE__ */ D("div", {
	className: "fishing-result fishing-result--caught",
	"data-rarity": t.rarity,
	children: [
		/* @__PURE__ */ E("div", {
			className: "fishing-result__burst",
			"aria-hidden": "true"
		}),
		/* @__PURE__ */ E("div", {
			className: "fishing-result__fish",
			children: /* @__PURE__ */ E(A, {
				fish: t,
				size: 192
			})
		}),
		/* @__PURE__ */ D("div", {
			className: "fishing-result__tags",
			children: [
				/* @__PURE__ */ E("div", {
					className: "fishing-chip",
					"data-rarity": t.rarity,
					children: e.text(`fishing.rarity.${t.rarity.toLowerCase()}`)
				}),
				n.newSpecies && /* @__PURE__ */ E("div", {
					className: "fishing-tag fishing-tag--new",
					children: e.text("fishing.new_species")
				}),
				n.record && /* @__PURE__ */ E("div", {
					className: "fishing-tag fishing-tag--record",
					children: e.text("fishing.record")
				})
			]
		}),
		/* @__PURE__ */ E("div", {
			className: "fishing-result__title",
			children: t.name
		}),
		/* @__PURE__ */ D("div", {
			className: "fishing-result__facts",
			children: [/* @__PURE__ */ D("div", {
				className: "fishing-fact",
				children: [/* @__PURE__ */ E("div", {
					className: "fishing-fact__label",
					children: e.text("fishing.weight")
				}), /* @__PURE__ */ E("div", {
					className: "fishing-fact__value",
					children: _(n.grams)
				})]
			}), t.price.amount > 0 && /* @__PURE__ */ D("div", {
				className: "fishing-fact",
				children: [/* @__PURE__ */ E("div", {
					className: "fishing-fact__label",
					children: e.text("fishing.worth")
				}), /* @__PURE__ */ D("div", {
					className: "fishing-fact__value fishing-price",
					children: [/* @__PURE__ */ E(u, { type: t.price.currency }), /* @__PURE__ */ E("div", { children: t.price.amount.toLocaleString() })]
				})]
			})]
		}),
		/* @__PURE__ */ D("div", {
			className: "fishing-result__actions",
			children: [/* @__PURE__ */ E(l, {
				variant: "primary",
				onClick: r,
				children: e.text("fishing.cast_again")
			}), /* @__PURE__ */ E(l, {
				variant: "secondary",
				onClick: i,
				children: e.text("fishing.bucket.open")
			})]
		})
	]
}), z = m({
	angler: d("fishing.angler"),
	bucket: d("fishing.bucket"),
	fish: d("fishing.fish"),
	spot: d("fishing.spot"),
	reel: f("fishing.reel"),
	cast: p("fishing.cast"),
	land: p("fishing.land"),
	sell: p("fishing.sell"),
	strike: p("fishing.strike")
}), B = ({ volt: e, target: t, anglers: n, fish: r }) => {
	let i = n.use().get(t.id), a = r.use();
	if (t.kind !== "user" || !i) return null;
	switch (i.phase) {
		case "Waiting": return /* @__PURE__ */ E("div", {
			className: "fishing-over",
			"data-phase": "waiting",
			"aria-hidden": "true",
			children: /* @__PURE__ */ D("svg", {
				viewBox: "0 0 16 22",
				className: "fishing-over__float",
				children: [
					/* @__PURE__ */ E("path", {
						d: "M8 0 v5",
						className: "fishing-bobber__stick"
					}),
					/* @__PURE__ */ E("path", {
						d: "M2 11 a6 6 0 0 1 12 0 z",
						className: "fishing-bobber__top"
					}),
					/* @__PURE__ */ E("path", {
						d: "M2 11 a6 6 0 0 0 12 0 z",
						className: "fishing-bobber__bottom"
					})
				]
			})
		});
		case "Fighting": return /* @__PURE__ */ E("div", {
			className: "fishing-over",
			"data-phase": "fighting",
			"aria-hidden": "true",
			children: /* @__PURE__ */ E("div", {
				className: "fishing-over__alert",
				children: "!"
			})
		});
		case "Caught": {
			let e = a.find((e) => e.id === i.fishId);
			return e ? /* @__PURE__ */ D("div", {
				className: "fishing-over",
				"data-phase": "caught",
				"data-rarity": e.rarity,
				children: [/* @__PURE__ */ E(A, {
					fish: e,
					size: 44
				}), /* @__PURE__ */ D("div", {
					className: "fishing-over__label",
					children: [
						e.name,
						" · ",
						_(i.grams)
					]
				})]
			}) : null;
		}
		case "Escaped": return /* @__PURE__ */ D("div", {
			className: "fishing-over",
			"data-phase": "escaped",
			"aria-hidden": "true",
			children: [/* @__PURE__ */ D("div", {
				className: "fishing-over__splash",
				children: [
					/* @__PURE__ */ E("i", {}),
					/* @__PURE__ */ E("i", {}),
					/* @__PURE__ */ E("i", {})
				]
			}), /* @__PURE__ */ E("div", {
				className: "fishing-over__label",
				children: e.text("fishing.over.escaped")
			})]
		});
		default: return null;
	}
}, V = () => /* @__PURE__ */ D("svg", {
	className: "fishing-prompt__icon",
	viewBox: "0 0 24 24",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ E("path", {
			d: "M3 21 L19 3",
			className: "fishing-icon__rod"
		}),
		/* @__PURE__ */ E("path", {
			d: "M19 3 C 21 8, 21 12, 18 15 L 18 18",
			className: "fishing-icon__line"
		}),
		/* @__PURE__ */ E("path", {
			d: "M16.5 18.5 a 1.5 1.5 0 1 0 3 0 a 1.5 1.5 0 1 0 -3 0",
			className: "fishing-icon__float"
		}),
		/* @__PURE__ */ E("path", {
			d: "M5 18 l2.5 2.5",
			className: "fishing-icon__reel"
		})
	]
}), H = () => /* @__PURE__ */ D("div", {
	className: "fishing-bobber",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ E("i", { className: "fishing-bobber__ripple" }),
		/* @__PURE__ */ E("i", { className: "fishing-bobber__ripple fishing-bobber__ripple--late" }),
		/* @__PURE__ */ D("svg", {
			viewBox: "0 0 16 22",
			children: [
				/* @__PURE__ */ E("path", {
					d: "M8 0 v5",
					className: "fishing-bobber__stick"
				}),
				/* @__PURE__ */ E("path", {
					d: "M2 11 a6 6 0 0 1 12 0 z",
					className: "fishing-bobber__top"
				}),
				/* @__PURE__ */ E("path", {
					d: "M2 11 a6 6 0 0 0 12 0 z",
					className: "fishing-bobber__bottom"
				})
			]
		})
	]
}), U = ({ volt: e, spot: t, session: n, cast: r, strike: i, reelIn: a }) => {
	let { near: o } = t.use(), s = n.use(), { text: c } = e.chat.field.use();
	if (!e.state.room.use() || c.startsWith(":")) return null;
	switch (s.phase) {
		case "idle":
		case "casting": return o ? /* @__PURE__ */ E("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ D("button", {
				type: "button",
				className: "fishing-prompt",
				"data-kind": "cast",
				disabled: s.phase === "casting",
				onClick: r,
				children: [/* @__PURE__ */ E(V, {}), /* @__PURE__ */ D("div", {
					className: "fishing-prompt__text",
					children: [/* @__PURE__ */ E("div", {
						className: "fishing-prompt__title",
						children: e.text("fishing.cast")
					}), /* @__PURE__ */ E("div", {
						className: "fishing-prompt__sub",
						children: e.text("fishing.cast.sub")
					})]
				})]
			})
		}) : null;
		case "waiting": return /* @__PURE__ */ E("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ D("div", {
				className: "fishing-prompt",
				"data-kind": "waiting",
				role: "status",
				children: [
					/* @__PURE__ */ E(H, {}),
					/* @__PURE__ */ D("div", {
						className: "fishing-prompt__text",
						children: [/* @__PURE__ */ E("div", {
							className: "fishing-prompt__title",
							children: e.text("fishing.waiting")
						}), /* @__PURE__ */ E("div", {
							className: "fishing-prompt__sub",
							children: e.text("fishing.waiting.sub")
						})]
					}),
					/* @__PURE__ */ E("button", {
						type: "button",
						className: "fishing-prompt__small",
						onClick: a,
						children: e.text("fishing.reel_in")
					})
				]
			})
		});
		case "bite":
		case "striking": return /* @__PURE__ */ E("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ D("button", {
				type: "button",
				className: "fishing-prompt",
				"data-kind": "bite",
				disabled: s.phase === "striking",
				onClick: i,
				style: { "--fishing-strike-ms": `${s.phase === "bite" ? s.strikeMs : 0}ms` },
				children: [
					/* @__PURE__ */ E("div", {
						className: "fishing-prompt__alert",
						"aria-hidden": "true",
						children: "!"
					}),
					/* @__PURE__ */ D("div", {
						className: "fishing-prompt__text",
						children: [/* @__PURE__ */ E("div", {
							className: "fishing-prompt__title",
							children: e.text("fishing.bite")
						}), /* @__PURE__ */ E("div", {
							className: "fishing-prompt__sub",
							children: e.text("fishing.bite.sub")
						})]
					}),
					/* @__PURE__ */ E("i", { className: "fishing-prompt__timer" })
				]
			})
		});
		case "missed": return /* @__PURE__ */ E("div", {
			className: "fishing-prompt-row",
			children: /* @__PURE__ */ E("div", {
				className: "fishing-prompt",
				"data-kind": "missed",
				role: "status",
				children: /* @__PURE__ */ E("div", {
					className: "fishing-prompt__text",
					children: /* @__PURE__ */ E("div", {
						className: "fishing-prompt__title",
						children: e.text(s.reason)
					})
				})
			})
		});
		default: return null;
	}
}, W = (e) => e.phase === "fight" || e.phase === "landing" || e.phase === "caught" || e.phase === "escaped", G = 4500, K = 2500, q = 2600, J = () => {}, Y = o({
	activate(e) {
		let t = e.store([]), r = e.store([]), i = e.store({
			near: !1,
			rodOut: !1
		}), a = e.store({ phase: "idle" }), o = e.store(/* @__PURE__ */ new Map()), s = e.store(null), l = 0, u = (t) => e.sounds.playFile(`sounds/${t}.wav`), d = (t) => {
			let n = ++l;
			a.set({
				phase: "missed",
				reason: t
			}), e.timers.after(q, () => {
				l === n && a.get().phase === "missed" && a.set({ phase: "idle" });
			});
		}, f = (t) => {
			let n = `fishing.error.${t}`;
			return e.text(n) === n ? "fishing.error.other" : n;
		}, p = async () => {
			let t = a.get().phase;
			if (t === "idle" || t === "missed" || t === "caught" || t === "escaped") {
				e.windows.close("fishing.fight"), a.set({ phase: "casting" });
				try {
					let t = await e.messages.request(z.cast, {});
					if (!t.ok) return d(f(t.error));
					u("cast");
					let n = ++l, r = performance.now() + t.biteInMs;
					a.set({
						phase: "waiting",
						cast: t.cast,
						biteAt: r,
						strikeMs: t.strikeMs
					}), e.timers.after(t.biteInMs, () => {
						let t = a.get();
						l === n && t.phase === "waiting" && (u("bite"), a.set({
							phase: "bite",
							cast: t.cast,
							until: performance.now() + t.strikeMs,
							strikeMs: t.strikeMs
						}), e.timers.after(t.strikeMs + 300, () => {
							let e = a.get();
							l === n && e.phase === "bite" && d("fishing.missed.late");
						}));
					});
				} catch {
					d("fishing.error.no_answer");
				}
			}
		}, m = async () => {
			let t = a.get();
			if (t.phase !== "bite" && t.phase !== "waiting") return;
			let n = t.cast;
			l++, a.set({
				phase: "striking",
				cast: n
			});
			try {
				let t = await e.messages.request(z.strike, { cast: n });
				if (!t.ok) return d(t.error === "too_early" ? "fishing.missed.early" : t.error === "too_late" ? "fishing.missed.late" : f(t.error));
				u("strike"), a.set({
					phase: "fight",
					cast: n,
					fight: t.fight
				}), e.windows.open("fishing.fight");
			} catch {
				d("fishing.error.no_answer");
			}
		}, h = async (t, n) => {
			let r = a.get();
			if (r.phase === "fight" && r.cast === t) {
				a.set({
					phase: "landing",
					cast: t,
					fight: r.fight,
					caught: n
				});
				try {
					let r = await e.messages.request(z.land, {
						cast: t,
						caught: n
					});
					r.ok && r.catch.fishId > 0 ? (u("catch"), a.set({
						phase: "caught",
						catch: r.catch
					})) : (u("escape"), a.set({ phase: "escaped" }));
				} catch {
					a.set({ phase: "escaped" });
				}
			}
		}, g = () => {
			a.get().phase === "waiting" && (l++, e.messages.send(z.reel, {}), a.set({ phase: "idle" }));
		}, _ = () => {
			let e = a.get();
			e.phase === "fight" ? h(e.cast, !1) : (e.phase === "caught" || e.phase === "escaped") && a.set({ phase: "idle" });
		}, v = () => e.windows.close("fishing.fight"), y = async (n) => {
			if (s.get() !== null) return;
			let r = t.get().find((e) => e.id === n), i = n === 0 ? e.text("fishing.sell.all_confirm") : e.text("fishing.sell.confirm", { name: r?.name ?? "" });
			s.set(n);
			try {
				if (!await e.dialogs.confirm({
					title: e.text("fishing.bucket.title"),
					message: i,
					confirmText: e.text("fishing.bucket.sell")
				})) return;
				let t = await e.messages.request(z.sell, { fishId: n });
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
		e.messages.on(z.fish, (e) => t.set(e.fish)), e.messages.on(z.bucket, (e) => r.set(e.rows)), e.messages.on(z.spot, (e) => {
			i.set(e), e.rodOut || a.get().phase !== "waiting" && a.get().phase !== "bite" || (l++, a.set({ phase: "idle" }));
		}), e.messages.on(z.angler, (t) => {
			let n = new Map(o.get()), r = Date.now();
			t.phase === "None" ? n.delete(t.player) : n.set(t.player, {
				phase: t.phase,
				fishId: t.fishId,
				grams: t.grams,
				at: r
			}), o.set(n);
			let i = t.phase === "Caught" ? G : t.phase === "Escaped" ? K : 0;
			i && e.timers.after(i, () => {
				if (o.get().get(t.player)?.at !== r) return;
				let e = new Map(o.get());
				e.delete(t.player), o.set(e);
			});
		}), e.events.on("room.left", () => {
			l++, o.set(/* @__PURE__ */ new Map()), i.set({
				near: !1,
				rodOut: !1
			}), W(a.get()) || a.set({ phase: "idle" });
		});
		let b = (e) => {
			if (e.code !== "Space" || a.get().phase !== "bite") return;
			let t = e.target;
			t instanceof HTMLInputElement || t instanceof HTMLTextAreaElement || t instanceof HTMLElement && t.isContentEditable || (e.preventDefault(), m());
		};
		window.addEventListener("keydown", b), J = () => window.removeEventListener("keydown", b), e.windows.register("fishing.fight", () => {
			let r = a.use();
			n(() => _, []);
			let i = r.phase === "caught" ? "fishing.title.caught" : r.phase === "escaped" ? "fishing.title.escaped" : "fishing.title.fight";
			return /* @__PURE__ */ E(c, {
				title: e.text(i),
				width: 480,
				children: /* @__PURE__ */ E(F, {
					volt: e,
					session: a,
					fish: t,
					land: h,
					castAgain: () => void p(),
					openBucket: () => {
						v(), e.windows.open("fishing.bucket");
					},
					close: v
				})
			});
		}), e.windows.register("fishing.bucket", () => /* @__PURE__ */ E(c, {
			title: e.text("fishing.bucket.title"),
			width: 520,
			children: /* @__PURE__ */ E(N, {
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
			component: () => /* @__PURE__ */ E(U, {
				volt: e,
				spot: i,
				session: a,
				cast: () => void p(),
				strike: () => void m(),
				reelIn: g
			})
		}), e.screen.add({
			id: "fishing.over",
			place: "avatar",
			component: ({ target: n }) => /* @__PURE__ */ E(B, {
				volt: e,
				target: n,
				anglers: o,
				fish: t
			})
		});
	},
	deactivate() {
		J();
	}
});
export { Y as default };
