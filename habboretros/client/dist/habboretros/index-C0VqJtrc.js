// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Tabs"), a = /* @__PURE__ */ t("Input"), o = /* @__PURE__ */ t("Checkbox"), s = /* @__PURE__ */ t("LoadingSpinner"), c = /* @__PURE__ */ t("Dropdown"), l = /* @__PURE__ */ t("Slider"), u = /* @__PURE__ */ t("FurniImage"), d = /* @__PURE__ */ t("BadgeImage"), f = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), p = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), m = (e) => Object.freeze({
	kind: "request",
	name: e
}), h = ((e) => Object.freeze({ ...e }))({
	open: f("habboretros.open"),
	state: f("habboretros.state"),
	snooze: p("habboretros.snooze"),
	link: m("habboretros.link"),
	save: m("habboretros.save"),
	setup: m("habboretros.setup"),
	test: m("habboretros.test"),
	verify: m("habboretros.verify")
}), g = globalThis.__voltSharedModules.react, _ = (e, t) => e[t], v = /* @__PURE__ */ _(g, "useEffect"), y = /* @__PURE__ */ _(g, "useLayoutEffect"), b = /* @__PURE__ */ _(g, "useMemo"), x = /* @__PURE__ */ _(g, "useRef"), S = /* @__PURE__ */ _(g, "useState"), C = "habboretros.received", w = "habboretros", T = (e) => typeof e == "object" && !!e && e.type === "habboretros.vote" && typeof e.token == "string" && /^[A-Za-z0-9._~-]{1,200}$/.test(e.token), E = (e, t) => t === e.day || e.repeat && t % e.day === 0, D = (e, t) => e.milestones.filter((e) => E(e, t)).flatMap((e) => e.rewards), O = (e, t) => {
	for (let n = t; n <= t + 365; n++) if (D(e, n).length > 0) return n;
	return null;
}, k = 7, A = (e) => {
	let t = e.nextDay, n = O(e, t), r = n !== null && n - t < k ? n : t + k - 1, i = Math.max(1, r - k + 1), a = [];
	for (let n = i; n <= r; n++) a.push({
		day: n,
		done: n < t,
		next: n === t,
		bonus: D(e, n)
	});
	return a;
}, j = (e) => String(e).padStart(2, "0"), M = (e, t, n = Date.now()) => {
	let r = Math.max(0, Math.ceil((t.getTime() - n) / 6e4)), i = Math.floor(r / 60);
	return r < 1 ? e.text("habboretros.time.soon") : i === 0 ? e.text("habboretros.time.minutes", { minutes: r }) : e.text("habboretros.time.hours", {
		hours: i,
		minutes: j(r % 60)
	});
}, N = (e, t) => e.gameData.currency(t).name || e.text("habboretros.reward.points", { type: t }), P = (e, t) => {
	switch (t.kind) {
		case "Currency": return e.text("habboretros.reward.currency", {
			amount: t.amount.toLocaleString(),
			name: N(e, t.currency)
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
}, ee = {
	Granted: "habboretros.result.granted",
	Pending: "habboretros.outcome.pending",
	Rejected: "habboretros.outcome.rejected",
	AlreadyUsed: "habboretros.outcome.already_used",
	SharedConnection: "habboretros.outcome.shared_connection",
	AlreadyRewarded: "habboretros.outcome.already_rewarded",
	Expired: "habboretros.outcome.expired",
	Invalid: "habboretros.outcome.invalid",
	WrongServer: "habboretros.outcome.wrong_server",
	NotConfigured: "habboretros.outcome.not_configured",
	Unreachable: "habboretros.outcome.unreachable",
	RateLimited: "habboretros.outcome.rate_limited",
	SlowDown: "habboretros.outcome.slow_down"
}, te = (e) => {
	let t = new URL(e.asset("return.html"), window.location.href);
	return t.search = "", t.href;
}, ne = (e) => e.toLocaleTimeString([], {
	hour: "2-digit",
	minute: "2-digit"
}), F = globalThis.__voltSharedModules["react/jsx-runtime"], I = (e, t) => e[t], L = /* @__PURE__ */ I(F, "Fragment"), R = /* @__PURE__ */ I(F, "jsx"), z = /* @__PURE__ */ I(F, "jsxs"), B = (e) => e + e % 2, V = ({ children: e }) => {
	let t = x(null);
	return y(() => {
		let e = t.current, n = e?.firstElementChild;
		if (!e || !(n instanceof HTMLElement)) return;
		let r = () => {
			e.style.width = `${B(n.offsetWidth)}px`, e.style.height = `${B(n.offsetHeight)}px`;
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, []), /* @__PURE__ */ R("div", {
		className: "habboretros-pixel-box",
		ref: t,
		children: e
	});
}, H = (e, t, n) => Math.max(1, Math.min(n, Math.floor(t / e.width), Math.floor(t / e.height))), U = ({ src: e, room: t, largest: n }) => {
	let [r, i] = S(null), a = r?.src === e ? r : null, o = a ? H(a, t, n) : 1;
	return e ? /* @__PURE__ */ R(V, { children: /* @__PURE__ */ R("img", {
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
}, W = 40, G = ({ volt: e, reward: t, room: n }) => {
	switch (t.kind) {
		case "Currency": return /* @__PURE__ */ R(U, {
			src: e.gameData.currency(t.currency).iconUrl,
			room: n,
			largest: 4
		});
		case "Furni": return /* @__PURE__ */ R(U, {
			src: e.gameData.furni(t.furniClientId, t.wallFurni ? "wall" : "floor")?.iconUrl ?? "",
			room: n,
			largest: 2
		});
		case "Badge": return /* @__PURE__ */ R(V, { children: /* @__PURE__ */ R(d, {
			code: t.badge,
			scale: H({
				width: W,
				height: W
			}, n, 2)
		}) });
		case "Effect": return /* @__PURE__ */ R(U, {
			src: e.asset("img/effect.png"),
			room: n,
			largest: 3
		});
	}
}, re = (e, t) => t.kind === "Currency" ? t.amount.toLocaleString() : P(e, t), ie = ({ volt: e, reward: t, bonus: n, room: r = 56 }) => /* @__PURE__ */ z("div", {
	className: "habboretros-reward",
	"data-kind": t.kind,
	"data-bonus": n || void 0,
	title: P(e, t),
	children: [/* @__PURE__ */ R("div", {
		className: "habboretros-reward__art",
		style: { height: r },
		children: /* @__PURE__ */ R(G, {
			volt: e,
			reward: t,
			room: r
		})
	}), /* @__PURE__ */ R("div", {
		className: "habboretros-reward__label",
		"data-amount": t.kind === "Currency" || void 0,
		children: re(e, t)
	})]
}), ae = {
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
}, K = [
	-1,
	0,
	5
], q = null, oe = (e) => q ??= fetch(e.state.config("furnidata.url", "").replace("%timestamp%", String(Date.now()))).then((e) => e.json()).then((e) => [...(e.roomitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !1
})), ...(e.wallitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !0
}))]).catch(() => (q = null, [])), se = ({ volt: e, onPick: t }) => {
	let [n, r] = S(""), [i, o] = S(null);
	v(() => {
		n.length >= 2 && i === null && oe(e).then(o);
	}, [
		n,
		i,
		e
	]);
	let c = b(() => {
		let e = n.trim().toLowerCase();
		return !i || e.length < 2 ? [] : i.filter((t) => t.name.toLowerCase().includes(e) || t.className.toLowerCase().includes(e)).slice(0, 8);
	}, [i, n]);
	return /* @__PURE__ */ z("div", {
		className: "habboretros-search",
		children: [
			/* @__PURE__ */ R(a, {
				value: n,
				onChange: r,
				placeholder: e.text("habboretros.setup.furni_search"),
				maxLength: 40
			}),
			n.length >= 2 && i === null && /* @__PURE__ */ R(s, {}),
			c.length > 0 && /* @__PURE__ */ R("div", {
				className: "habboretros-search__list",
				children: c.map((e) => /* @__PURE__ */ z("button", {
					type: "button",
					className: "habboretros-search__item",
					onClick: () => {
						t(e), r("");
					},
					children: [/* @__PURE__ */ R("span", {
						className: "habboretros-search__art",
						children: /* @__PURE__ */ R(u, {
							typeId: e.id,
							kind: e.wall ? "wall" : "floor"
						})
					}), /* @__PURE__ */ R("span", {
						className: "habboretros-search__name",
						children: e.name
					})]
				}, `${e.wall}-${e.id}`))
			})
		]
	});
}, J = (e, t) => {
	let n = Number.parseInt(e, 10);
	return Number.isFinite(n) ? n : t;
}, ce = ({ volt: e, bonus: t, onAdd: n }) => {
	let [i, s] = S({
		...ae,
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
	})), d = [...K, ...K.includes(i.currency) ? [] : [i.currency]].map((t) => ({
		value: t,
		label: N(e, t)
	})), f = i.kind === "Currency" && i.amount > 0 || i.kind === "Furni" && i.furniName !== "" && i.amount >= 1 && i.amount <= 100 || i.kind === "Badge" && i.badge.trim() !== "" || i.kind === "Effect" && i.effectId > 0 && i.effectSeconds > 0;
	return /* @__PURE__ */ z("div", {
		className: "habboretros-form",
		children: [
			/* @__PURE__ */ z("div", {
				className: "habboretros-form__row",
				children: [t && /* @__PURE__ */ z("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.day") }), /* @__PURE__ */ R(a, {
						type: "number",
						value: String(i.day),
						onChange: (e) => l({ day: Math.min(365, Math.max(2, J(e, 7))) })
					})]
				}), /* @__PURE__ */ z("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.kind") }), /* @__PURE__ */ R(c, {
						options: u,
						value: i.kind,
						onChange: (e) => l({
							kind: e,
							amount: e === "Currency" ? 100 : 1
						})
					})]
				})]
			}),
			i.kind === "Currency" && /* @__PURE__ */ z("div", {
				className: "habboretros-form__row",
				children: [
					/* @__PURE__ */ z("label", {
						className: "habboretros-field",
						children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.currency") }), /* @__PURE__ */ R(c, {
							options: d,
							value: i.currency,
							onChange: (e) => l({ currency: e })
						})]
					}),
					/* @__PURE__ */ z("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.type") }), /* @__PURE__ */ R(a, {
							type: "number",
							value: String(i.currency),
							onChange: (e) => l({ currency: Math.max(-1, J(e, -1)) })
						})]
					}),
					/* @__PURE__ */ z("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ R(a, {
							type: "number",
							value: String(i.amount),
							onChange: (e) => l({ amount: Math.max(1, J(e, 1)) })
						})]
					})
				]
			}),
			i.kind === "Furni" && /* @__PURE__ */ z(L, { children: [i.furniName !== "" && /* @__PURE__ */ z("div", {
				className: "habboretros-form__picked",
				children: [/* @__PURE__ */ R("span", {
					className: "habboretros-list__art",
					children: /* @__PURE__ */ R(G, {
						volt: e,
						reward: {
							...i,
							amount: 1
						},
						room: 32
					})
				}), P(e, {
					...i,
					amount: 1
				})]
			}), /* @__PURE__ */ z("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ R(se, {
					volt: e,
					onPick: (e) => l({
						furniName: e.className,
						furniClientId: e.id,
						wallFurni: e.wall,
						furniId: 0
					})
				}), /* @__PURE__ */ z("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ R(a, {
						type: "number",
						value: String(i.amount),
						onChange: (e) => l({ amount: Math.min(100, Math.max(1, J(e, 1))) })
					})]
				})]
			})] }),
			i.kind === "Badge" && /* @__PURE__ */ z("label", {
				className: "habboretros-field",
				children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.badge") }), /* @__PURE__ */ R(a, {
					value: i.badge,
					maxLength: 35,
					onChange: (e) => l({ badge: e.toUpperCase().replace(/\s/g, "") })
				})]
			}),
			i.kind === "Effect" && /* @__PURE__ */ z("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ z("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.effect") }), /* @__PURE__ */ R(a, {
						type: "number",
						value: String(i.effectId || ""),
						onChange: (e) => l({ effectId: Math.max(0, J(e, 0)) })
					})]
				}), /* @__PURE__ */ z("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.minutes") }), /* @__PURE__ */ R(a, {
						type: "number",
						value: String(Math.round(i.effectSeconds / 60)),
						onChange: (e) => l({ effectSeconds: Math.max(1, J(e, 60)) * 60 })
					})]
				})]
			}),
			/* @__PURE__ */ z("div", {
				className: "habboretros-form__row habboretros-form__row--end",
				children: [t && /* @__PURE__ */ R(o, {
					checked: i.repeat,
					onChange: (e) => l({ repeat: e }),
					label: e.text("habboretros.setup.repeat")
				}), /* @__PURE__ */ R(r, {
					variant: "secondary",
					disabled: !f,
					onClick: () => n(i),
					children: e.text("habboretros.setup.add")
				})]
			})
		]
	});
}, le = ({ volt: e, rewards: t, onRemove: n }) => t.length === 0 ? /* @__PURE__ */ R("div", {
	className: "habboretros-empty",
	children: e.text("habboretros.setup.no_rewards")
}) : /* @__PURE__ */ R("ul", {
	className: "habboretros-list",
	children: t.map(({ reward: t, index: r }) => /* @__PURE__ */ z("li", {
		className: "habboretros-list__item",
		children: [
			/* @__PURE__ */ R("span", {
				className: "habboretros-list__art",
				children: /* @__PURE__ */ R(G, {
					volt: e,
					reward: t,
					room: 32
				})
			}),
			/* @__PURE__ */ z("span", {
				className: "habboretros-list__name",
				children: [P(e, t), t.day > 0 && /* @__PURE__ */ R("small", { children: e.text(t.repeat ? "habboretros.setup.every_day" : "habboretros.setup.on_day", { day: t.day }) })]
			}),
			/* @__PURE__ */ R("button", {
				type: "button",
				className: "habboretros-list__remove",
				onClick: () => n(r),
				"aria-label": e.text("habboretros.setup.remove"),
				children: "×"
			})
		]
	}, r))
}), ue = ({ volt: e, value: t }) => {
	if (!t) return /* @__PURE__ */ R(L, { children: e.text("habboretros.setup.not_saved") });
	let [n, r = ""] = e.text("habboretros.setup.saved_as", { value: "\0" }).split("\0");
	return /* @__PURE__ */ z(L, { children: [
		n,
		/* @__PURE__ */ R("code", {
			className: "habboretros-mask",
			children: t
		}),
		r
	] });
}, Y = ({ label: e, hint: t, children: n }) => /* @__PURE__ */ z("label", {
	className: "habboretros-field",
	children: [
		/* @__PURE__ */ R("span", { children: e }),
		n,
		t && /* @__PURE__ */ R("small", { children: t })
	]
}), de = ({ volt: e, onPreview: t }) => {
	let [u, d] = S("connection"), [f, p] = S(null), [m, g] = S(null), [_, y] = S(null), [b, x] = S(null), [C, w] = S(!1), T = te(e), E = (e) => {
		p(e), g({
			...e,
			apiKey: "",
			secret: ""
		});
	};
	v(() => {
		e.messages.request(h.setup, {}).then((t) => t.ok && t.setup ? E(t.setup) : y({
			tone: "bad",
			text: e.text(`habboretros.setup.error.${t.error}`)
		})).catch(() => y({
			tone: "bad",
			text: e.text("habboretros.setup.error.no_answer")
		}));
	}, [e]);
	let D = [
		"connection",
		"behaviour",
		"rewards",
		"preview"
	].map((t) => ({
		id: t,
		label: e.text(`habboretros.setup.tab.${t}`)
	}));
	if (!m || !f) return /* @__PURE__ */ R(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ R("div", {
			className: "habboretros-setup",
			children: _ ? /* @__PURE__ */ R("div", {
				className: "habboretros-status",
				"data-tone": _.tone,
				children: _.text
			}) : /* @__PURE__ */ R(s, {})
		})
	});
	let O = (e) => g({
		...m,
		...e
	}), k = m.rewards.map((e, t) => ({
		reward: e,
		index: t
	})), A = (e) => O({ rewards: m.rewards.filter((t, n) => n !== e) }), j = (e) => O({ rewards: [...m.rewards, e].sort((e, t) => e.day - t.day) }), M = async () => {
		y({
			tone: "busy",
			text: e.text("habboretros.setup.saving")
		});
		try {
			let t = await e.messages.request(h.save, m);
			t.ok && t.setup ? (E(t.setup), y({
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
	}, N = async () => {
		x("busy");
		try {
			x(await e.messages.request(h.test, { apiKey: m.apiKey }));
		} catch {
			x({
				ok: !1,
				error: "no_answer",
				message: "",
				server: null
			});
		}
	}, P = async () => {
		await navigator.clipboard?.writeText(T), w(!0);
	}, ee = [
		"Daily",
		"EveryLogin",
		"Never"
	].map((t) => ({
		value: t,
		label: e.text(`habboretros.setup.popup.${t.toLowerCase()}`)
	})), ne = ["Window", "Tab"].map((t) => ({
		value: t,
		label: e.text(`habboretros.setup.open.${t.toLowerCase()}`)
	}));
	return /* @__PURE__ */ R(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ z("div", {
			className: "habboretros-setup",
			children: [
				/* @__PURE__ */ R(i, {
					tabs: D,
					active: u,
					onChange: (e) => d(e)
				}),
				/* @__PURE__ */ z("div", {
					className: "habboretros-setup__page",
					children: [
						u === "connection" && /* @__PURE__ */ z(L, { children: [
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.slug"),
								hint: e.text("habboretros.setup.slug_hint"),
								children: /* @__PURE__ */ R(a, {
									value: m.slug,
									maxLength: 64,
									onChange: (e) => O({ slug: e.trim().toLowerCase() }),
									placeholder: "my-hotel"
								})
							}),
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.api_key"),
								hint: /* @__PURE__ */ R(ue, {
									volt: e,
									value: f.apiKey
								}),
								children: /* @__PURE__ */ R(a, {
									value: m.apiKey,
									maxLength: 190,
									onChange: (e) => O({ apiKey: e.trim() }),
									placeholder: "hrk_..."
								})
							}),
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.secret"),
								hint: /* @__PURE__ */ R(ue, {
									volt: e,
									value: f.secret
								}),
								children: /* @__PURE__ */ R(a, {
									value: m.secret,
									maxLength: 190,
									onChange: (e) => O({ secret: e.trim() }),
									placeholder: "hrus_..."
								})
							}),
							/* @__PURE__ */ z("div", {
								className: "habboretros-field",
								children: [
									/* @__PURE__ */ R("span", { children: e.text("habboretros.setup.return_url") }),
									/* @__PURE__ */ z("div", {
										className: "habboretros-copy",
										children: [/* @__PURE__ */ R("code", { children: T }), /* @__PURE__ */ R(r, {
											variant: "secondary",
											onClick: P,
											children: e.text(C ? "habboretros.setup.copied" : "habboretros.setup.copy")
										})]
									}),
									/* @__PURE__ */ R("small", { children: e.text("habboretros.setup.return_hint") })
								]
							}),
							/* @__PURE__ */ z("div", {
								className: "habboretros-test",
								children: [
									/* @__PURE__ */ R(r, {
										variant: "secondary",
										onClick: N,
										disabled: b === "busy",
										children: e.text("habboretros.setup.test")
									}),
									b === "busy" && /* @__PURE__ */ R(s, {}),
									b && b !== "busy" && /* @__PURE__ */ R("div", {
										className: "habboretros-status",
										"data-tone": b.ok ? "good" : "bad",
										children: b.ok && b.server ? e.text("habboretros.setup.test_ok", {
											name: b.server.name,
											rank: b.server.rank,
											votes: b.server.votesToday
										}) : `${e.text(`habboretros.setup.error.${b.error}`)} ${b.message}`.trim()
									})
								]
							})
						] }),
						u === "behaviour" && /* @__PURE__ */ z(L, { children: [
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.popup"),
								children: /* @__PURE__ */ R(c, {
									options: ee,
									value: m.popup,
									onChange: (e) => O({ popup: e })
								})
							}),
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.delay", { seconds: m.popupDelaySeconds }),
								children: /* @__PURE__ */ R(l, {
									value: m.popupDelaySeconds,
									min: 0,
									max: 60,
									onChange: (e) => O({ popupDelaySeconds: e })
								})
							}),
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.open_in"),
								hint: e.text("habboretros.setup.open_hint"),
								children: /* @__PURE__ */ R(c, {
									options: ne,
									value: m.openIn,
									onChange: (e) => O({ openIn: e })
								})
							}),
							/* @__PURE__ */ R(Y, {
								label: e.text("habboretros.setup.grace", { hours: m.graceHours }),
								hint: e.text("habboretros.setup.grace_hint"),
								children: /* @__PURE__ */ R(l, {
									value: m.graceHours,
									min: 24,
									max: 72,
									onChange: (e) => O({ graceHours: e })
								})
							}),
							/* @__PURE__ */ R(o, {
								checked: m.toolbar,
								onChange: (e) => O({ toolbar: e }),
								label: e.text("habboretros.setup.toolbar")
							}),
							/* @__PURE__ */ R(o, {
								checked: m.bubbleAlert,
								onChange: (e) => O({ bubbleAlert: e }),
								label: e.text("habboretros.setup.bubble")
							})
						] }),
						u === "rewards" && /* @__PURE__ */ z(L, { children: [
							/* @__PURE__ */ R("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.every_vote")
							}),
							/* @__PURE__ */ R(le, {
								volt: e,
								rewards: k.filter(({ reward: e }) => e.day === 0),
								onRemove: A
							}),
							/* @__PURE__ */ R(ce, {
								volt: e,
								bonus: !1,
								onAdd: j
							}),
							/* @__PURE__ */ R("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.bonuses")
							}),
							/* @__PURE__ */ R(le, {
								volt: e,
								rewards: k.filter(({ reward: e }) => e.day > 0),
								onRemove: A
							}),
							/* @__PURE__ */ R(ce, {
								volt: e,
								bonus: !0,
								onAdd: j
							})
						] }),
						u === "preview" && /* @__PURE__ */ z("div", {
							className: "habboretros-preview",
							children: [/* @__PURE__ */ R("div", { children: e.text("habboretros.setup.preview_text") }), /* @__PURE__ */ R(r, {
								variant: "secondary",
								onClick: t,
								children: e.text("habboretros.setup.preview")
							})]
						})
					]
				}),
				/* @__PURE__ */ z("div", {
					className: "habboretros-setup__footer",
					children: [_ && /* @__PURE__ */ R("div", {
						className: "habboretros-status",
						"data-tone": _.tone,
						children: _.text
					}), /* @__PURE__ */ R(r, {
						variant: "primary",
						onClick: M,
						disabled: _?.tone === "busy",
						children: e.text("habboretros.setup.save")
					})]
				})
			]
		})
	});
}, et = () => {
	let [e, t] = S(Date.now());
	return v(() => {
		let e = window.setInterval(() => t(Date.now()), 3e4);
		return () => window.clearInterval(e);
	}, []), e;
}, X = ({ volt: e, name: t }) => /* @__PURE__ */ R("img", {
	className: "habboretros-icon",
	src: e.asset(`img/${t}.png`),
	alt: "",
	draggable: !1
}), Z = ({ volt: e, rewards: t, bonus: n, room: r }) => /* @__PURE__ */ R("div", {
	className: "habboretros-rewards",
	"data-count": Math.min(t.length, 4),
	children: t.map((t, i) => /* @__PURE__ */ R(ie, {
		volt: e,
		reward: t,
		bonus: n,
		room: r
	}, i))
}), tt = ({ volt: e, state: t }) => {
	let n = A(t), r = O(t, t.nextDay), i;
	return i = r === null ? e.text("habboretros.streak.keep") : r === t.nextDay ? e.text("habboretros.streak.bonus_today") : e.text("habboretros.streak.bonus_in", { days: r - t.streak }), /* @__PURE__ */ z("section", {
		className: "habboretros-streak",
		children: [/* @__PURE__ */ z("div", {
			className: "habboretros-streak__head",
			children: [
				/* @__PURE__ */ R(X, {
					volt: e,
					name: "flame"
				}),
				/* @__PURE__ */ z("div", {
					className: "habboretros-streak__title",
					children: [/* @__PURE__ */ R("div", {
						className: "habboretros-streak__count",
						children: t.streak === 0 ? e.text("habboretros.streak.none") : e.text(t.streak === 1 ? "habboretros.streak.day" : "habboretros.streak.days", { days: t.streak })
					}), /* @__PURE__ */ R("div", {
						className: "habboretros-streak__hint",
						children: i
					})]
				}),
				t.bestStreak > 0 && /* @__PURE__ */ R("div", {
					className: "habboretros-streak__best",
					children: e.text("habboretros.streak.best", { days: t.bestStreak })
				})
			]
		}), /* @__PURE__ */ R("ol", {
			className: "habboretros-track",
			children: n.map((t) => /* @__PURE__ */ z("li", {
				className: "habboretros-track__day",
				"data-done": t.done || void 0,
				"data-next": t.next || void 0,
				"data-bonus": t.bonus.length > 0 || void 0,
				children: [/* @__PURE__ */ R("div", {
					className: "habboretros-track__node",
					children: t.bonus.length > 0 ? /* @__PURE__ */ R(G, {
						volt: e,
						reward: t.bonus[0],
						room: 28
					}) : t.done ? /* @__PURE__ */ R(X, {
						volt: e,
						name: "tick"
					}) : /* @__PURE__ */ R("span", { children: t.day })
				}), /* @__PURE__ */ R("div", {
					className: "habboretros-track__label",
					children: t.next ? e.text("habboretros.streak.today") : e.text("habboretros.streak.day_short", { day: t.day })
				})]
			}, t.day))
		})]
	});
}, nt = ({ volt: e, state: t, actions: n, preview: i }) => {
	let a = et();
	if (!t.configured) return /* @__PURE__ */ R(Q, {
		volt: e,
		icon: "info",
		title: e.text("habboretros.not_set_up.title"),
		text: e.text("habboretros.not_set_up.text"),
		children: /* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})
	});
	let o = t.canVote || i, s = t.milestones.length > 0 ? A(t).find((e) => e.next)?.bonus ?? [] : [];
	return /* @__PURE__ */ z(L, { children: [
		/* @__PURE__ */ z("section", {
			className: "habboretros-hero",
			"data-voted": !o || void 0,
			children: [/* @__PURE__ */ R("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}), o ? /* @__PURE__ */ z(L, { children: [
				/* @__PURE__ */ R("div", {
					className: "habboretros-hero__kicker",
					children: e.text("habboretros.main.kicker")
				}),
				/* @__PURE__ */ R(Z, {
					volt: e,
					rewards: t.today,
					room: 64
				}),
				s.length > 0 && /* @__PURE__ */ z("div", {
					className: "habboretros-hero__bonus",
					children: [/* @__PURE__ */ R("span", { children: e.text("habboretros.main.bonus_today") }), /* @__PURE__ */ R(Z, {
						volt: e,
						rewards: s,
						bonus: !0,
						room: 36
					})]
				})
			] }) : /* @__PURE__ */ z(L, { children: [
				/* @__PURE__ */ R(X, {
					volt: e,
					name: "voted"
				}),
				/* @__PURE__ */ R("div", {
					className: "habboretros-hero__title",
					children: e.text("habboretros.voted.title")
				}),
				/* @__PURE__ */ R("div", {
					className: "habboretros-hero__time",
					children: e.text("habboretros.voted.next", { time: M(e, new Date(t.nextVoteAt), a) })
				})
			] })]
		}),
		/* @__PURE__ */ R(tt, {
			volt: e,
			state: t
		}),
		/* @__PURE__ */ R("div", {
			className: "habboretros-actions",
			children: o ? /* @__PURE__ */ z(L, { children: [/* @__PURE__ */ R("div", {
				className: "habboretros-actions__main",
				children: /* @__PURE__ */ R(r, {
					variant: "primary",
					onClick: n.voteNow,
					children: e.text("habboretros.main.vote")
				})
			}), /* @__PURE__ */ z("div", {
				className: "habboretros-actions__row",
				children: [/* @__PURE__ */ R(r, {
					variant: "secondary",
					onClick: n.later,
					children: e.text("habboretros.main.later")
				}), /* @__PURE__ */ R(r, {
					variant: "secondary",
					onClick: n.snooze,
					children: e.text("habboretros.main.snooze")
				})]
			})] }) : /* @__PURE__ */ R("div", {
				className: "habboretros-actions__row",
				children: /* @__PURE__ */ R(r, {
					variant: "secondary",
					onClick: n.close,
					children: e.text("habboretros.close")
				})
			})
		})
	] });
}, Q = ({ volt: e, icon: t, title: n, text: r, children: i }) => /* @__PURE__ */ z("div", {
	className: "habboretros-notice",
	"data-icon": t,
	children: [
		/* @__PURE__ */ R("div", {
			className: "habboretros-notice__badge",
			children: /* @__PURE__ */ R(X, {
				volt: e,
				name: t
			})
		}),
		/* @__PURE__ */ R("div", {
			className: "habboretros-notice__title",
			children: n
		}),
		/* @__PURE__ */ R("div", {
			className: "habboretros-notice__text",
			children: r
		}),
		/* @__PURE__ */ R("div", {
			className: "habboretros-actions__row",
			children: i
		})
	]
}), rt = ({ volt: e, url: t, actions: n }) => /* @__PURE__ */ z("div", {
	className: "habboretros-frame",
	children: [/* @__PURE__ */ R("div", {
		className: "habboretros-frame__box",
		children: /* @__PURE__ */ R("iframe", {
			src: t,
			title: "HabboRetros",
			sandbox: "allow-scripts allow-forms allow-same-origin allow-popups",
			referrerPolicy: "no-referrer"
		})
	}), /* @__PURE__ */ z("div", {
		className: "habboretros-actions__row",
		children: [/* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: n.back,
			children: e.text("habboretros.frame.back")
		}), /* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: n.openInBrowser,
			children: e.text("habboretros.frame.browser")
		})]
	})]
}), it = ({ volt: e, answer: t, actions: n }) => /* @__PURE__ */ z(L, { children: [
	/* @__PURE__ */ z("section", {
		className: "habboretros-hero",
		"data-result": !0,
		children: [
			/* @__PURE__ */ R("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}),
			/* @__PURE__ */ R("div", {
				className: "habboretros-burst",
				"aria-hidden": !0,
				children: Array.from({ length: 12 }, (e, t) => /* @__PURE__ */ R("i", {}, t))
			}),
			/* @__PURE__ */ R("div", {
				className: "habboretros-hero__title",
				children: e.text("habboretros.result.title")
			}),
			/* @__PURE__ */ R(Z, {
				volt: e,
				rewards: t.rewards,
				room: 64
			}),
			/* @__PURE__ */ R("div", {
				className: "habboretros-hero__day",
				children: e.text("habboretros.result.streak", { day: t.streak })
			})
		]
	}),
	t.bonus.length > 0 && /* @__PURE__ */ z("section", {
		className: "habboretros-bonus",
		children: [/* @__PURE__ */ z("div", {
			className: "habboretros-bonus__title",
			children: [/* @__PURE__ */ R(X, {
				volt: e,
				name: "gift"
			}), e.text("habboretros.result.bonus", { day: t.streak })]
		}), /* @__PURE__ */ R(Z, {
			volt: e,
			rewards: t.bonus,
			bonus: !0,
			room: 80
		})]
	}),
	/* @__PURE__ */ R("div", {
		className: "habboretros-next",
		children: e.text("habboretros.result.next", { time: ne(new Date(t.nextVoteAt)) })
	}),
	/* @__PURE__ */ R("div", {
		className: "habboretros-actions",
		children: /* @__PURE__ */ R("div", {
			className: "habboretros-actions__main",
			children: /* @__PURE__ */ R(r, {
				variant: "primary",
				onClick: n.close,
				children: e.text("habboretros.result.done")
			})
		})
	})
] }), at = /* @__PURE__ */ new Set([
	"Pending",
	"Expired",
	"Invalid",
	"Unreachable",
	"RateLimited",
	"SlowDown",
	"no_answer",
	"link_failed",
	"popup_blocked"
]), ot = ({ volt: e, code: t, actions: n }) => {
	let i = ee[t] ?? `habboretros.problem.${t}`, a = e.text(i) === i ? "habboretros.problem.other" : i;
	return /* @__PURE__ */ z(Q, {
		volt: e,
		icon: t === "Pending" ? "clock" : t === "SharedConnection" || t === "AlreadyRewarded" || t === "AlreadyUsed" ? "info" : "warning",
		title: e.text(`${a}_title`),
		text: e.text(a),
		children: [at.has(t) && /* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: n.back,
			children: e.text("habboretros.try_again")
		}), /* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})]
	});
}, st = ({ volt: e, state: t, view: i, preview: a, actions: o }) => {
	let c = t.use(), l = i.use(), u = a.use(), d = c?.hotelName || e.state.config("hotel.name", "") || e.text("habboretros.the_hotel"), f;
	return f = c ? l.kind === "main" ? /* @__PURE__ */ R(nt, {
		volt: e,
		state: c,
		actions: o,
		preview: u
	}) : l.kind === "frame" ? /* @__PURE__ */ R(rt, {
		volt: e,
		url: l.url,
		actions: o
	}) : l.kind === "waiting" ? /* @__PURE__ */ z(Q, {
		volt: e,
		icon: "tab",
		title: e.text("habboretros.waiting.title"),
		text: e.text("habboretros.waiting.text"),
		children: [/* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: o.openInBrowser,
			children: e.text("habboretros.waiting.again")
		}), /* @__PURE__ */ R(r, {
			variant: "secondary",
			onClick: o.back,
			children: e.text("habboretros.frame.back")
		})]
	}) : l.kind === "checking" ? /* @__PURE__ */ z("div", {
		className: "habboretros-checking",
		children: [/* @__PURE__ */ R(s, {}), /* @__PURE__ */ R("div", { children: e.text("habboretros.checking") })]
	}) : l.kind === "result" && l.answer.outcome === "Granted" ? /* @__PURE__ */ R(it, {
		volt: e,
		answer: l.answer,
		actions: o
	}) : l.kind === "result" ? /* @__PURE__ */ R(ot, {
		volt: e,
		code: l.answer.outcome,
		actions: o
	}) : /* @__PURE__ */ R(ot, {
		volt: e,
		code: l.code,
		actions: o
	}) : /* @__PURE__ */ R(s, {}), /* @__PURE__ */ R(n, {
		title: e.text("habboretros.title", { hotel: d }),
		width: l.kind === "frame" ? 460 : 400,
		children: /* @__PURE__ */ R("div", {
			className: "habboretros",
			"data-view": l.kind,
			children: f
		})
	});
}, $ = "habboretros.main", ct = "habboretros.setup", lt = null, ut = e({
	activate(e) {
		let t = e.store(null), n = e.store({ kind: "main" }), r = e.store(!1), i = !1, a = null, o = null, s = null, c = () => {
			let n = t.get(), r = !!n && n.configured && n.toolbar && n.canVote && !i;
			r && !a ? (a = e.toolbar.add({
				id: "habboretros.button",
				icon: e.asset("img/icon.png"),
				label: "habboretros.toolbar",
				order: 30,
				onClick: () => u()
			}), a.setBadge(1)) : !r && a && (a.remove(), a = null);
		}, l = () => {
			o?.cancel(), o = null;
			let n = t.get();
			if (!n || n.canVote || !n.configured) return;
			let r = new Date(n.nextVoteAt).getTime() - Date.now();
			o = e.timers.after(Math.max(1e3, Math.min(r + 1e3, 2 ** 31 - 1)), () => {
				let e = t.get();
				e && !e.canVote && new Date(e.nextVoteAt).getTime() <= Date.now() && t.set({
					...e,
					canVote: !0,
					popup: !1
				}), c();
			});
		}, u = (t = !1) => {
			r.set(t), n.get().kind !== "frame" && n.get().kind !== "checking" && n.set({ kind: "main" }), e.windows.open($);
		};
		e.messages.on(h.state, (n) => {
			t.set(n), c(), l(), n.popup && !i && (s?.cancel(), s = e.timers.after(n.popupDelaySeconds * 1e3, () => {
				t.get()?.canVote && !i && !e.windows.isOpen($) && u();
			}));
		}), e.messages.on(h.open, ({ view: t }) => t === "Setup" ? e.windows.open(ct) : u());
		let d = async (t) => {
			n.set({ kind: "checking" }), e.windows.open($);
			try {
				let r = await e.messages.request(h.verify, { token: t });
				n.set({
					kind: "result",
					answer: r
				}), r.outcome === "Granted" && e.sounds.play("credits");
			} catch {
				n.set({
					kind: "problem",
					code: "no_answer"
				});
			}
		}, f = () => n.get().kind === "frame" || n.get().kind === "waiting", p = (e) => {
			e.origin === window.location.origin && T(e.data) && f() && (e.source?.postMessage({ type: C }, window.location.origin), d(e.data.token));
		}, m = typeof BroadcastChannel == "function" ? new BroadcastChannel(w) : null;
		window.addEventListener("message", p), m?.addEventListener("message", (e) => {
			T(e.data) && f() && (m?.postMessage({ type: C }), d(e.data.token));
		}), lt = () => {
			window.removeEventListener("message", p), m?.close();
		};
		let g = async () => {
			try {
				let t = await e.messages.request(h.link, {});
				return t.ok || n.set({
					kind: "problem",
					code: t.error === "not_configured" ? "NotConfigured" : "link_failed"
				}), t.ok ? t.url : null;
			} catch {
				return n.set({
					kind: "problem",
					code: "no_answer"
				}), null;
			}
		}, _ = async () => {
			let e = window.open("about:blank", "_blank");
			n.set({ kind: "waiting" });
			let t = await g();
			t ? e ? (e.opener = null, e.location.href = t) : n.set({
				kind: "problem",
				code: "popup_blocked"
			}) : e?.close();
		}, v = {
			voteNow: async () => {
				if (t.get()?.openIn === "Tab") {
					await _();
					return;
				}
				let e = await g();
				e && n.set({
					kind: "frame",
					url: e
				});
			},
			later: () => e.windows.close($),
			snooze: () => {
				i = !0, s?.cancel(), e.messages.send(h.snooze, {}), e.windows.close($), c();
			},
			back: () => n.set({ kind: "main" }),
			openInBrowser: _,
			close: () => {
				e.windows.close($), n.set({ kind: "main" });
			}
		};
		e.windows.register($, () => /* @__PURE__ */ R(st, {
			volt: e,
			state: t,
			view: n,
			preview: r,
			actions: v
		})), e.windows.register(ct, () => /* @__PURE__ */ R(de, {
			volt: e,
			onPreview: () => u(!0)
		}));
	},
	deactivate() {
		lt?.();
	}
});
export { ut as default };
