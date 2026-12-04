// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("LoadingSpinner"), a = /* @__PURE__ */ t("BadgeImage"), o = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = ((e) => Object.freeze({ ...e }))({
	season: o("battlepass.season"),
	state: o("battlepass.state"),
	buyGoldPass: s("battlepass.buy_gold_pass"),
	buyLevel: s("battlepass.buy_level"),
	claim: s("battlepass.claim")
}), l = {
	Credits: -1,
	Duckets: 0,
	Diamonds: 5
}, u = (e, t) => !!e && e.id > 0 && t?.seasonId === e.id, d = (e, t) => t === "Gold" ? e.gold : e.free, f = (e, t, n) => d(e, t).length ? (t === "Gold" ? n.goldClaimed : n.freeClaimed).includes(e.level) ? "claimed" : t === "Gold" && !n.goldPass ? "locked" : e.xpNeeded <= n.xp ? "ready" : "later" : "empty", p = (e, t) => e.tiers.reduce((e, n) => e + +(f(n, "Free", t) === "ready") + +(f(n, "Gold", t) === "ready"), 0), m = (e, t) => {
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
}, h = (e, t) => e.tiers.find((e) => e.level > t.level) ?? null, g = (e, t, n, r) => {
	let i = e.tiers, a = (e) => e * (n + r) + n / 2, o = i.findIndex((e) => e.xpNeeded > t);
	if (o === -1) return i.length ? a(i.length - 1) : 0;
	let s = o === 0 ? 0 : i[o - 1].xpNeeded, c = Math.min(1, Math.max(0, (t - s) / Math.max(1, i[o].xpNeeded - s)));
	return o === 0 ? c * a(0) : a(o - 1) + c * (n + r);
}, _ = (e, t) => {
	let n = Date.parse(e) - t;
	if (Number.isNaN(n)) return null;
	let r = Math.floor(Math.max(0, n) / 36e5);
	return {
		days: Math.floor(r / 24),
		hours: r % 24,
		minutes: Math.ceil(Math.max(0, n) / 6e4),
		isOver: n <= 0
	};
}, v = globalThis.__voltSharedModules.react, y = (e, t) => e[t], b = /* @__PURE__ */ y(v, "useEffect"), x = /* @__PURE__ */ y(v, "useLayoutEffect"), S = /* @__PURE__ */ y(v, "useRef"), C = /* @__PURE__ */ y(v, "useState"), w = globalThis.__voltSharedModules["react/jsx-runtime"], T = (e, t) => e[t], E = /* @__PURE__ */ T(w, "Fragment"), D = /* @__PURE__ */ T(w, "jsx"), O = /* @__PURE__ */ T(w, "jsxs"), k = ({ size: e = 22 }) => /* @__PURE__ */ O("svg", {
	className: "battlepass-ticket-icon",
	width: e,
	height: Math.round(e * 16 / 22),
	viewBox: "0 0 22 16",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ D("path", {
		className: "battlepass-ticket-icon__body",
		d: "M2.5 1.5h17a1 1 0 0 1 1 1v3a2.5 2.5 0 0 0 0 5v3a1 1 0 0 1-1 1h-17a1 1 0 0 1-1-1v-3a2.5 2.5 0 0 0 0-5v-3a1 1 0 0 1 1-1z"
	}), /* @__PURE__ */ D("path", {
		className: "battlepass-ticket-icon__star",
		d: "M11 4.2l1.15 2.35 2.6.38-1.88 1.83.44 2.59L11 10.13l-2.31 1.22.44-2.59-1.88-1.83 2.6-.38z"
	})]
}), ee = () => /* @__PURE__ */ O("svg", {
	className: "battlepass-ticket__shape",
	width: "92",
	height: "56",
	viewBox: "0 0 92 56",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ D("path", {
			className: "battlepass-ticket__body",
			d: "M8 2h76a6 6 0 0 1 6 6v13a7 7 0 0 0 0 14v13a6 6 0 0 1-6 6H8a6 6 0 0 1-6-6V35a7 7 0 0 0 0-14V8a6 6 0 0 1 6-6z"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-ticket__shine",
			d: "M9 5h74a4 4 0 0 1 4 4v10.2a9.6 9.6 0 0 0-2.6 8.8H7.6A9.6 9.6 0 0 0 5 19.2V9a4 4 0 0 1 4-4z"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-ticket__stitch",
			d: "M12 9.5h68M12 46.5h68"
		})
	]
}), A = ({ size: e = 40 }) => /* @__PURE__ */ O("svg", {
	className: "battlepass-emblem__shape",
	width: e,
	height: e * 44 / 40,
	viewBox: "0 0 40 44",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ D("path", {
			className: "battlepass-emblem__body",
			d: "M20 2l17 9.5v21L20 42 3 32.5v-21z"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-emblem__shine",
			d: "M20 5.4l14 7.9V22H6v-8.7z"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-emblem__rim",
			d: "M20 5.4l14 7.9v17.4l-14 7.9-14-7.9V13.3z"
		})
	]
}), j = () => /* @__PURE__ */ O("svg", {
	className: "battlepass-tick",
	width: "40",
	height: "40",
	viewBox: "0 0 40 40",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ D("path", {
		className: "battlepass-tick__edge",
		d: "M9 21l8 8 14-17"
	}), /* @__PURE__ */ D("path", {
		className: "battlepass-tick__fill",
		d: "M9 21l8 8 14-17"
	})]
}), M = () => /* @__PURE__ */ O("svg", {
	className: "battlepass-padlock",
	width: "18",
	height: "20",
	viewBox: "0 0 18 20",
	"aria-hidden": "true",
	children: [
		/* @__PURE__ */ D("path", {
			className: "battlepass-padlock__edge",
			d: "M5 9V7a4 4 0 0 1 8 0v2"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-padlock__shackle",
			d: "M5 9V7a4 4 0 0 1 8 0v2"
		}),
		/* @__PURE__ */ D("rect", {
			className: "battlepass-padlock__body",
			x: "2",
			y: "9",
			width: "14",
			height: "10",
			rx: "2"
		}),
		/* @__PURE__ */ D("path", {
			className: "battlepass-padlock__hole",
			d: "M8 12h2v4H8z"
		})
	]
}), N = () => /* @__PURE__ */ O("svg", {
	className: "battlepass-icon",
	width: "12",
	height: "12",
	viewBox: "0 0 12 12",
	"aria-hidden": "true",
	children: [/* @__PURE__ */ D("circle", {
		cx: "6",
		cy: "6",
		r: "4.75",
		fill: "none",
		stroke: "currentColor",
		strokeWidth: "1.5"
	}), /* @__PURE__ */ D("path", {
		d: "M6 3.5V6l1.75 1.25",
		fill: "none",
		stroke: "currentColor",
		strokeWidth: "1.5",
		strokeLinecap: "round"
	})]
}), P = (e) => e + e % 2, F = ({ children: e }) => {
	let t = S(null);
	return x(() => {
		let e = t.current, n = e?.firstElementChild;
		if (!e || !(n instanceof HTMLElement)) return;
		let r = () => {
			e.style.width = `${P(n.offsetWidth)}px`, e.style.height = `${P(n.offsetHeight)}px`;
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, []), /* @__PURE__ */ D("div", {
		className: "battlepass-pixel-box",
		ref: t,
		children: e
	});
}, I = 40, te = 3, L = (e, t) => t ? Math.max(1, Math.min(te, Math.floor(t.width / e.width), Math.floor(t.height / e.height))) : 1, R = () => {
	let e = S(null), [t, n] = C(null);
	return x(() => {
		let t = e.current;
		if (!t) return;
		let r = () => n((e) => e?.width === t.clientWidth && e.height === t.clientHeight ? e : {
			width: t.clientWidth,
			height: t.clientHeight
		}), i = new ResizeObserver(r);
		return r(), i.observe(t), () => i.disconnect();
	}, []), [e, t];
}, z = [
	"whole",
	"smaller",
	"cut"
], ne = (e) => {
	let t = S(null), [n, r] = C("whole");
	return x(() => {
		let e = t.current;
		if (!e) return;
		let n = !1, i = () => {
			if (n) return;
			let t = z.find((t) => (e.dataset.fit = t, t === "cut" || e.scrollHeight <= e.clientHeight + 1));
			r(t);
		}, a = new ResizeObserver(i);
		return i(), a.observe(e), document.fonts?.ready.then(i), () => {
			n = !0, a.disconnect();
		};
	}, [e]), [t, n];
}, B = ({ src: e, room: t = null }) => {
	let [n, r] = C(null), i = n?.src === e ? n : null, a = i ? L(i, t) : 1;
	return e ? /* @__PURE__ */ D(F, { children: /* @__PURE__ */ D("img", {
		src: e,
		alt: "",
		draggable: !1,
		onLoad: (t) => r({
			src: e,
			width: t.currentTarget.naturalWidth,
			height: t.currentTarget.naturalHeight
		}),
		style: i ? {
			width: i.width * a,
			height: i.height * a
		} : { visibility: "hidden" }
	}) }) : null;
}, V = (e, t) => {
	let n = l[t.kind], r = t.amount.toLocaleString();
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
}, re = ({ volt: e, reward: t, small: n, claimed: r }) => {
	let [i, o] = R(), s = l[t.kind], c = t.amount.toLocaleString(), u = V(e, t), d, f, p = s !== void 0;
	s === void 0 ? t.kind === "Badge" ? (d = /* @__PURE__ */ D(F, { children: /* @__PURE__ */ D(a, {
		code: t.badge,
		scale: L({
			width: I,
			height: I
		}, o)
	}) }), f = e.text("battlepass.reward.badge")) : (d = /* @__PURE__ */ D(B, {
		src: e.gameData.furni(t.furniClientId, t.wallFurni ? "wall" : "floor")?.iconUrl ?? "",
		room: o
	}), f = u) : (d = /* @__PURE__ */ D(B, {
		src: e.gameData.currency(s).iconUrl,
		room: o
	}), f = c), n && (p = t.kind !== "Badge", f = p ? c : "");
	let [m, h] = ne(f), [g, _] = C(!1), v = () => _(!1);
	return /* @__PURE__ */ O("div", {
		className: "battlepass-reward",
		"data-kind": t.kind,
		"data-small": n || void 0,
		"data-held": g || void 0,
		title: u,
		onPointerDown: (e) => _(e.pointerType === "touch"),
		onPointerUp: v,
		onPointerCancel: v,
		onPointerLeave: v,
		children: [
			/* @__PURE__ */ D("div", {
				className: "battlepass-reward__picture",
				ref: i,
				children: /* @__PURE__ */ O("div", {
					className: "battlepass-reward__art",
					children: [d, r && /* @__PURE__ */ D("div", {
						className: "battlepass-card__claimed",
						children: /* @__PURE__ */ D(j, {})
					})]
				})
			}),
			/* @__PURE__ */ D("div", {
				className: "battlepass-reward__label",
				"data-amount": p || void 0,
				"data-fit": h,
				ref: m,
				children: f
			}),
			h === "cut" && /* @__PURE__ */ D("div", {
				className: "battlepass-reward__full",
				"aria-hidden": !0,
				children: f
			})
		]
	});
}, H = ({ value: e, max: t }) => /* @__PURE__ */ D("div", {
	className: "battlepass-xp",
	children: /* @__PURE__ */ D("div", {
		className: "battlepass-xp__fill",
		style: { width: `${Math.min(100, Math.max(0, e / Math.max(1, t) * 100))}%` }
	})
}), U = 100, W = 8, G = 100, K = 7, q = 172, J = () => Math.max(2, Math.min(K, Math.floor((window.innerWidth - q + W) / 108))), Y = () => {
	let [e, t] = C(J);
	return b(() => {
		let e = () => t(J());
		return window.addEventListener("resize", e), () => window.removeEventListener("resize", e);
	}, []), e;
}, ie = 2, X = ({ volt: e, price: t }) => /* @__PURE__ */ O("div", {
	className: "battlepass-price",
	title: e.text("battlepass.price", {
		amount: t.amount.toLocaleString(),
		currency: e.gameData.currency(t.currency).name
	}),
	children: [/* @__PURE__ */ D(B, { src: e.gameData.currency(t.currency).iconUrl }), /* @__PURE__ */ D("div", { children: t.amount.toLocaleString() })]
}), ae = ({ volt: e, endsAt: t }) => {
	let [n, r] = C(() => Date.now());
	b(() => {
		let t = e.timers.every(3e4, () => r(Date.now()));
		return () => t.cancel();
	}, [e]);
	let i = _(t, n);
	if (!i) return null;
	let { days: a, hours: o, minutes: s } = i, c = e.text(a > 0 ? "battlepass.time.days" : o > 0 ? "battlepass.time.hours" : "battlepass.time.minutes", {
		days: a,
		hours: o,
		minutes: s
	}), l = i.isOver ? e.text("battlepass.season_over") : e.text("battlepass.ends_in", { time: c });
	return /* @__PURE__ */ O("div", {
		className: "battlepass-season__ends",
		children: [/* @__PURE__ */ D(N, {}), /* @__PURE__ */ D("div", { children: l })]
	});
}, oe = ({ volt: e, season: t, state: n, isBusy: i, buyGoldPass: a, buyLevel: o }) => {
	let s = m(t, n.xp), c = !n.goldPass && t.goldPass.amount > 0;
	return /* @__PURE__ */ O("div", {
		className: "battlepass-header",
		children: [
			/* @__PURE__ */ O("div", {
				className: "battlepass-season",
				children: [/* @__PURE__ */ D("div", {
					className: "battlepass-season__name",
					children: t.name
				}), /* @__PURE__ */ D(ae, {
					volt: e,
					endsAt: t.endsAt
				})]
			}),
			/* @__PURE__ */ O("div", {
				className: "battlepass-level",
				children: [/* @__PURE__ */ O("div", {
					className: "battlepass-emblem",
					"data-gold": n.goldPass || void 0,
					"data-wide": n.level > 99 || void 0,
					title: e.text("battlepass.tier", { level: n.level }),
					children: [
						/* @__PURE__ */ D("div", { className: "battlepass-plate" }),
						/* @__PURE__ */ D(A, {}),
						/* @__PURE__ */ D("div", {
							className: "battlepass-emblem__level",
							children: n.level
						})
					]
				}), /* @__PURE__ */ O("div", {
					className: "battlepass-level__bar",
					children: [/* @__PURE__ */ O("div", {
						className: "battlepass-level__caption",
						children: [/* @__PURE__ */ D("div", { children: s.next ? e.text("battlepass.next_tier", { level: s.next.level }) : e.text("battlepass.last_tier") }), /* @__PURE__ */ D("div", {
							className: "battlepass-level__xp",
							children: s.next ? e.text("battlepass.progress", {
								xp: s.value.toLocaleString(),
								next: s.max.toLocaleString()
							}) : e.text("battlepass.max_level", { xp: n.xp.toLocaleString() })
						})]
					}), /* @__PURE__ */ D(H, {
						value: s.value,
						max: s.max
					})]
				})]
			}),
			t.level.amount > 0 && h(t, n) && /* @__PURE__ */ O(E, { children: [/* @__PURE__ */ D("div", { className: "battlepass-divider" }), /* @__PURE__ */ O("div", {
				className: "battlepass-buy",
				children: [/* @__PURE__ */ D(r, {
					variant: c ? "secondary" : "primary",
					disabled: i,
					onClick: o,
					children: e.text("battlepass.level_up")
				}), /* @__PURE__ */ D(X, {
					volt: e,
					price: t.level
				})]
			})] }),
			/* @__PURE__ */ D("div", { className: "battlepass-divider" }),
			/* @__PURE__ */ O("div", {
				className: "battlepass-gold",
				"data-active": n.goldPass || void 0,
				children: [/* @__PURE__ */ D(k, { size: 33 }), n.goldPass ? /* @__PURE__ */ O("div", {
					className: "battlepass-gold__active",
					children: [/* @__PURE__ */ D("div", { className: "battlepass-plate" }), /* @__PURE__ */ D("div", {
						className: "battlepass-gold__text",
						children: e.text("battlepass.gold.active")
					})]
				}) : c ? /* @__PURE__ */ O("div", {
					className: "battlepass-buy",
					children: [/* @__PURE__ */ D(r, {
						variant: "primary",
						disabled: i,
						onClick: () => a(),
						children: e.text("battlepass.gold.get")
					}), /* @__PURE__ */ D(X, {
						volt: e,
						price: t.goldPass
					})]
				}) : /* @__PURE__ */ D("div", {
					className: "battlepass-gold__none",
					children: e.text("battlepass.gold.none")
				})]
			})
		]
	});
}, se = ({ volt: e, rewards: t }) => /* @__PURE__ */ D("div", {
	className: "battlepass-reward",
	"data-small": !0,
	title: t.map((t) => V(e, t)).join("\n"),
	children: /* @__PURE__ */ D("div", {
		className: "battlepass-reward__picture",
		children: /* @__PURE__ */ D("div", {
			className: "battlepass-reward__more",
			children: /* @__PURE__ */ O("div", { children: ["+", t.length] })
		})
	})
}), ce = (e) => {
	let t = S(null);
	return x(() => {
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
}, le = {
	later: null,
	ready: "[data-volt-part=\"button\"]",
	claimed: null,
	locked: ".battlepass-card__status",
	empty: null
}, Z = ({ volt: e, tier: t, track: n, state: i, waiting: a, claim: o, buyGoldPass: s }) => {
	let c = f(t, n, i), l = ce(le[c]);
	if (c === "empty") return /* @__PURE__ */ D("div", {
		className: "battlepass-card",
		"data-track": n,
		"data-state": "empty"
	});
	let u = d(t, n), p = u.length > ie ? u.slice(0, 1) : u, m = u.slice(p.length), h = a === `${n}:${t.level}`, g = c === "ready" ? () => o(t.level, n) : c === "locked" ? () => s(!0) : void 0;
	return /* @__PURE__ */ O("button", {
		type: "button",
		className: "battlepass-card",
		"data-track": n,
		"data-state": c,
		"data-reached": t.xpNeeded <= i.xp || void 0,
		"data-waiting": h || void 0,
		disabled: !g || a !== null,
		onClick: g,
		children: [/* @__PURE__ */ O("div", {
			className: "battlepass-card__rewards",
			"data-count": p.length + +(m.length > 0),
			children: [p.map((t, n) => /* @__PURE__ */ D(re, {
				volt: e,
				reward: t,
				small: u.length > 1,
				claimed: c === "claimed"
			}, n)), m.length > 0 && /* @__PURE__ */ D(se, {
				volt: e,
				rewards: m
			})]
		}), /* @__PURE__ */ D("div", {
			className: "battlepass-card__footer",
			ref: l,
			children: c === "ready" ? /* @__PURE__ */ D(r, {
				variant: "secondary",
				disabled: a !== null,
				children: e.text("battlepass.claim")
			}) : c === "locked" ? /* @__PURE__ */ O("div", {
				className: "battlepass-card__status",
				children: [/* @__PURE__ */ D("div", {
					className: "battlepass-card__locked",
					children: /* @__PURE__ */ D(M, {})
				}), /* @__PURE__ */ D("div", { children: e.text("battlepass.locked") })]
			}) : /* @__PURE__ */ D("div", { children: c === "claimed" ? e.text("battlepass.claimed") : e.text("battlepass.tier.xp", { xp: t.xpNeeded.toLocaleString() }) })
		})]
	});
}, Q = ({ track: e, text: t }) => /* @__PURE__ */ D("div", {
	className: "battlepass-label",
	"data-track": e,
	children: /* @__PURE__ */ O("div", {
		className: "battlepass-ticket",
		children: [
			/* @__PURE__ */ D("div", { className: "battlepass-plate" }),
			/* @__PURE__ */ D(ee, {}),
			/* @__PURE__ */ D("div", {
				className: "battlepass-ticket__text",
				children: t
			})
		]
	})
}), $ = ({ side: e, disabled: t, label: n, onClick: r }) => /* @__PURE__ */ D("button", {
	type: "button",
	className: "battlepass-arrow",
	"data-side": e,
	disabled: t,
	onClick: r,
	"aria-label": n,
	title: n,
	children: /* @__PURE__ */ D("svg", {
		width: "10",
		height: "10",
		viewBox: "0 0 10 10",
		"aria-hidden": "true",
		children: /* @__PURE__ */ D("path", {
			d: e === "left" ? "M6.5 1.5L3 5l3.5 3.5" : "M3.5 1.5L7 5 3.5 8.5",
			fill: "none",
			stroke: "currentColor",
			strokeWidth: "1.75",
			strokeLinecap: "round",
			strokeLinejoin: "round"
		})
	})
}), ue = ({ volt: e, season: t, state: n, waiting: r, claim: i, buyGoldPass: a }) => {
	let o = S(null), s = S(null), c = Y(), [{ column: l, labels: u }, d] = C({
		column: U,
		labels: G
	}), [p, m] = C({
		left: !1,
		right: !1
	}), h = g(t, n.xp, l, W), _ = () => {
		let e = o.current;
		e && m({
			left: e.scrollLeft > 1,
			right: e.scrollLeft + e.clientWidth < e.scrollWidth - 1
		});
	}, v = (e) => o.current?.scrollBy({
		left: e * (c - 1) * (l + W),
		behavior: "smooth"
	}), [y] = C(() => {
		let e = Math.min(n.level, t.tiers.length - 1), r = t.tiers.findIndex((e) => f(e, "Free", n) === "ready" || f(e, "Gold", n) === "ready"), i = Math.floor(c / 2);
		return Math.max(0, r === -1 ? e - i : Math.max(Math.min(r, e - i), e - c + 1));
	}), w = S(y);
	return x(() => {
		o.current && (o.current.scrollLeft = w.current * (l + W)), _();
	}, [l, t.tiers.length]), x(() => {
		let e = s.current;
		if (!e) return;
		let t = () => {
			let t = e.clientWidth - G - W - W * (c - 1), n = Math.max(U, Math.floor(t / c / 2) * 2);
			d({
				column: n,
				labels: G + Math.max(0, t - n * c)
			}), _();
		}, n = new ResizeObserver(t);
		return t(), n.observe(e), () => n.disconnect();
	}, [c]), b(() => {
		let e = o.current;
		if (!e) return;
		let t = (t) => {
			Math.abs(t.deltaY) <= Math.abs(t.deltaX) || (t.preventDefault(), e.scrollLeft += t.deltaY);
		};
		return e.addEventListener("wheel", t, { passive: !1 }), () => e.removeEventListener("wheel", t);
	}, []), /* @__PURE__ */ O("div", {
		className: "battlepass-tracks",
		ref: s,
		style: {
			"--bp-visible": c,
			"--bp-column": `${l}px`,
			"--battlepass-labels": `${u}px`
		},
		children: [/* @__PURE__ */ O("div", {
			className: "battlepass-labels",
			children: [
				/* @__PURE__ */ D(Q, {
					track: "Gold",
					text: e.text("battlepass.track.gold")
				}),
				/* @__PURE__ */ O("div", {
					className: "battlepass-labels__arrows",
					children: [/* @__PURE__ */ D($, {
						side: "left",
						disabled: !p.left,
						label: e.text("battlepass.scroll.back"),
						onClick: () => v(-1)
					}), /* @__PURE__ */ D($, {
						side: "right",
						disabled: !p.right,
						label: e.text("battlepass.scroll.next"),
						onClick: () => v(1)
					})]
				}),
				/* @__PURE__ */ D(Q, {
					track: "Free",
					text: e.text("battlepass.track.free")
				})
			]
		}), /* @__PURE__ */ D("div", {
			className: "battlepass-scroller",
			ref: o,
			onScroll: () => {
				o.current && (w.current = Math.round(o.current.scrollLeft / (l + W))), _();
			},
			children: /* @__PURE__ */ O("div", {
				className: "battlepass-grid",
				style: { "--battlepass-tiers": t.tiers.length },
				children: [
					t.tiers.map((t) => /* @__PURE__ */ D(Z, {
						volt: e,
						tier: t,
						track: "Gold",
						state: n,
						waiting: r,
						claim: i,
						buyGoldPass: a
					}, `gold-${t.level}`)),
					/* @__PURE__ */ D("div", {
						className: "battlepass-line",
						children: /* @__PURE__ */ D("div", {
							className: "battlepass-line__fill",
							style: { width: h }
						})
					}),
					t.tiers.map((e, t) => /* @__PURE__ */ D("div", {
						className: "battlepass-point",
						style: { gridColumn: t + 1 },
						"data-reached": e.xpNeeded <= n.xp || void 0,
						"data-wide": e.level > 99 || void 0,
						children: /* @__PURE__ */ D("div", { children: e.level })
					}, `point-${e.level}`)),
					t.tiers.map((t) => /* @__PURE__ */ D(Z, {
						volt: e,
						tier: t,
						track: "Free",
						state: n,
						waiting: r,
						claim: i,
						buyGoldPass: a
					}, `free-${t.level}`))
				]
			})
		})]
	});
}, de = ({ volt: e, season: t, pass: r, busy: a, claim: o, buyGoldPass: s, buyLevel: c }) => {
	let l = t.use(), u = r.use(), d = a.use(), f = e.text("battlepass.title");
	return !l || !u || l.id > 0 && u.seasonId !== l.id ? /* @__PURE__ */ D(n, {
		title: f,
		width: 420,
		children: /* @__PURE__ */ D(i, {})
	}) : l.id <= 0 ? /* @__PURE__ */ D(n, {
		title: f,
		width: 420,
		children: /* @__PURE__ */ O("div", {
			className: "battlepass",
			"data-empty": !0,
			children: [/* @__PURE__ */ D(k, { size: 44 }), /* @__PURE__ */ D("div", { children: e.text("battlepass.no_season") })]
		})
	}) : /* @__PURE__ */ D(n, {
		title: f,
		children: /* @__PURE__ */ O("div", {
			className: "battlepass",
			children: [/* @__PURE__ */ D(oe, {
				volt: e,
				season: l,
				state: u,
				isBusy: d !== null,
				buyGoldPass: s,
				buyLevel: c
			}), /* @__PURE__ */ D(ue, {
				volt: e,
				season: l,
				state: u,
				waiting: d,
				claim: o,
				buyGoldPass: s
			}, l.id)]
		})
	});
}, fe = ({ volt: e, season: t, pass: n }) => {
	let r = t.use(), i = n.use();
	if (!r || !u(r, i)) return null;
	let a = m(r, i.xp);
	return /* @__PURE__ */ O("button", {
		type: "button",
		className: "battlepass-purse",
		"data-gold": i.goldPass || void 0,
		title: e.text("battlepass.title"),
		onClick: () => e.windows.open("battlepass.main"),
		children: [
			/* @__PURE__ */ D(k, {}),
			/* @__PURE__ */ D("div", {
				className: "battlepass-purse__level",
				children: e.text("battlepass.purse", { level: i.level })
			}),
			/* @__PURE__ */ D("div", {
				className: "battlepass-purse__bar",
				children: /* @__PURE__ */ D(H, {
					value: a.value,
					max: a.max
				})
			})
		]
	});
}, pe = e({ activate(e) {
	let t = e.store(null), n = e.store(null), r = e.store(null), i = e.text("battlepass.title"), a = e.toolbar.add({
		id: "battlepass.button",
		icon: e.asset("img/icon.png"),
		label: "battlepass.title",
		onClick: () => e.windows.toggle("battlepass.main")
	}), o = () => {
		let e = t.get(), r = n.get();
		a.setBadge(e && u(e, r) ? p(e, r) : 0);
	}, s = async (t) => {
		let n = `battlepass.error.${t}`, r = e.text(n);
		await e.dialogs.alert({
			title: i,
			message: r === n ? e.text("battlepass.error.other") : r
		});
	}, l = async (t, n) => {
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
	}, d = (t, n) => l(`${n}:${t}`, () => e.messages.request(c.claim, {
		level: t,
		track: n
	})), f = (t) => e.text("battlepass.price", {
		amount: t.amount.toLocaleString(),
		currency: e.gameData.currency(t.currency).name
	}), m = async (i, a, o) => {
		if (r.get() !== null) return !1;
		let c = t.get()?.id;
		r.set(i);
		try {
			if (!await e.dialogs.confirm({
				...a,
				confirmText: e.text("battlepass.buy")
			})) return !1;
			let r = t.get(), i = r?.id !== c || !u(r, n.get()) ? "season_over" : o();
			return i && await s(i), !i;
		} finally {
			r.set(null);
		}
	}, g = async (a = !1) => {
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
		await m("gold-pass", {
			title: e.text("battlepass.gold.title"),
			message: s
		}, () => n.get()?.goldPass ? "already_active" : null) && await l("gold-pass", () => e.messages.request(c.buyGoldPass, { price: o }));
	}, _ = (e) => {
		let r = t.get(), i = n.get();
		return !r || !i ? "season_over" : i.level >= e ? "already_reached" : h(r, i)?.level === e ? null : "unknown_tier";
	}, v = async () => {
		let i = t.get(), a = n.get(), o = i?.level, s = i && a ? h(i, a) : null;
		if (!o || o.amount <= 0 || !s || r.get() !== null) return;
		let u = s.level, d = e.text("battlepass.level.confirm", {
			level: u,
			price: f(o)
		});
		await m("level", {
			title: e.text("battlepass.level_up"),
			message: d
		}, () => _(u)) && await l("level", () => e.messages.request(c.buyLevel, {
			level: u,
			price: o
		}));
	};
	e.messages.on(c.season, (e) => {
		t.set(e), o();
	}), e.messages.on(c.state, (t) => {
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
	}), e.windows.register("battlepass.main", () => /* @__PURE__ */ D(de, {
		volt: e,
		season: t,
		pass: n,
		busy: r,
		claim: d,
		buyGoldPass: g,
		buyLevel: v
	})), e.screen.add({
		id: "battlepass.purse",
		place: "purse",
		component: () => /* @__PURE__ */ D(fe, {
			volt: e,
			season: t,
			pass: n
		})
	}), e.links.register("battlepass/open", () => e.windows.open("battlepass.main")), e.chat.registerCommand(":battlepass-claim", (e) => {
		let t = Number(e[0]);
		if (Number.isInteger(t) && t > 0) return d(t, e[1]?.toLowerCase() === "gold" ? "Gold" : "Free");
	});
} });
export { pe as default };
