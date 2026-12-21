// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Tabs"), a = /* @__PURE__ */ t("Input"), o = /* @__PURE__ */ t("Checkbox"), s = /* @__PURE__ */ t("LoadingSpinner"), c = /* @__PURE__ */ t("Dropdown"), l = /* @__PURE__ */ t("Slider"), u = /* @__PURE__ */ t("BadgeImage"), d = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), f = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), p = (e) => Object.freeze({
	kind: "request",
	name: e
}), m = ((e) => Object.freeze({ ...e }))({
	open: d("habboretros.open"),
	state: d("habboretros.state"),
	verified: d("habboretros.verified"),
	snooze: f("habboretros.snooze"),
	verify: f("habboretros.verify"),
	link: p("habboretros.link"),
	save: p("habboretros.save"),
	setup: p("habboretros.setup"),
	test: p("habboretros.test")
}), h = globalThis.__voltSharedModules.react, g = (e, t) => e[t], _ = /* @__PURE__ */ g(h, "useEffect"), v = /* @__PURE__ */ g(h, "useLayoutEffect"), y = /* @__PURE__ */ g(h, "useMemo"), b = /* @__PURE__ */ g(h, "useRef"), x = /* @__PURE__ */ g(h, "useState"), S = "habboretros.received", C = /^[A-Za-z0-9._~-]{1,2048}$/, ee = (e) => typeof e == "object" && !!e && e.type === "habboretros.vote" && typeof e.token == "string" && C.test(e.token), w = "habboretros.attempt.", T = "habboretros.token.", E = "habboretros.attempt", D = 6e5, O = (e) => {
	try {
		return JSON.parse(localStorage.getItem(e) ?? "null");
	} catch {
		return null;
	}
}, k = (e) => {
	try {
		localStorage.removeItem(w + e), localStorage.removeItem(T + e);
	} catch {}
}, A = (e) => {
	let t = `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 10)}`;
	try {
		localStorage.setItem(w + t, JSON.stringify({
			player: e.toLowerCase(),
			at: Date.now()
		})), sessionStorage.setItem(E, t);
	} catch {}
	return t;
}, j = k, te = (e) => e?.startsWith(T) ?? !1, ne = (e) => {
	let t = [], n = [];
	try {
		n = Object.keys(localStorage).filter((e) => e.startsWith(w));
	} catch {}
	for (let r of n) {
		let n = r.slice(20), i = O(r), a = O(T + n);
		!i || Date.now() - i.at > D ? k(n) : a && i.player === e.toLowerCase() && (k(n), C.test(a.token) && t.push(a.token));
	}
	return t;
}, M = (e, t) => e.milestones.flatMap((e) => e.rewards).filter((e) => t === e.day || e.repeat && t % e.day === 0), N = (e, t) => {
	for (let n = t; n <= t + 365; n++) if (M(e, n).length > 0) return n;
	return null;
}, P = 7, re = (e) => {
	let t = e.nextDay, n = N(e, t), r = n !== null && n - t < P ? n : t + P - 1, i = Math.max(1, r - P + 1), a = [];
	for (let n = i; n <= r; n++) a.push({
		day: n,
		done: n < t,
		next: n === t,
		bonus: M(e, n)
	});
	return a;
}, ie = (e) => String(e).padStart(2, "0"), ae = (e, t, n = Date.now()) => {
	let r = Math.max(0, Math.ceil((t.getTime() - n) / 6e4)), i = Math.floor(r / 60);
	return r < 1 ? e.text("habboretros.time.soon") : i === 0 ? e.text("habboretros.time.minutes", { minutes: r }) : e.text("habboretros.time.hours", {
		hours: i,
		minutes: ie(r % 60)
	});
}, F = (e, t) => e.gameData.currency(t).name || e.text("habboretros.reward.points", { type: t }), I = (e, t) => {
	switch (t.kind) {
		case "Currency": return e.text("habboretros.reward.currency", {
			amount: t.amount.toLocaleString(),
			name: F(e, t.currency)
		});
		case "Furni": {
			let n = e.gameData.furni(t.furniClientId, t.wallFurni ? "wall" : "floor")?.name || t.furniName;
			return t.amount > 1 ? e.text("habboretros.reward.furni_many", {
				amount: t.amount,
				name: n
			}) : n;
		}
		case "Badge": return e.gameData.badge(t.badge).name || e.text("habboretros.reward.badge", { code: t.badge });
		case "Effect": return e.text("habboretros.reward.effect", {
			id: t.effectId,
			minutes: Math.max(1, Math.round(t.effectSeconds / 60))
		});
	}
}, oe = {
	Granted: "habboretros.result.granted",
	Pending: "habboretros.outcome.pending",
	Rejected: "habboretros.outcome.rejected",
	AlreadyUsed: "habboretros.outcome.already_used",
	SharedConnection: "habboretros.outcome.shared_connection",
	SetupNeedsCheck: "habboretros.outcome.setup_needs_check",
	StaffCheck: "habboretros.outcome.staff_check",
	AlreadyRewarded: "habboretros.outcome.already_rewarded",
	Expired: "habboretros.outcome.expired",
	Invalid: "habboretros.outcome.invalid",
	WrongServer: "habboretros.outcome.wrong_server",
	NotConfigured: "habboretros.outcome.not_configured",
	Unreachable: "habboretros.outcome.unreachable",
	RateLimited: "habboretros.outcome.rate_limited",
	SlowDown: "habboretros.outcome.slow_down"
}, se = (e) => {
	let t = new URL(e.asset("return.html"), window.location.href);
	return t.search = "", t.href;
}, ce = (e) => e.toLocaleTimeString([], {
	hour: "2-digit",
	minute: "2-digit"
}), L = globalThis.__voltSharedModules["react/jsx-runtime"], R = (e, t) => e[t], z = /* @__PURE__ */ R(L, "Fragment"), B = /* @__PURE__ */ R(L, "jsx"), V = /* @__PURE__ */ R(L, "jsxs"), H = (e) => e + e % 2, U = ({ children: e }) => {
	let t = b(null);
	return v(() => {
		let e = t.current, n = e?.firstElementChild;
		if (!e || !(n instanceof HTMLElement)) return;
		let r = () => {
			e.style.width = `${H(n.offsetWidth)}px`, e.style.height = `${H(n.offsetHeight)}px`;
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, []), /* @__PURE__ */ B("div", {
		className: "habboretros-pixel-box",
		ref: t,
		children: e
	});
}, W = (e, t, n) => Math.max(1, Math.min(n, Math.floor(t / e.width), Math.floor(t / e.height))), G = ({ src: e, room: t, largest: n }) => {
	let [r, i] = x(null), a = r?.src === e ? r : null, o = a ? W(a, t, n) : 1;
	return e ? /* @__PURE__ */ B(U, { children: /* @__PURE__ */ B("img", {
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
}, le = 40, ue = ({ volt: e, typeId: t, wall: n, room: r }) => /* @__PURE__ */ B(G, {
	src: e.gameData.furni(t, n ? "wall" : "floor")?.iconUrl ?? "",
	room: r,
	largest: 2
}), K = ({ volt: e, reward: t, room: n }) => {
	switch (t.kind) {
		case "Currency": return /* @__PURE__ */ B(G, {
			src: e.gameData.currency(t.currency).iconUrl,
			room: n,
			largest: 4
		});
		case "Furni": return /* @__PURE__ */ B(ue, {
			volt: e,
			typeId: t.furniClientId,
			wall: t.wallFurni,
			room: n
		});
		case "Badge": return /* @__PURE__ */ B(U, { children: /* @__PURE__ */ B(u, {
			code: t.badge,
			scale: W({
				width: le,
				height: le
			}, n, 2)
		}) });
		case "Effect": return /* @__PURE__ */ B(G, {
			src: e.asset("img/effect.png"),
			room: n,
			largest: 3
		});
	}
}, de = (e, t) => t.kind === "Currency" ? t.amount.toLocaleString() : I(e, t), et = ({ volt: e, reward: t, bonus: n, room: r = 56 }) => /* @__PURE__ */ V("div", {
	className: "habboretros-reward",
	"data-kind": t.kind,
	"data-bonus": n || void 0,
	title: I(e, t),
	children: [/* @__PURE__ */ B("div", {
		className: "habboretros-reward__art",
		style: { height: r },
		children: /* @__PURE__ */ B(K, {
			volt: e,
			reward: t,
			room: r
		})
	}), /* @__PURE__ */ B("div", {
		className: "habboretros-reward__label",
		"data-amount": t.kind === "Currency" || void 0,
		children: de(e, t)
	})]
}), tt = {
	day: 0,
	repeat: !1,
	kind: "Currency",
	currency: -1,
	amount: 100,
	furniId: 0,
	furniName: "",
	furniClientId: 0,
	wallFurni: !1,
	badge: "",
	effectId: 0,
	effectSeconds: 3600
}, nt = [
	-1,
	0,
	5
], rt = null, it = (e) => rt ??= fetch(e.state.config("furnidata.url", "").replace("%timestamp%", String(Date.now()))).then((e) => e.json()).then((e) => [...(e.roomitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !1
})), ...(e.wallitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !0
}))]).catch(() => (rt = null, [])), at = ({ volt: e, onPick: t }) => {
	let [n, r] = x(""), [i, o] = x(null);
	_(() => {
		n.length >= 2 && i === null && it(e).then(o);
	}, [
		n,
		i,
		e
	]);
	let c = y(() => {
		let e = n.trim().toLowerCase();
		return !i || e.length < 2 ? [] : i.filter((t) => t.name.toLowerCase().includes(e) || t.className.toLowerCase().includes(e)).slice(0, 8);
	}, [i, n]);
	return /* @__PURE__ */ V("div", {
		className: "habboretros-search",
		children: [
			/* @__PURE__ */ B(a, {
				value: n,
				onChange: r,
				placeholder: e.text("habboretros.setup.furni_search"),
				maxLength: 40
			}),
			n.length >= 2 && i === null && /* @__PURE__ */ B(s, {}),
			c.length > 0 && /* @__PURE__ */ B("div", {
				className: "habboretros-search__list",
				children: c.map((n) => /* @__PURE__ */ V("button", {
					type: "button",
					className: "habboretros-search__item",
					onClick: () => {
						t(n), r("");
					},
					children: [/* @__PURE__ */ B("span", {
						className: "habboretros-search__art",
						children: /* @__PURE__ */ B(ue, {
							volt: e,
							typeId: n.id,
							wall: n.wall,
							room: 32
						})
					}), /* @__PURE__ */ B("span", {
						className: "habboretros-search__name",
						children: n.name
					})]
				}, `${n.wall}-${n.id}`))
			})
		]
	});
}, q = (e, t) => {
	let n = Number.parseInt(e, 10);
	return Number.isFinite(n) ? n : t;
}, ot = ({ volt: e, bonus: t, onAdd: n }) => {
	let [i, s] = x({
		...tt,
		day: t ? 7 : 0
	}), l = (e) => s((t) => ({
		...t,
		...e
	})), u = [
		"Currency",
		"Furni",
		"Badge",
		"Effect"
	].map((t) => ({
		value: t,
		label: e.text(`habboretros.kind.${t.toLowerCase()}`)
	})), d = [...nt, ...nt.includes(i.currency) ? [] : [i.currency]].map((t) => ({
		value: t,
		label: F(e, t)
	})), f = i.kind === "Currency" && i.amount > 0 || i.kind === "Furni" && i.furniName !== "" && i.amount >= 1 && i.amount <= 100 || i.kind === "Badge" && i.badge.trim() !== "" || i.kind === "Effect" && i.effectId > 0 && i.effectSeconds > 0;
	return /* @__PURE__ */ V("div", {
		className: "habboretros-form",
		children: [
			/* @__PURE__ */ V("div", {
				className: "habboretros-form__row",
				children: [t && /* @__PURE__ */ V("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.day") }), /* @__PURE__ */ B(a, {
						type: "number",
						value: String(i.day),
						onChange: (e) => l({ day: Math.min(365, Math.max(2, q(e, 7))) })
					})]
				}), /* @__PURE__ */ V("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.kind") }), /* @__PURE__ */ B(c, {
						options: u,
						value: i.kind,
						onChange: (e) => l({
							kind: e,
							amount: e === "Currency" ? 100 : 1
						})
					})]
				})]
			}),
			i.kind === "Currency" && /* @__PURE__ */ V("div", {
				className: "habboretros-form__row",
				children: [
					/* @__PURE__ */ V("label", {
						className: "habboretros-field",
						children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.currency") }), /* @__PURE__ */ B(c, {
							options: d,
							value: i.currency,
							onChange: (e) => l({ currency: e })
						})]
					}),
					/* @__PURE__ */ V("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.type") }), /* @__PURE__ */ B(a, {
							type: "number",
							value: String(i.currency),
							onChange: (e) => l({ currency: Math.max(-1, q(e, -1)) })
						})]
					}),
					/* @__PURE__ */ V("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ B(a, {
							type: "number",
							value: String(i.amount),
							onChange: (e) => l({ amount: Math.max(1, q(e, 1)) })
						})]
					})
				]
			}),
			i.kind === "Furni" && /* @__PURE__ */ V(z, { children: [i.furniName !== "" && /* @__PURE__ */ V("div", {
				className: "habboretros-form__picked",
				children: [/* @__PURE__ */ B("span", {
					className: "habboretros-list__art",
					children: /* @__PURE__ */ B(K, {
						volt: e,
						reward: {
							...i,
							amount: 1
						},
						room: 32
					})
				}), I(e, {
					...i,
					amount: 1
				})]
			}), /* @__PURE__ */ V("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ B(at, {
					volt: e,
					onPick: (e) => l({
						furniName: e.className,
						furniClientId: e.id,
						wallFurni: e.wall,
						furniId: 0
					})
				}), /* @__PURE__ */ V("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ B(a, {
						type: "number",
						value: String(i.amount),
						onChange: (e) => l({ amount: Math.min(100, Math.max(1, q(e, 1))) })
					})]
				})]
			})] }),
			i.kind === "Badge" && /* @__PURE__ */ B(J, {
				label: e.text("habboretros.setup.badge"),
				hint: e.text("habboretros.setup.badge_hint"),
				children: /* @__PURE__ */ B(a, {
					value: i.badge,
					maxLength: 35,
					onChange: (e) => l({ badge: e.toUpperCase().replace(/\s/g, "") })
				})
			}),
			i.kind === "Effect" && /* @__PURE__ */ V("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ V("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.effect") }), /* @__PURE__ */ B(a, {
						type: "number",
						value: String(i.effectId || ""),
						onChange: (e) => l({ effectId: Math.max(0, q(e, 0)) })
					})]
				}), /* @__PURE__ */ V("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.minutes") }), /* @__PURE__ */ B(a, {
						type: "number",
						value: String(Math.round(i.effectSeconds / 60)),
						onChange: (e) => l({ effectSeconds: Math.max(1, q(e, 60)) * 60 })
					})]
				})]
			}),
			/* @__PURE__ */ V("div", {
				className: "habboretros-form__row habboretros-form__row--end",
				children: [t && /* @__PURE__ */ B(o, {
					checked: i.repeat,
					onChange: (e) => l({ repeat: e }),
					label: e.text("habboretros.setup.repeat")
				}), /* @__PURE__ */ B(r, {
					variant: "secondary",
					disabled: !f,
					onClick: () => n(i),
					children: e.text("habboretros.setup.add")
				})]
			})
		]
	});
}, st = ({ volt: e, rewards: t, onRemove: n }) => t.length === 0 ? /* @__PURE__ */ B("div", {
	className: "habboretros-empty",
	children: e.text("habboretros.setup.no_rewards")
}) : /* @__PURE__ */ B("ul", {
	className: "habboretros-list",
	children: t.map(({ reward: t, index: r }) => /* @__PURE__ */ V("li", {
		className: "habboretros-list__item",
		children: [
			/* @__PURE__ */ B("span", {
				className: "habboretros-list__art",
				children: /* @__PURE__ */ B(K, {
					volt: e,
					reward: t,
					room: 32
				})
			}),
			/* @__PURE__ */ V("span", {
				className: "habboretros-list__name",
				children: [I(e, t), t.day > 0 && /* @__PURE__ */ B("small", { children: e.text(t.repeat ? "habboretros.setup.every_day" : "habboretros.setup.on_day", { day: t.day }) })]
			}),
			/* @__PURE__ */ B("button", {
				type: "button",
				className: "habboretros-list__remove",
				onClick: () => n(r),
				"aria-label": e.text("habboretros.setup.remove"),
				children: "×"
			})
		]
	}, r))
}), ct = ({ volt: e, value: t }) => {
	if (!t) return /* @__PURE__ */ B(z, { children: e.text("habboretros.setup.not_saved") });
	let [n, r = ""] = e.text("habboretros.setup.saved_as", { value: "\0" }).split("\0");
	return /* @__PURE__ */ V(z, { children: [
		n,
		/* @__PURE__ */ B("code", {
			className: "habboretros-mask",
			children: t
		}),
		r
	] });
}, J = ({ label: e, hint: t, children: n }) => /* @__PURE__ */ V("label", {
	className: "habboretros-field",
	children: [
		/* @__PURE__ */ B("span", { children: e }),
		n,
		t && /* @__PURE__ */ B("small", { children: t })
	]
}), lt = ({ volt: e, onPreview: t }) => {
	let [u, d] = x("connection"), [f, p] = x(null), [h, g] = x(null), [v, y] = x(null), [b, S] = x(null), [C, ee] = x(!1), w = se(e), T = (e) => {
		p(e), g({
			...e,
			apiKey: "",
			secret: ""
		});
	};
	_(() => {
		e.messages.request(m.setup, {}).then((t) => t.ok && t.setup ? T(t.setup) : y({
			tone: "bad",
			text: e.text(`habboretros.setup.error.${t.error}`)
		})).catch(() => y({
			tone: "bad",
			text: e.text("habboretros.setup.error.no_answer")
		}));
	}, [e]);
	let E = [
		"connection",
		"behaviour",
		"rewards",
		"preview"
	].map((t) => ({
		id: t,
		label: e.text(`habboretros.setup.tab.${t}`)
	}));
	if (!h || !f) return /* @__PURE__ */ B(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ B("div", {
			className: "habboretros-setup",
			children: v ? /* @__PURE__ */ B("div", {
				className: "habboretros-status",
				"data-tone": v.tone,
				children: v.text
			}) : /* @__PURE__ */ B(s, {})
		})
	});
	let D = (e) => g({
		...h,
		...e
	}), O = h.rewards.map((e, t) => ({
		reward: e,
		index: t
	})), k = (e) => D({ rewards: h.rewards.filter((t, n) => n !== e) }), A = (e) => D({ rewards: [...h.rewards, e].sort((e, t) => e.day - t.day) }), j = async () => {
		y({
			tone: "busy",
			text: e.text("habboretros.setup.saving")
		});
		try {
			let t = await e.messages.request(m.save, h);
			t.ok && t.setup ? (T(t.setup), y({
				tone: "good",
				text: e.text("habboretros.setup.saved")
			})) : y({
				tone: "bad",
				text: e.text(`habboretros.setup.error.${t.error}`)
			});
		} catch {
			y({
				tone: "bad",
				text: e.text("habboretros.setup.error.no_answer")
			});
		}
	}, te = async () => {
		S("busy");
		try {
			S(await e.messages.request(m.test, {
				apiKey: h.apiKey,
				slug: h.slug
			}));
		} catch {
			S({
				ok: !1,
				error: "no_answer",
				message: "",
				server: null
			});
		}
	}, ne = async () => {
		await navigator.clipboard?.writeText(w), ee(!0);
	}, M = [
		"Daily",
		"EveryLogin",
		"Never"
	].map((t) => ({
		value: t,
		label: e.text(`habboretros.setup.popup.${t.toLowerCase()}`)
	})), N = ["Window", "Tab"].map((t) => ({
		value: t,
		label: e.text(`habboretros.setup.open.${t.toLowerCase()}`)
	}));
	return /* @__PURE__ */ B(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ V("div", {
			className: "habboretros-setup",
			children: [
				/* @__PURE__ */ B(i, {
					tabs: E,
					active: u,
					onChange: (e) => d(e)
				}),
				/* @__PURE__ */ V("div", {
					className: "habboretros-setup__page",
					children: [
						u === "connection" && /* @__PURE__ */ V(z, { children: [
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.slug"),
								hint: e.text("habboretros.setup.slug_hint"),
								children: /* @__PURE__ */ B(a, {
									value: h.slug,
									maxLength: 64,
									onChange: (e) => D({ slug: e.trim().toLowerCase() }),
									placeholder: "my-hotel"
								})
							}),
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.api_key"),
								hint: /* @__PURE__ */ B(ct, {
									volt: e,
									value: f.apiKey
								}),
								children: /* @__PURE__ */ B(a, {
									value: h.apiKey,
									maxLength: 190,
									onChange: (e) => D({ apiKey: e.trim() }),
									placeholder: "hrk_..."
								})
							}),
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.secret"),
								hint: /* @__PURE__ */ B(ct, {
									volt: e,
									value: f.secret
								}),
								children: /* @__PURE__ */ B(a, {
									value: h.secret,
									maxLength: 190,
									onChange: (e) => D({ secret: e.trim() }),
									placeholder: "hrus_..."
								})
							}),
							/* @__PURE__ */ V("div", {
								className: "habboretros-field",
								children: [
									/* @__PURE__ */ B("span", { children: e.text("habboretros.setup.return_url") }),
									/* @__PURE__ */ V("div", {
										className: "habboretros-copy",
										children: [/* @__PURE__ */ B("code", { children: w }), /* @__PURE__ */ B(r, {
											variant: "secondary",
											onClick: ne,
											children: e.text(C ? "habboretros.setup.copied" : "habboretros.setup.copy")
										})]
									}),
									/* @__PURE__ */ B("small", { children: e.text("habboretros.setup.return_hint") })
								]
							}),
							/* @__PURE__ */ V("div", {
								className: "habboretros-test",
								children: [
									/* @__PURE__ */ B(r, {
										variant: "secondary",
										onClick: te,
										disabled: b === "busy",
										children: e.text("habboretros.setup.test")
									}),
									b === "busy" && /* @__PURE__ */ B(s, {}),
									b && b !== "busy" && /* @__PURE__ */ B("div", {
										className: "habboretros-status",
										"data-tone": b.ok ? "good" : "bad",
										children: b.ok && b.server ? e.text("habboretros.setup.test_ok", {
											name: b.server.name,
											rank: b.server.rank,
											votes: b.server.votesToday
										}) : b.error === "wrong_slug" ? e.text("habboretros.setup.error.wrong_slug", { slug: b.message }) : `${e.text(`habboretros.setup.error.${b.error}`)} ${b.message}`.trim()
									})
								]
							})
						] }),
						u === "behaviour" && /* @__PURE__ */ V(z, { children: [
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.popup"),
								children: /* @__PURE__ */ B(c, {
									options: M,
									value: h.popup,
									onChange: (e) => D({ popup: e })
								})
							}),
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.delay", { seconds: h.popupDelaySeconds }),
								children: /* @__PURE__ */ B(l, {
									value: h.popupDelaySeconds,
									min: 0,
									max: 60,
									onChange: (e) => D({ popupDelaySeconds: e })
								})
							}),
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.open_in"),
								hint: e.text("habboretros.setup.open_hint"),
								children: /* @__PURE__ */ B(c, {
									options: N,
									value: h.openIn,
									onChange: (e) => D({ openIn: e })
								})
							}),
							/* @__PURE__ */ B(J, {
								label: e.text("habboretros.setup.grace", { hours: h.graceHours }),
								hint: e.text("habboretros.setup.grace_hint"),
								children: /* @__PURE__ */ B(l, {
									value: h.graceHours,
									min: 24,
									max: 72,
									onChange: (e) => D({ graceHours: e })
								})
							}),
							/* @__PURE__ */ B(o, {
								checked: h.toolbar,
								onChange: (e) => D({ toolbar: e }),
								label: e.text("habboretros.setup.toolbar")
							}),
							/* @__PURE__ */ B(o, {
								checked: h.bubbleAlert,
								onChange: (e) => D({ bubbleAlert: e }),
								label: e.text("habboretros.setup.bubble")
							})
						] }),
						u === "rewards" && /* @__PURE__ */ V(z, { children: [
							/* @__PURE__ */ B("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.every_vote")
							}),
							/* @__PURE__ */ B(st, {
								volt: e,
								rewards: O.filter(({ reward: e }) => e.day === 0),
								onRemove: k
							}),
							/* @__PURE__ */ B(ot, {
								volt: e,
								bonus: !1,
								onAdd: A
							}),
							/* @__PURE__ */ B("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.bonuses")
							}),
							/* @__PURE__ */ B(st, {
								volt: e,
								rewards: O.filter(({ reward: e }) => e.day > 0),
								onRemove: k
							}),
							/* @__PURE__ */ B(ot, {
								volt: e,
								bonus: !0,
								onAdd: A
							})
						] }),
						u === "preview" && /* @__PURE__ */ V("div", {
							className: "habboretros-preview",
							children: [/* @__PURE__ */ B("div", { children: e.text("habboretros.setup.preview_text") }), /* @__PURE__ */ B(r, {
								variant: "secondary",
								onClick: t,
								children: e.text("habboretros.setup.preview")
							})]
						})
					]
				}),
				/* @__PURE__ */ V("div", {
					className: "habboretros-setup__footer",
					children: [v && /* @__PURE__ */ B("div", {
						className: "habboretros-status",
						"data-tone": v.tone,
						children: v.text
					}), /* @__PURE__ */ B(r, {
						variant: "primary",
						onClick: j,
						disabled: v?.tone === "busy",
						children: e.text("habboretros.setup.save")
					})]
				})
			]
		})
	});
}, ut = () => {
	let [e, t] = x(Date.now());
	return _(() => {
		let e = window.setInterval(() => t(Date.now()), 3e4);
		return () => window.clearInterval(e);
	}, []), e;
}, Y = ({ volt: e, name: t }) => /* @__PURE__ */ B("img", {
	className: "habboretros-icon",
	src: e.asset(`img/${t}.png`),
	alt: "",
	draggable: !1
}), X = ({ volt: e, rewards: t, bonus: n, room: r }) => /* @__PURE__ */ B("div", {
	className: "habboretros-rewards",
	"data-count": Math.min(t.length, 4),
	children: t.map((t, i) => /* @__PURE__ */ B(et, {
		volt: e,
		reward: t,
		bonus: n,
		room: r
	}, i))
}), dt = ({ volt: e, state: t, canVote: n }) => {
	let r = re(t), i = N(t, t.nextDay), a;
	return a = i === null ? e.text("habboretros.streak.keep") : i === t.nextDay ? e.text(n ? "habboretros.streak.bonus_today" : "habboretros.streak.bonus_next") : e.text("habboretros.streak.bonus_in", { days: i - t.streak }), /* @__PURE__ */ V("section", {
		className: "habboretros-streak",
		children: [/* @__PURE__ */ V("div", {
			className: "habboretros-streak__head",
			children: [
				/* @__PURE__ */ B(Y, {
					volt: e,
					name: "flame"
				}),
				/* @__PURE__ */ V("div", {
					className: "habboretros-streak__title",
					children: [/* @__PURE__ */ B("div", {
						className: "habboretros-streak__count",
						children: t.streak === 0 ? e.text("habboretros.streak.none") : e.text(t.streak === 1 ? "habboretros.streak.day" : "habboretros.streak.days", { days: t.streak })
					}), /* @__PURE__ */ B("div", {
						className: "habboretros-streak__hint",
						children: a
					})]
				}),
				t.bestStreak > 0 && /* @__PURE__ */ B("div", {
					className: "habboretros-streak__best",
					children: e.text("habboretros.streak.best", { days: t.bestStreak })
				})
			]
		}), /* @__PURE__ */ B("ol", {
			className: "habboretros-track",
			children: r.map((t) => /* @__PURE__ */ V("li", {
				className: "habboretros-track__day",
				"data-done": t.done || void 0,
				"data-next": t.next || void 0,
				"data-bonus": t.bonus.length > 0 || void 0,
				children: [/* @__PURE__ */ B("div", {
					className: "habboretros-track__node",
					children: t.bonus.length > 0 ? /* @__PURE__ */ B(K, {
						volt: e,
						reward: t.bonus[0],
						room: 28
					}) : t.done ? /* @__PURE__ */ B(Y, {
						volt: e,
						name: "tick"
					}) : /* @__PURE__ */ B("span", { children: t.day })
				}), /* @__PURE__ */ B("div", {
					className: "habboretros-track__label",
					children: t.next ? e.text(n ? "habboretros.streak.today" : "habboretros.streak.next_vote") : e.text("habboretros.streak.day_short", { day: t.day })
				})]
			}, t.day))
		})]
	});
}, en = ({ volt: e, state: t, actions: n, preview: i }) => {
	let a = ut();
	if (!t.configured) return /* @__PURE__ */ B(Z, {
		volt: e,
		icon: "info",
		title: e.text("habboretros.not_set_up.title"),
		text: e.text("habboretros.not_set_up.text"),
		children: /* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})
	});
	let o = t.canVote || i, s = t.milestones.length > 0 ? re(t).find((e) => e.next)?.bonus ?? [] : [];
	return /* @__PURE__ */ V(z, { children: [
		/* @__PURE__ */ V("section", {
			className: "habboretros-hero",
			"data-voted": !o || void 0,
			children: [/* @__PURE__ */ B("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}), o ? /* @__PURE__ */ V(z, { children: [
				/* @__PURE__ */ B("div", {
					className: "habboretros-hero__kicker",
					children: e.text("habboretros.main.kicker")
				}),
				/* @__PURE__ */ B(X, {
					volt: e,
					rewards: t.today,
					room: 64
				}),
				s.length > 0 && /* @__PURE__ */ V("div", {
					className: "habboretros-hero__bonus",
					children: [/* @__PURE__ */ B("span", { children: e.text("habboretros.main.bonus_today") }), /* @__PURE__ */ B(X, {
						volt: e,
						rewards: s,
						bonus: !0,
						room: 36
					})]
				})
			] }) : t.collect ? /* @__PURE__ */ V(z, { children: [
				/* @__PURE__ */ B(Y, {
					volt: e,
					name: "gift"
				}),
				/* @__PURE__ */ B("div", {
					className: "habboretros-hero__title",
					children: e.text("habboretros.collect.title")
				}),
				/* @__PURE__ */ B("div", {
					className: "habboretros-hero__time",
					children: e.text("habboretros.collect.text")
				})
			] }) : /* @__PURE__ */ V(z, { children: [
				/* @__PURE__ */ B(Y, {
					volt: e,
					name: "voted"
				}),
				/* @__PURE__ */ B("div", {
					className: "habboretros-hero__title",
					children: e.text("habboretros.voted.title")
				}),
				/* @__PURE__ */ B("div", {
					className: "habboretros-hero__time",
					children: e.text("habboretros.voted.next", { time: ae(e, new Date(t.nextVoteAt), a) })
				})
			] })]
		}),
		/* @__PURE__ */ B(dt, {
			volt: e,
			state: t,
			canVote: o || t.collect
		}),
		/* @__PURE__ */ B("div", {
			className: "habboretros-actions",
			children: o ? /* @__PURE__ */ V(z, { children: [/* @__PURE__ */ B("div", {
				className: "habboretros-actions__main",
				children: /* @__PURE__ */ B(r, {
					variant: "primary",
					onClick: n.voteNow,
					children: e.text("habboretros.main.vote")
				})
			}), /* @__PURE__ */ V("div", {
				className: "habboretros-actions__row",
				children: [/* @__PURE__ */ B(r, {
					variant: "secondary",
					onClick: n.later,
					children: e.text("habboretros.main.later")
				}), /* @__PURE__ */ B(r, {
					variant: "secondary",
					onClick: n.snooze,
					children: e.text("habboretros.main.snooze")
				})]
			})] }) : t.collect ? /* @__PURE__ */ V(z, { children: [/* @__PURE__ */ B("div", {
				className: "habboretros-actions__main",
				children: /* @__PURE__ */ B(r, {
					variant: "primary",
					onClick: n.voteNow,
					children: e.text("habboretros.collect.button")
				})
			}), /* @__PURE__ */ B("div", {
				className: "habboretros-actions__row",
				children: /* @__PURE__ */ B(r, {
					variant: "secondary",
					onClick: n.close,
					children: e.text("habboretros.close")
				})
			})] }) : /* @__PURE__ */ B("div", {
				className: "habboretros-actions__row",
				children: /* @__PURE__ */ B(r, {
					variant: "secondary",
					onClick: n.close,
					children: e.text("habboretros.close")
				})
			})
		})
	] });
}, Z = ({ volt: e, icon: t, title: n, text: r, children: i }) => /* @__PURE__ */ V("div", {
	className: "habboretros-notice",
	"data-icon": t,
	children: [
		/* @__PURE__ */ B("div", {
			className: "habboretros-notice__badge",
			children: /* @__PURE__ */ B(Y, {
				volt: e,
				name: t
			})
		}),
		/* @__PURE__ */ B("div", {
			className: "habboretros-notice__title",
			children: n
		}),
		/* @__PURE__ */ B("div", {
			className: "habboretros-notice__text",
			children: r
		}),
		/* @__PURE__ */ B("div", {
			className: "habboretros-actions__row",
			children: i
		})
	]
}), tn = ({ volt: e, url: t, actions: n, frame: i }) => /* @__PURE__ */ V("div", {
	className: "habboretros-frame",
	children: [/* @__PURE__ */ B("div", {
		className: "habboretros-frame__box",
		children: /* @__PURE__ */ B("iframe", {
			ref: (e) => void (i.current = e),
			src: t,
			title: "HabboRetros",
			sandbox: "allow-scripts allow-forms allow-same-origin allow-popups",
			referrerPolicy: "no-referrer"
		})
	}), /* @__PURE__ */ V("div", {
		className: "habboretros-actions__row",
		children: [/* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: n.back,
			children: e.text("habboretros.frame.back")
		}), /* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: n.openInBrowser,
			children: e.text("habboretros.frame.browser")
		})]
	})]
}), nn = ({ volt: e, answer: t, actions: n }) => /* @__PURE__ */ V(z, { children: [
	/* @__PURE__ */ V("section", {
		className: "habboretros-hero",
		"data-result": !0,
		children: [
			/* @__PURE__ */ B("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}),
			/* @__PURE__ */ B("div", {
				className: "habboretros-burst",
				"aria-hidden": !0,
				children: Array.from({ length: 12 }, (e, t) => /* @__PURE__ */ B("i", {}, t))
			}),
			/* @__PURE__ */ B("div", {
				className: "habboretros-hero__title",
				children: e.text("habboretros.result.title")
			}),
			/* @__PURE__ */ B(X, {
				volt: e,
				rewards: t.rewards,
				room: 64
			}),
			/* @__PURE__ */ B("div", {
				className: "habboretros-hero__day",
				children: e.text("habboretros.result.streak", { day: t.streak })
			})
		]
	}),
	t.bonus.length > 0 && /* @__PURE__ */ V("section", {
		className: "habboretros-bonus",
		children: [/* @__PURE__ */ V("div", {
			className: "habboretros-bonus__title",
			children: [/* @__PURE__ */ B(Y, {
				volt: e,
				name: "gift"
			}), e.text("habboretros.result.bonus", { day: t.streak })]
		}), /* @__PURE__ */ B(X, {
			volt: e,
			rewards: t.bonus,
			bonus: !0,
			room: 80
		})]
	}),
	/* @__PURE__ */ B("div", {
		className: "habboretros-next",
		children: e.text("habboretros.result.next", { time: ce(new Date(t.nextVoteAt)) })
	}),
	/* @__PURE__ */ B("div", {
		className: "habboretros-actions",
		children: /* @__PURE__ */ B("div", {
			className: "habboretros-actions__main",
			children: /* @__PURE__ */ B(r, {
				variant: "primary",
				onClick: n.close,
				children: e.text("habboretros.result.done")
			})
		})
	})
] }), rn = /* @__PURE__ */ new Set([
	"Unreachable",
	"RateLimited",
	"SlowDown",
	"no_answer"
]), an = /* @__PURE__ */ new Set([
	"Expired",
	"Invalid",
	"link_failed",
	"popup_blocked"
]), Q = ({ volt: e, code: t, actions: n }) => {
	let i = oe[t] ?? `habboretros.problem.${t}`, a = e.text(i) === i ? "habboretros.problem.other" : i;
	return /* @__PURE__ */ V(Z, {
		volt: e,
		icon: t === "Pending" ? "clock" : t === "SharedConnection" || t === "AlreadyRewarded" || t === "AlreadyUsed" ? "info" : "warning",
		title: e.text(`${a}_title`),
		text: e.text(a),
		children: [(rn.has(t) || an.has(t)) && /* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: rn.has(t) ? n.retry : n.back,
			children: e.text("habboretros.try_again")
		}), /* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})]
	});
}, on = ({ volt: e, state: t, view: i, preview: a, actions: o, frame: c }) => {
	let l = t.use(), u = i.use();
	_(() => o.closed, [o]);
	let d = a.use(), f = l?.hotelName || e.state.config("hotel.name", "") || e.text("habboretros.the_hotel"), p;
	return p = l ? u.kind === "main" ? /* @__PURE__ */ B(en, {
		volt: e,
		state: l,
		actions: o,
		preview: d
	}) : u.kind === "frame" ? /* @__PURE__ */ B(tn, {
		volt: e,
		url: u.url,
		actions: o,
		frame: c
	}) : u.kind === "waiting" ? /* @__PURE__ */ V(Z, {
		volt: e,
		icon: "tab",
		title: e.text("habboretros.waiting.title"),
		text: e.text("habboretros.waiting.text"),
		children: [/* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: o.openInBrowser,
			children: e.text("habboretros.waiting.again")
		}), /* @__PURE__ */ B(r, {
			variant: "secondary",
			onClick: o.back,
			children: e.text("habboretros.frame.back")
		})]
	}) : u.kind === "checking" ? /* @__PURE__ */ V("div", {
		className: "habboretros-checking",
		children: [/* @__PURE__ */ B(s, {}), /* @__PURE__ */ B("div", { children: e.text("habboretros.checking") })]
	}) : u.kind === "result" && u.answer.outcome === "Granted" ? /* @__PURE__ */ B(nn, {
		volt: e,
		answer: u.answer,
		actions: o
	}) : u.kind === "result" ? /* @__PURE__ */ B(Q, {
		volt: e,
		code: u.answer.outcome,
		actions: o
	}) : /* @__PURE__ */ B(Q, {
		volt: e,
		code: u.code,
		actions: o
	}) : /* @__PURE__ */ B(s, {}), /* @__PURE__ */ B(n, {
		title: e.text("habboretros.title", { hotel: f }),
		width: u.kind === "frame" ? 460 : 400,
		children: /* @__PURE__ */ B("div", {
			className: "habboretros",
			"data-view": u.kind,
			children: p
		})
	});
}, $ = "habboretros.main", sn = "habboretros.setup", cn = 15e3, ln = 48e4, un = [
	"Unreachable",
	"RateLimited",
	"SlowDown"
], dn = null, er = e({
	activate(e) {
		let t = e.store(null), n = e.store({ kind: "main" }), r = e.store(!1), i = !1, a = null, o = null, s = null, c = null, l = { current: null }, u = null, d = null, f = () => {
			let n = t.get(), r = !!n && n.configured && n.toolbar && (n.canVote || n.collect) && !i;
			r && !o ? (o = e.toolbar.add({
				id: "habboretros.button",
				icon: e.asset("img/icon.png"),
				label: "habboretros.toolbar",
				order: 30,
				onClick: () => h()
			}), o.setBadge(1)) : !r && o && (o.remove(), o = null);
		}, p = () => {
			s?.cancel(), s = null;
			let n = t.get();
			if (!n || n.canVote || !n.configured) return;
			let r = new Date(n.nextVoteAt).getTime() - Date.now();
			s = e.timers.after(Math.max(1e3, Math.min(r + 1e3, 2 ** 31 - 1)), () => {
				let e = t.get();
				e && !e.canVote && new Date(e.nextVoteAt).getTime() <= Date.now() && t.set({
					...e,
					canVote: !0,
					collect: !1,
					popup: !1
				}), f();
			});
		}, h = (t = !1) => {
			r.set(t);
			let i = n.get();
			i.kind === "checking" || i.kind === "frame" && e.windows.isOpen($) && Date.now() - i.at < ln || n.set({ kind: "main" }), e.windows.open($);
		}, g = null, _ = (t) => {
			d = t, g?.timer.cancel(), n.set({ kind: "checking" }), e.windows.open($);
			let r = e.timers.after(cn, () => {
				g = null, n.set({
					kind: "problem",
					code: "no_answer"
				});
			});
			g = {
				token: t,
				timer: r
			};
			try {
				e.messages.send(m.verify, { token: t });
			} catch {
				r.cancel(), g = null, n.set({
					kind: "problem",
					code: "no_answer"
				});
			}
		};
		e.messages.on(m.verified, (t) => {
			t.token === (g?.token ?? d) && (g?.timer.cancel(), g = null, un.includes(t.outcome) || (d = null), n.set({
				kind: "result",
				answer: t
			}), t.outcome === "Granted" && e.sounds.play("credits"));
		});
		let v = () => e.state.player.get()?.name ?? "", y = () => {
			let e = v();
			if (!e || n.get().kind === "checking") return;
			let [t] = ne(e);
			t && _(t);
		}, b = (e) => {
			a = e, i = !1, d = null, n.get().kind !== "checking" && n.set({ kind: "main" });
		};
		e.messages.on(m.state, (n) => {
			let r = n.session !== a;
			r && b(n.session), t.set(n), f(), p(), r && y(), n.popup && !i && (c?.cancel(), c = e.timers.after(n.popupDelaySeconds * 1e3, () => {
				t.get()?.canVote && !i && !e.windows.isOpen($) && h();
			}));
		}), e.messages.on(m.open, ({ view: t }) => t === "Setup" ? e.windows.open(sn) : h());
		let x = (e) => {
			if (e.origin !== window.location.origin || !ee(e.data) || n.get().kind === "checking") return;
			let t = !!l.current && e.source === l.current.contentWindow, r = !!u && e.source === u.window;
			(t || r) && (r && u && (j(u.attempt), u = null), e.source.postMessage({ type: S }, window.location.origin), _(e.data.token));
		}, C = (e) => {
			te(e.key) && e.newValue && y();
		};
		window.addEventListener("message", x), window.addEventListener("storage", C), dn = () => {
			window.removeEventListener("message", x), window.removeEventListener("storage", C);
		};
		let w = async () => {
			try {
				let t = await e.messages.request(m.link, {});
				return t.ok || n.set({
					kind: "problem",
					code: t.error === "not_configured" ? "NotConfigured" : "link_failed"
				}), t.ok ? t.url : null;
			} catch {
				return n.set({
					kind: "problem",
					code: "link_failed"
				}), null;
			}
		}, T = async () => {
			let e = A(v()), t = window.open("about:blank", "_blank");
			n.set({ kind: "waiting" });
			let r = await w();
			r ? t ? (u && j(u.attempt), u = {
				window: t,
				attempt: e
			}, t.location.href = r) : (j(e), n.set({
				kind: "problem",
				code: "popup_blocked"
			})) : (t?.close(), j(e));
		}, E = null, D = async () => {
			let t = await w();
			if (!t) return;
			let r = {
				kind: "frame",
				url: t,
				at: Date.now()
			};
			n.set(r), E?.cancel(), E = e.timers.after(ln, () => {
				n.get() === r && (e.windows.isOpen($) ? D() : n.set({ kind: "main" }));
			});
		}, O = {
			voteNow: async () => {
				t.get()?.openIn === "Tab" ? await T() : await D();
			},
			closed: () => {
				let e = n.get().kind;
				(e === "frame" || e === "waiting") && n.set({ kind: "main" });
			},
			later: () => e.windows.close($),
			snooze: () => {
				i = !0, c?.cancel(), e.messages.send(m.snooze, {}), e.windows.close($), f();
			},
			back: () => n.set({ kind: "main" }),
			retry: () => d ? _(d) : n.set({ kind: "main" }),
			openInBrowser: T,
			close: () => {
				e.windows.close($), n.set({ kind: "main" });
			}
		};
		e.windows.register($, () => /* @__PURE__ */ B(on, {
			volt: e,
			state: t,
			view: n,
			preview: r,
			actions: O,
			frame: l
		})), e.windows.register(sn, () => /* @__PURE__ */ B(lt, {
			volt: e,
			onPreview: () => h(!0)
		}));
	},
	deactivate() {
		dn?.();
	}
});
export { er as default };
