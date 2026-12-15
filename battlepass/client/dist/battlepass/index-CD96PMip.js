// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("LoadingSpinner"), a = /* @__PURE__ */ t("FurniImage"), o = /* @__PURE__ */ t("BadgeImage"), s = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), c = (e) => Object.freeze({
	kind: "request",
	name: e
}), l = ((e) => Object.freeze({ ...e }))({
	season: s("battlepass.season"),
	state: s("battlepass.state"),
	buyGoldPass: c("battlepass.buy_gold_pass"),
	buyLevel: c("battlepass.buy_level"),
	claim: c("battlepass.claim")
}), u = {
	Credits: -1,
	Duckets: 0,
	Diamonds: 5
}, d = (e, t) => !!e && e.id > 0 && t?.seasonId === e.id, f = (e, t) => t === "Gold" ? e.gold : e.free, p = (e, t, n) => f(e, t).length ? (t === "Gold" ? n.goldClaimed : n.freeClaimed).includes(e.level) ? "claimed" : t === "Gold" && !n.goldPass ? "locked" : e.xpNeeded <= n.xp ? "ready" : "later" : "empty", m = (e, t) => e.tiers.reduce((e, n) => e + +(p(n, "Free", t) === "ready") + +(p(n, "Gold", t) === "ready"), 0), h = (e, t) => {
	let n = e.tiers.filter((e) => e.xpNeeded <= t).at(-1), r = e.tiers.find((e) => e.xpNeeded > t) ?? null, i = n?.xpNeeded ?? 0;
	return r ? {
		value: t - i,
		max: r.xpNeeded - i,
		next: r
	} : {
		value: 1,
		max: 1,
		next: r
	};
}, g = (e, t) => e.tiers.find((e) => e.level > t.level) ?? null, _ = (e, t, n, r) => {
	let i = e.tiers, a = (e) => e * (n + r) + n / 2, o = i.findIndex((e) => e.xpNeeded > t);
	if (o === -1) return i.length ? a(i.length - 1) : 0;
	let s = o === 0 ? 0 : i[o - 1].xpNeeded, c = Math.min(1, Math.max(0, (t - s) / Math.max(1, i[o].xpNeeded - s)));
	return o === 0 ? c * a(0) : a(o - 1) + c * (n + r);
}, v = (e, t) => {
	let n = Date.parse(e) - t;
	if (Number.isNaN(n)) return null;
	let r = Math.floor(Math.max(0, n) / 36e5);
	return {
		days: Math.floor(r / 24),
		hours: r % 24,
		minutes: Math.ceil(Math.max(0, n) / 6e4),
		isOver: n <= 0
	};
}, y = globalThis.__voltSharedModules.react, b = (e, t) => e[t], x = /* @__PURE__ */ b(y, "useEffect"), S = /* @__PURE__ */ b(y, "useLayoutEffect"), C = /* @__PURE__ */ b(y, "useRef"), w = /* @__PURE__ */ b(y, "useState"), T = /* @__PURE__ */ b(y, "useSyncExternalStore"), E = globalThis.__voltSharedModules["react/jsx-runtime"], D = (e, t) => e[t], O = /* @__PURE__ */ D(E, "Fragment"), k = /* @__PURE__ */ D(E, "jsx"), A = /* @__PURE__ */ D(E, "jsxs"), j = {
	Gold: {
		base: "#ffce15",
		light: "#fff494",
		dark: "#df8300",
		ink: "#703500"
	},
	Free: {
		base: "#48c4ff",
		light: "#b7f4ff",
		dark: "#1484ca",
		ink: "#003c6a"
	}
}, M = ({ track: e, width: t }) => {
	let { base: n, light: r, dark: i, ink: a } = j[e];
	return /* @__PURE__ */ A("svg", {
		className: "battlepass-pixel-ticket",
		width: t,
		height: Math.round(t * 36 / 64),
		viewBox: "0 0 64 36",
		"aria-hidden": "true",
		children: [
			/* @__PURE__ */ A("g", {
				shapeRendering: "crispEdges",
				children: [
					/* @__PURE__ */ k("path", {
						fill: "#181611",
						d: "M2 0H62V2H64V14H62V16H60V20H62V22H64V34H62V36H2V34H0V22H2V20H4V16H2V14H0V2H2Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: a,
						d: "M2 2H62V12H60V14H58V22H60V24H62V32H60V34H4V32H2V24H4V22H6V14H4V12H2Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: i,
						d: "M2 2H62V12H60V14H58V22H60V24H62V30H60V32H4V30H2V24H4V22H6V14H4V12H2Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: n,
						d: "M2 2H62V12H60V14H58V22H60V24H62V28H60V30H4V28H2V24H4V22H6V14H4V12H2Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: r,
						d: "M2 2H62V4H4V12H2ZM2 24H4V28H2ZM4 12H6V14H4ZM6 14H8V22H6ZM4 22H6V24H4Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: "#fff",
						opacity: ".28",
						d: "M4 4H60V12H58V16H8V12H4Z"
					}),
					/* @__PURE__ */ k("path", {
						fill: i,
						d: "M60 4H62V12H60ZM58 12H60V14H58ZM56 14H58V22H56ZM58 22H60V24H58ZM60 24H62V28H60Z"
					}),
					/* @__PURE__ */ k("path", {
						stroke: r,
						strokeWidth: "2",
						strokeDasharray: "4 2",
						d: "M13 5V29M55 5V29"
					}),
					/* @__PURE__ */ k("path", {
						stroke: a,
						strokeWidth: "2",
						strokeDasharray: "4 2",
						d: "M11 4V28M53 4V28"
					})
				]
			}),
			/* @__PURE__ */ k("path", {
				fill: r,
				stroke: "#221c13",
				strokeWidth: "2.4",
				strokeLinejoin: "round",
				d: "M32 5L35.7 12.5L44 13.7L38 19.6L39.4 28L32 24L24.6 28L26 19.6L20 13.7L28.3 12.5Z"
			}),
			/* @__PURE__ */ k("path", {
				fill: "#fff",
				d: "M32 8L34.7 13.7L41 14.6L32 17L26.3 25.3L27.4 19L23 14.6L29.3 13.7Z"
			})
		]
	});
}, N = ({ size: e = 22 }) => /* @__PURE__ */ A("svg", {
	className: "battlepass-ticket-icon",
	width: e,
	height: Math.round(e * 16 / 22),
	viewBox: "0 0 22 16",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ k("path", {
		className: "battlepass-ticket-icon__body",
		d: "M2.5 1.5h17a1 1 0 0 1 1 1v3a2.5 2.5 0 0 0 0 5v3a1 1 0 0 1-1 1h-17a1 1 0 0 1-1-1v-3a2.5 2.5 0 0 0 0-5v-3a1 1 0 0 1 1-1z"
	}), /* @__PURE__ */ k("path", {
		className: "battlepass-ticket-icon__star",
		d: "M11 4.2l1.15 2.35 2.6.38-1.88 1.83.44 2.59L11 10.13l-2.31 1.22.44-2.59-1.88-1.83 2.6-.38z"
	})]
}), ee = () => /* @__PURE__ */ A("svg", {
	className: "battlepass-ticket__shape",
	width: "92",
	height: "56",
	viewBox: "0 0 92 56",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ k("path", {
			className: "battlepass-ticket__body",
			d: "M8 2h76a6 6 0 0 1 6 6v13a7 7 0 0 0 0 14v13a6 6 0 0 1-6 6H8a6 6 0 0 1-6-6V35a7 7 0 0 0 0-14V8a6 6 0 0 1 6-6z"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-ticket__shine",
			d: "M9 5h74a4 4 0 0 1 4 4v10.2a9.6 9.6 0 0 0-2.6 8.8H7.6A9.6 9.6 0 0 0 5 19.2V9a4 4 0 0 1 4-4z"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-ticket__stitch",
			d: "M12 9.5h68M12 46.5h68"
		})
	]
}), te = ({ size: e = 40 }) => /* @__PURE__ */ A("svg", {
	className: "battlepass-emblem__shape",
	width: e,
	height: e * 44 / 40,
	viewBox: "0 0 40 44",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ k("path", {
			className: "battlepass-emblem__body",
			d: "M20 2l17 9.5v21L20 42 3 32.5v-21z"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-emblem__shine",
			d: "M20 5.4l14 7.9V22H6v-8.7z"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-emblem__rim",
			d: "M20 5.4l14 7.9v17.4l-14 7.9-14-7.9V13.3z"
		})
	]
}), P = () => /* @__PURE__ */ A("svg", {
	className: "battlepass-tick",
	width: "40",
	height: "40",
	viewBox: "0 0 40 40",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ k("path", {
		className: "battlepass-tick__edge",
		d: "M9 21l8 8 14-17"
	}), /* @__PURE__ */ k("path", {
		className: "battlepass-tick__fill",
		d: "M9 21l8 8 14-17"
	})]
}), F = () => /* @__PURE__ */ A("svg", {
	className: "battlepass-padlock",
	width: "18",
	height: "20",
	viewBox: "0 0 18 20",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ k("path", {
			className: "battlepass-padlock__edge",
			d: "M5 9V7a4 4 0 0 1 8 0v2"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-padlock__shackle",
			d: "M5 9V7a4 4 0 0 1 8 0v2"
		}),
		/* @__PURE__ */ k("rect", {
			className: "battlepass-padlock__body",
			x: "2",
			y: "9",
			width: "14",
			height: "10",
			rx: "2"
		}),
		/* @__PURE__ */ k("path", {
			className: "battlepass-padlock__hole",
			d: "M8 12h2v4H8z"
		})
	]
}), I = () => /* @__PURE__ */ A("svg", {
	className: "battlepass-icon",
	width: "12",
	height: "12",
	viewBox: "0 0 12 12",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ k("circle", {
		cx: "6",
		cy: "6",
		r: "4.75",
		fill: "none",
		stroke: "currentColor",
		strokeWidth: "1.5"
	}), /* @__PURE__ */ k("path", {
		d: "M6 3.5V6l1.75 1.25",
		fill: "none",
		stroke: "currentColor",
		strokeWidth: "1.5",
		strokeLinecap: "round"
	})]
}), L = (e) => e + e % 2, R = ({ children: e }) => {
	let t = C(null);
	return S(() => {
		let e = t.current, n = e?.firstElementChild;
		if (!e || !(n instanceof HTMLElement)) return;
		let r = () => {
			e.style.width = `${L(n.offsetWidth)}px`, e.style.height = `${L(n.offsetHeight)}px`;
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, []), /* @__PURE__ */ k("div", {
		className: "battlepass-pixel-box",
		ref: t,
		children: e
	});
}, z = 40, B = 3, V = (e, t, n = B) => t ? Math.max(1, Math.min(n, Math.floor(t.width / e.width), Math.floor(t.height / e.height))) : 1, ne = () => {
	let e = C(null), [t, n] = w(null);
	return S(() => {
		let t = e.current;
		if (!t) return;
		let r = () => n((e) => e?.width === t.clientWidth && e.height === t.clientHeight ? e : {
			width: t.clientWidth,
			height: t.clientHeight
		}), i = new ResizeObserver(r);
		return r(), i.observe(t), () => i.disconnect();
	}, []), [e, t];
}, re = [
	"whole",
	"smaller",
	"cut"
], ie = (e) => {
	let t = C(null), [n, r] = w("whole");
	return S(() => {
		let e = t.current;
		if (!e) return;
		let n = !1, i = () => {
			if (n) return;
			let t = re.find((t) => (e.dataset.fit = t, t === "cut" || e.scrollHeight <= e.clientHeight + 1));
			r(t);
		}, a = new ResizeObserver(i);
		return i(), a.observe(e), document.fonts?.ready.then(i), () => {
			n = !0, a.disconnect();
		};
	}, [e]), [t, n];
}, H = ({ src: e, room: t = null, maxScale: n }) => {
	let [r, i] = w(null), a = r?.src === e ? r : null, o = a ? V(a, t, n) : 1;
	return e ? /* @__PURE__ */ k(R, { children: /* @__PURE__ */ k("img", {
		src: e,
		alt: "",
		draggable: !1,
		onLoad: (t) => i({
			src: e,
			width: t.currentTarget.naturalWidth,
			height: t.currentTarget.naturalHeight
		}),
		style: a ? {
			width: a.width * o,
			height: a.height * o
		} : { visibility: "hidden" }
	}) }) : null;
}, U = (e, t) => {
	let n = u[t.kind], r = t.amount.toLocaleString();
	if (n !== void 0) return e.text("battlepass.reward.currency", {
		amount: r,
		name: e.gameData.currency(n).name
	});
	if (t.kind === "Badge") return e.gameData.badge(t.badge).name || t.badge;
	let i = e.gameData.furni(t.furniClientId, t.wallFurni ? "wall" : "floor")?.name || e.text("battlepass.reward.unknown_furni");
	return t.amount > 1 ? e.text("battlepass.reward.furni", {
		amount: r,
		name: i
	}) : i;
}, ae = ({ volt: e, reward: t, small: n, claimed: r, air: i }) => {
	let [s, c] = ne(), l = u[t.kind], d = t.amount.toLocaleString(), f = U(e, t), p, m, h = l !== void 0;
	l === void 0 ? t.kind === "Badge" ? (p = /* @__PURE__ */ k(R, { children: /* @__PURE__ */ k(o, {
		code: t.badge,
		scale: i ? 1 : V({
			width: z,
			height: z
		}, c)
	}) }), m = i ? f : e.text("battlepass.reward.badge")) : (p = i ? /* @__PURE__ */ k(a, {
		typeId: t.furniClientId,
		kind: t.wallFurni ? "wall" : "floor"
	}) : /* @__PURE__ */ k(H, {
		src: e.gameData.furni(t.furniClientId, t.wallFurni ? "wall" : "floor")?.iconUrl ?? "",
		room: c
	}), m = f) : (p = /* @__PURE__ */ k(H, {
		src: i ? e.asset(`img/${t.kind}.png`) : e.gameData.currency(l).iconUrl,
		room: c,
		maxScale: i ? 2 : void 0
	}), m = i ? f : d), n && !i && (h = t.kind !== "Badge", m = h ? d : "");
	let [g, _] = ie(m), [v, y] = w(!1), b = () => y(!1);
	return /* @__PURE__ */ A("div", {
		className: "battlepass-reward",
		"data-kind": t.kind,
		"data-small": n || void 0,
		"data-held": v || void 0,
		title: f,
		onPointerDown: (e) => y(e.pointerType === "touch"),
		onPointerUp: b,
		onPointerCancel: b,
		onPointerLeave: b,
		children: [
			/* @__PURE__ */ k("div", {
				className: "battlepass-reward__picture",
				ref: s,
				children: /* @__PURE__ */ A("div", {
					className: "battlepass-reward__art",
					children: [p, r && /* @__PURE__ */ k("div", {
						className: "battlepass-card__claimed",
						children: /* @__PURE__ */ k(P, {})
					})]
				})
			}),
			/* @__PURE__ */ k("div", {
				className: "battlepass-reward__label",
				"data-amount": h || void 0,
				"data-fit": _,
				ref: g,
				children: m
			}),
			_ === "cut" && /* @__PURE__ */ k("div", {
				className: "battlepass-reward__full",
				"aria-hidden": !0,
				children: m
			})
		]
	});
}, oe = () => !document.head.querySelector("link[data-volt-theme]"), W = (e) => {
	let t = new MutationObserver(e);
	return t.observe(document.head, { childList: !0 }), () => t.disconnect();
}, G = () => T(W, oe), K = ({ value: e, max: t }) => /* @__PURE__ */ k("div", {
	className: "battlepass-xp",
	children: /* @__PURE__ */ k("div", {
		className: "battlepass-xp__fill",
		style: { width: `${Math.min(100, Math.max(0, e / Math.max(1, t) * 100))}%` }
	})
}), q = {
	width: 100,
	gap: 8,
	max: 7
}, J = {
	width: 124,
	gap: 0,
	max: 5
}, Y = 100, se = 172, ce = (e) => (window.addEventListener("resize", e), () => window.removeEventListener("resize", e)), le = ({ width: e, gap: t, max: n }) => T(ce, () => Math.max(2, Math.min(n, Math.floor((window.innerWidth - se + t) / (e + t))))), ue = 2, X = ({ volt: e, price: t }) => /* @__PURE__ */ A("div", {
	className: "battlepass-price",
	title: e.text("battlepass.price", {
		amount: t.amount.toLocaleString(),
		currency: e.gameData.currency(t.currency).name
	}),
	children: [/* @__PURE__ */ k(H, { src: e.gameData.currency(t.currency).iconUrl }), /* @__PURE__ */ k("div", { children: t.amount.toLocaleString() })]
}), de = ({ volt: e, endsAt: t }) => {
	let [n, r] = w(() => Date.now());
	x(() => {
		let t = e.timers.every(3e4, () => r(Date.now()));
		return () => t.cancel();
	}, [e]);
	let i = v(t, n);
	if (!i) return null;
	let { days: a, hours: o, minutes: s } = i, c = e.text(a > 0 ? "battlepass.time.days" : o > 0 ? "battlepass.time.hours" : "battlepass.time.minutes", {
		days: a,
		hours: o,
		minutes: s
	}), l = i.isOver ? e.text("battlepass.season_over") : e.text("battlepass.ends_in", { time: c });
	return /* @__PURE__ */ A("div", {
		className: "battlepass-season__ends",
		children: [/* @__PURE__ */ k(I, {}), /* @__PURE__ */ k("div", { children: l })]
	});
}, fe = ({ air: e, volt: t, season: n, state: i, isBusy: a, buyGoldPass: o, buyLevel: s }) => {
	let c = h(n, i.xp), l = !i.goldPass && n.goldPass.amount > 0, u = t.text("battlepass.tier", { level: i.level }), d = c.next ? t.text(e ? "battlepass.remaining" : "battlepass.next_tier", {
		xp: (c.max - c.value).toLocaleString(),
		level: c.next.level
	}) : t.text("battlepass.last_tier");
	return /* @__PURE__ */ A("div", {
		className: "battlepass-header",
		children: [
			/* @__PURE__ */ A("div", {
				className: "battlepass-season",
				children: [
					e && /* @__PURE__ */ A("div", {
						className: "battlepass-scenery",
						"aria-hidden": "true",
						children: [
							/* @__PURE__ */ k("img", {
								src: t.asset("img/prizes-background.png"),
								className: "battlepass-skyline",
								alt: ""
							}),
							/* @__PURE__ */ k("img", {
								src: t.asset("img/prizes-background-stars.png"),
								className: "battlepass-stars",
								alt: ""
							}),
							/* @__PURE__ */ k("img", {
								src: t.asset("img/frank-tips.png"),
								className: "battlepass-frank",
								alt: ""
							}),
							/* @__PURE__ */ k("img", {
								src: t.asset("img/reward-gift.png"),
								className: "battlepass-present",
								alt: ""
							}),
							/* @__PURE__ */ k("img", {
								src: t.asset("img/reward-gift-premium.png"),
								className: "battlepass-present-gold",
								alt: ""
							})
						]
					}),
					/* @__PURE__ */ k("div", {
						className: "battlepass-season__name",
						children: n.name
					}),
					/* @__PURE__ */ k(de, {
						volt: t,
						endsAt: n.endsAt
					})
				]
			}),
			/* @__PURE__ */ A("div", {
				className: "battlepass-level",
				children: [e ? /* @__PURE__ */ A("div", {
					className: "battlepass-tier",
					children: [/* @__PURE__ */ k(M, {
						track: i.goldPass ? "Gold" : "Free",
						width: 32
					}), u]
				}) : /* @__PURE__ */ A("div", {
					className: "battlepass-emblem",
					"data-gold": i.goldPass || void 0,
					"data-wide": i.level > 99 || void 0,
					title: u,
					children: [
						/* @__PURE__ */ k("div", { className: "battlepass-plate" }),
						/* @__PURE__ */ k(te, {}),
						/* @__PURE__ */ k("div", {
							className: "battlepass-emblem__level",
							children: i.level
						})
					]
				}), /* @__PURE__ */ A("div", {
					className: "battlepass-level__bar",
					children: [/* @__PURE__ */ A("div", {
						className: "battlepass-level__caption",
						children: [/* @__PURE__ */ k("div", { children: d }), /* @__PURE__ */ k("div", {
							className: "battlepass-level__xp",
							children: c.next ? t.text("battlepass.progress", {
								xp: c.value.toLocaleString(),
								next: c.max.toLocaleString()
							}) : t.text("battlepass.max_level", { xp: i.xp.toLocaleString() })
						})]
					}), /* @__PURE__ */ k(K, {
						value: c.value,
						max: c.max
					})]
				})]
			}),
			n.level.amount > 0 && g(n, i) && /* @__PURE__ */ A(O, { children: [/* @__PURE__ */ k("div", { className: "battlepass-divider" }), /* @__PURE__ */ A("div", {
				className: "battlepass-buy",
				children: [/* @__PURE__ */ k(r, {
					variant: l ? "secondary" : "primary",
					disabled: a,
					onClick: s,
					children: t.text("battlepass.level_up")
				}), /* @__PURE__ */ k(X, {
					volt: t,
					price: n.level
				})]
			})] }),
			/* @__PURE__ */ k("div", { className: "battlepass-divider" }),
			/* @__PURE__ */ A("div", {
				className: "battlepass-gold",
				"data-active": i.goldPass || void 0,
				children: [/* @__PURE__ */ k(N, { size: 33 }), i.goldPass ? /* @__PURE__ */ A("div", {
					className: "battlepass-gold__active",
					children: [/* @__PURE__ */ k("div", { className: "battlepass-plate" }), /* @__PURE__ */ k("div", {
						className: "battlepass-gold__text",
						children: t.text("battlepass.gold.active")
					})]
				}) : l ? /* @__PURE__ */ A("div", {
					className: "battlepass-buy",
					children: [/* @__PURE__ */ k(r, {
						variant: "primary",
						disabled: a,
						onClick: () => o(),
						children: t.text("battlepass.gold.get")
					}), /* @__PURE__ */ k(X, {
						volt: t,
						price: n.goldPass
					})]
				}) : /* @__PURE__ */ k("div", {
					className: "battlepass-gold__none",
					children: t.text("battlepass.gold.none")
				})]
			})
		]
	});
}, pe = ({ volt: e, rewards: t }) => /* @__PURE__ */ k("div", {
	className: "battlepass-reward",
	"data-small": !0,
	title: t.map((t) => U(e, t)).join("\n"),
	children: /* @__PURE__ */ k("div", {
		className: "battlepass-reward__picture",
		children: /* @__PURE__ */ k("div", {
			className: "battlepass-reward__more",
			children: /* @__PURE__ */ A("div", { children: ["+", t.length] })
		})
	})
}), me = (e) => {
	let t = C(null);
	return S(() => {
		let n = t.current, r = e ? n?.querySelector(e) : null;
		if (!n || !r) return;
		let i = () => {
			n.style.paddingRight = "";
			let e = n.clientWidth - r.getBoundingClientRect().width, t = e - 2 * Math.floor(e / 2);
			n.style.paddingRight = t > .01 ? `${t}px` : "";
		}, a = new ResizeObserver(i);
		return i(), a.observe(r), a.observe(n, { box: "border-box" }), () => {
			a.disconnect(), n.style.paddingRight = "";
		};
	}, [e]), t;
}, he = {
	later: null,
	ready: "[data-volt-part=\"button\"]",
	claimed: null,
	locked: ".battlepass-card__status",
	empty: null
}, Z = ({ air: e, volt: t, tier: n, track: i, state: a, waiting: o, claim: s, buyGoldPass: c }) => {
	let l = p(n, i, a), u = me(he[l]), d = e && n.level === a.level || void 0;
	if (l === "empty") return /* @__PURE__ */ k("div", {
		className: "battlepass-card",
		"data-track": i,
		"data-current": d,
		"data-state": "empty"
	});
	let m = f(n, i), h = m.length > ue ? m.slice(0, 1) : m, g = m.slice(h.length), _ = o === `${i}:${n.level}`, v = l === "later" ? t.text("battlepass.tier.xp", { xp: n.xpNeeded.toLocaleString() }) : t.text(`battlepass.${l === "ready" ? "claim" : l}`), y = l === "ready" ? () => s(n.level, i) : l === "locked" ? () => c(!0) : void 0;
	return /* @__PURE__ */ A("button", {
		type: "button",
		className: "battlepass-card",
		"data-track": i,
		"data-state": l,
		"aria-label": e ? [
			t.text("battlepass.tier", { level: n.level }),
			...m.map((e) => U(t, e)),
			v
		].join(", ") : void 0,
		"data-current": d,
		"data-reached": n.xpNeeded <= a.xp || void 0,
		"data-waiting": _ || void 0,
		disabled: !y || o !== null,
		onClick: y,
		children: [/* @__PURE__ */ A("div", {
			className: "battlepass-card__rewards",
			"data-count": h.length + +(g.length > 0),
			children: [h.map((n, r) => /* @__PURE__ */ k(ae, {
				volt: t,
				reward: n,
				small: m.length > 1,
				claimed: !e && l === "claimed",
				air: e
			}, r)), g.length > 0 && /* @__PURE__ */ k(pe, {
				volt: t,
				rewards: g
			})]
		}), /* @__PURE__ */ k("div", {
			className: "battlepass-card__footer",
			ref: u,
			children: l === "ready" ? /* @__PURE__ */ k(r, {
				variant: "secondary",
				disabled: o !== null,
				children: v
			}) : e ? /* @__PURE__ */ k("div", {
				title: v,
				children: k(l === "claimed" ? P : F, {})
			}) : l === "locked" ? /* @__PURE__ */ A("div", {
				className: "battlepass-card__status",
				children: [/* @__PURE__ */ k("div", {
					className: "battlepass-card__locked",
					children: /* @__PURE__ */ k(F, {})
				}), /* @__PURE__ */ k("div", { children: v })]
			}) : /* @__PURE__ */ k("div", { children: v })
		})]
	});
}, Q = ({ track: e, text: t, air: n, active: r }) => n ? /* @__PURE__ */ A("div", {
	className: "battlepass-label",
	"data-track": e,
	children: [
		/* @__PURE__ */ k(M, {
			track: e,
			width: 64
		}),
		t,
		r && /* @__PURE__ */ A("div", {
			className: "battlepass-active",
			children: [/* @__PURE__ */ k(P, {}), r]
		})
	]
}) : /* @__PURE__ */ k("div", {
	className: "battlepass-label",
	"data-track": e,
	children: /* @__PURE__ */ A("div", {
		className: "battlepass-ticket",
		children: [
			/* @__PURE__ */ k("div", { className: "battlepass-plate" }),
			/* @__PURE__ */ k(ee, {}),
			/* @__PURE__ */ k("div", {
				className: "battlepass-ticket__text",
				children: t
			})
		]
	})
}), $ = ({ air: e, side: t, disabled: n, label: i, onClick: a }) => /* @__PURE__ */ k("button", {
	type: "button",
	className: e ? "battlepass-page" : "battlepass-arrow",
	"data-side": t,
	disabled: n,
	onClick: a,
	"aria-label": i,
	title: i,
	children: e ? /* @__PURE__ */ k(r, {
		variant: "secondary",
		disabled: n,
		children: t === "left" ? "<" : ">"
	}) : /* @__PURE__ */ k("svg", {
		width: "10",
		height: "10",
		viewBox: "0 0 10 10",
		"aria-hidden": "true",
		children: /* @__PURE__ */ k("path", {
			d: t === "left" ? "M6.5 1.5L3 5l3.5 3.5" : "M3.5 1.5L7 5 3.5 8.5",
			fill: "none",
			stroke: "currentColor",
			strokeWidth: "1.75",
			strokeLinecap: "round",
			strokeLinejoin: "round"
		})
	})
}), ge = ({ air: e, visibleColumns: t, volt: n, season: r, state: i, waiting: a, claim: o, buyGoldPass: s }) => {
	let c = C(null), l = C(null), { gap: u, width: d } = e ? J : q, [{ column: f, labels: m }, h] = w({
		column: d,
		labels: Y
	}), [g, v] = w({
		left: !1,
		right: !1
	}), y = () => {
		let e = c.current;
		e && v({
			left: e.scrollLeft > 1,
			right: e.scrollLeft + e.clientWidth < e.scrollWidth - 1
		});
	}, b = (e) => c.current?.scrollBy({
		left: e * (t - 1) * (f + u),
		behavior: "smooth"
	}), [T] = w(() => {
		let n = e ? r.tiers.findIndex((e) => e.level === i.level) : Math.min(i.level, r.tiers.length - 1), a = Math.floor(t / 2), o = r.tiers.findIndex((e) => p(e, "Free", i) === "ready" || p(e, "Gold", i) === "ready");
		return Math.max(0, o === -1 ? n - a : Math.max(Math.min(o, n - a), n - t + 1));
	}), E = C(T);
	return S(() => {
		c.current && (c.current.scrollLeft = E.current * (f + u)), y();
	}, [
		f,
		u,
		r.tiers.length
	]), S(() => {
		let n = l.current;
		if (!n) return;
		let r = () => {
			let r = n.clientWidth - Y - u - u * (t - 1), i = Math.max(e ? 88 : d, Math.floor(r / t / 2) * 2);
			h({
				column: i,
				labels: Y + Math.max(0, r - i * t)
			}), y();
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, [
		t,
		e,
		d,
		u
	]), x(() => {
		let e = c.current;
		if (!e) return;
		let t = (t) => {
			Math.abs(t.deltaY) <= Math.abs(t.deltaX) || (t.preventDefault(), e.scrollLeft += t.deltaY);
		};
		return e.addEventListener("wheel", t, { passive: !1 }), () => e.removeEventListener("wheel", t);
	}, []), /* @__PURE__ */ A("div", {
		className: "battlepass-tracks",
		ref: l,
		style: {
			"--bp-visible": t,
			"--battlepass-width": `${d}px`,
			"--bp-gap": `${u}px`,
			"--bp-column": `${f}px`,
			"--battlepass-labels": `${m}px`
		},
		children: [/* @__PURE__ */ A("div", {
			className: "battlepass-labels",
			children: [
				/* @__PURE__ */ k(Q, {
					air: e,
					active: i.goldPass ? n.text("battlepass.active") : void 0,
					track: "Gold",
					text: n.text("battlepass.track.gold")
				}),
				/* @__PURE__ */ A("div", {
					className: "battlepass-labels__arrows",
					children: [/* @__PURE__ */ k($, {
						air: e,
						side: "left",
						disabled: !g.left,
						label: n.text("battlepass.scroll.back"),
						onClick: () => b(-1)
					}), /* @__PURE__ */ k($, {
						air: e,
						side: "right",
						disabled: !g.right,
						label: n.text("battlepass.scroll.next"),
						onClick: () => b(1)
					})]
				}),
				/* @__PURE__ */ k(Q, {
					air: e,
					track: "Free",
					text: n.text("battlepass.track.free")
				})
			]
		}), /* @__PURE__ */ k("div", {
			className: "battlepass-scroller",
			ref: c,
			onScroll: () => {
				c.current && (E.current = Math.round(c.current.scrollLeft / (f + u))), y();
			},
			children: /* @__PURE__ */ A("div", {
				className: "battlepass-grid",
				style: { "--battlepass-tiers": r.tiers.length },
				children: [
					r.tiers.map((t) => /* @__PURE__ */ k(Z, {
						air: e,
						volt: n,
						tier: t,
						track: "Gold",
						state: i,
						waiting: a,
						claim: o,
						buyGoldPass: s
					}, `gold-${t.level}`)),
					!e && /* @__PURE__ */ k("div", {
						className: "battlepass-line",
						children: /* @__PURE__ */ k("div", {
							className: "battlepass-line__fill",
							style: { width: _(r, i.xp, f, u) }
						})
					}),
					r.tiers.map((t, r) => /* @__PURE__ */ k("div", {
						className: "battlepass-point",
						style: { gridColumn: r + 1 },
						"data-reached": t.xpNeeded <= i.xp || void 0,
						"data-current": t.level === i.level || void 0,
						title: n.text("battlepass.tier.xp", { xp: t.xpNeeded.toLocaleString() }),
						"data-wide": t.level > 99 || void 0,
						children: /* @__PURE__ */ k("div", { children: e ? n.text("battlepass.tier", { level: t.level }) : t.level })
					}, `point-${t.level}`)),
					r.tiers.map((t) => /* @__PURE__ */ k(Z, {
						air: e,
						volt: n,
						tier: t,
						track: "Free",
						state: i,
						waiting: a,
						claim: o,
						buyGoldPass: s
					}, `free-${t.level}`))
				]
			})
		})]
	});
}, _e = ({ volt: e, season: t, pass: r, busy: a, claim: o, buyGoldPass: s, buyLevel: c }) => {
	let l = G(), u = le(l ? J : q), d = t.use(), f = r.use(), p = a.use(), m = e.text("battlepass.title");
	return !d || !f || d.id > 0 && f.seasonId !== d.id ? /* @__PURE__ */ k(n, {
		title: m,
		width: 420,
		children: /* @__PURE__ */ k(i, {})
	}) : d.id <= 0 ? /* @__PURE__ */ k(n, {
		title: m,
		width: 420,
		children: /* @__PURE__ */ A("div", {
			className: "battlepass",
			"data-empty": !0,
			children: [/* @__PURE__ */ k(N, { size: 44 }), /* @__PURE__ */ k("div", { children: e.text("battlepass.no_season") })]
		})
	}) : /* @__PURE__ */ k(n, {
		title: m,
		children: /* @__PURE__ */ A("div", {
			className: l ? "battlepass battlepass--air" : "battlepass",
			children: [/* @__PURE__ */ k(fe, {
				air: l,
				volt: e,
				season: d,
				state: f,
				isBusy: p !== null,
				buyGoldPass: s,
				buyLevel: c
			}), /* @__PURE__ */ k(ge, {
				air: l,
				visibleColumns: u,
				volt: e,
				season: d,
				state: f,
				waiting: p,
				claim: o,
				buyGoldPass: s
			}, `${d.id}:${l ? u : "themed"}`)]
		})
	});
}, ve = ({ volt: e, season: t, pass: n }) => {
	let r = t.use(), i = n.use(), a = G();
	if (!r || !d(r, i)) return null;
	let o = h(r, i.xp), s = e.text("battlepass.title");
	return /* @__PURE__ */ A("button", {
		type: "button",
		className: a ? "battlepass-purse battlepass-purse--air" : "battlepass-purse",
		"data-gold": i.goldPass || void 0,
		title: s,
		onClick: () => e.windows.open("battlepass.main"),
		children: [a ? /* @__PURE__ */ A(O, { children: [/* @__PURE__ */ k(M, {
			track: i.goldPass ? "Gold" : "Free",
			width: 32
		}), /* @__PURE__ */ A("div", {
			className: "battlepass-purse__caption",
			children: [/* @__PURE__ */ k("div", { children: s }), /* @__PURE__ */ k("div", {
				className: "battlepass-purse__tier",
				children: e.text("battlepass.tier", { level: i.level })
			})]
		})] }) : /* @__PURE__ */ A(O, { children: [/* @__PURE__ */ k(N, {}), /* @__PURE__ */ k("div", {
			className: "battlepass-purse__level",
			children: e.text("battlepass.purse", { level: i.level })
		})] }), /* @__PURE__ */ k("div", {
			className: "battlepass-purse__bar",
			children: /* @__PURE__ */ k(K, {
				value: o.value,
				max: o.max
			})
		})]
	});
}, ye = e({ activate(e) {
	let t = e.store(null), n = e.store(null), r = e.store(null), i = e.text("battlepass.title"), a = e.toolbar.add({
		id: "battlepass.button",
		icon: e.asset("img/icon.png"),
		label: "battlepass.title",
		onClick: () => e.windows.toggle("battlepass.main")
	}), o = () => {
		let e = t.get(), r = n.get();
		a.setBadge(e && d(e, r) ? m(e, r) : 0);
	}, s = async (t) => {
		let n = `battlepass.error.${t}`, r = e.text(n);
		await e.dialogs.alert({
			title: i,
			message: r === n ? e.text("battlepass.error.other") : r
		});
	}, c = async (t, n) => {
		if (r.get() === null) {
			r.set(t);
			try {
				let t = await n();
				t.ok ? e.sounds.play("credits") : await s(t.error ?? "other");
			} catch {
				await s("no_answer");
			} finally {
				r.set(null);
			}
		}
	}, u = (t, n) => c(`${n}:${t}`, () => e.messages.request(l.claim, {
		level: t,
		track: n
	})), f = (t) => e.text("battlepass.price", {
		amount: t.amount.toLocaleString(),
		currency: e.gameData.currency(t.currency).name
	}), p = async (i, a, o) => {
		if (r.get() !== null) return !1;
		let c = t.get()?.id;
		r.set(i);
		try {
			if (!await e.dialogs.confirm({
				...a,
				confirmText: e.text("battlepass.buy")
			})) return !1;
			let r = t.get(), i = r?.id !== c || !d(r, n.get()) ? "season_over" : o();
			return i && await s(i), !i;
		} finally {
			r.set(null);
		}
	}, h = async (a = !1) => {
		let o = t.get()?.goldPass;
		if (!o || r.get() !== null) return;
		if (o.amount <= 0) {
			await e.dialogs.alert({
				title: i,
				message: e.text("battlepass.gold.not_sold")
			});
			return;
		}
		let s = e.text(a ? "battlepass.gold.offer" : "battlepass.gold.confirm", { price: f(o) });
		await p("gold-pass", {
			title: e.text("battlepass.gold.title"),
			message: s
		}, () => n.get()?.goldPass ? "already_active" : null) && await c("gold-pass", () => e.messages.request(l.buyGoldPass, { price: o }));
	}, _ = (e) => {
		let r = t.get(), i = n.get();
		return !r || !i ? "season_over" : i.level >= e ? "already_reached" : g(r, i)?.level === e ? null : "unknown_tier";
	}, v = async () => {
		let i = t.get(), a = n.get(), o = i?.level, s = i && a ? g(i, a) : null;
		if (!o || o.amount <= 0 || !s || r.get() !== null) return;
		let u = s.level, d = e.text("battlepass.level.confirm", {
			level: u,
			price: f(o)
		});
		await p("level", {
			title: e.text("battlepass.level_up"),
			message: d
		}, () => _(u)) && await c("level", () => e.messages.request(l.buyLevel, {
			level: u,
			price: o
		}));
	};
	e.messages.on(l.season, (e) => {
		t.set(e), o();
	}), e.messages.on(l.state, (t) => {
		let r = n.get(), i = r?.seasonId === t.seasonId;
		n.set(t), o(), i && t.goldPass && !r.goldPass ? e.notifications.bubble({
			message: e.text("battlepass.gold.received"),
			image: e.asset("img/tier.png"),
			link: "battlepass/open"
		}) : i && t.level > r.level && e.notifications.bubble({
			message: e.text("battlepass.tier_reached", { level: t.level }),
			image: e.asset("img/tier.png"),
			link: "battlepass/open"
		});
	}), e.windows.register("battlepass.main", () => /* @__PURE__ */ k(_e, {
		volt: e,
		season: t,
		pass: n,
		busy: r,
		claim: u,
		buyGoldPass: h,
		buyLevel: v
	})), e.screen.add({
		id: "battlepass.purse",
		place: "purse",
		component: () => /* @__PURE__ */ k(ve, {
			volt: e,
			season: t,
			pass: n
		})
	}), e.links.register("battlepass/open", () => e.windows.open("battlepass.main")), e.chat.registerCommand(":battlepass-claim", (e) => {
		let t = Number(e[0]);
		if (Number.isInteger(t) && t > 0) return u(t, e[1]?.toLowerCase() === "gold" ? "Gold" : "Free");
	});
} });
export { ye as default };
