// ../../../../habboretros/official-plugins/habboretros/client/source/node_modules/volt-plugin-sdk/index.js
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
}), h = globalThis.__voltSharedModules.react, g = (e, t) => e[t], _ = /* @__PURE__ */ g(h, "useEffect"), v = /* @__PURE__ */ g(h, "useLayoutEffect"), y = /* @__PURE__ */ g(h, "useMemo"), b = /* @__PURE__ */ g(h, "useRef"), x = /* @__PURE__ */ g(h, "useState"), S = "habboretros.received", C = /^[A-Za-z0-9._~-]{1,2048}$/, w = (e) => typeof e == "object" && !!e && e.type === "habboretros.vote" && typeof e.token == "string" && C.test(e.token), T = "habboretros.attempt", E = "habboretros.vote.", D = "test", O = () => j(D), k = ["habboretros.attempt.", "habboretros.token."], A = () => {
	let e = crypto.getRandomValues(/* @__PURE__ */ new Uint32Array(4)).join("-");
	try {
		sessionStorage.setItem(T, e);
	} catch {}
	return e;
}, j = (e) => {
	try {
		return new BroadcastChannel(E + e);
	} catch {
		return null;
	}
}, ee = () => {
	try {
		sessionStorage.removeItem(T);
	} catch {}
}, M = () => {
	try {
		for (let e of Object.keys(localStorage)) k.some((t) => e.startsWith(t)) && localStorage.removeItem(e);
	} catch {}
}, N = (e, t) => e.milestones.flatMap((e) => e.rewards).filter((e) => t === e.day || e.repeat && t % e.day === 0), P = (e, t) => {
	for (let n = t; n <= t + 365; n++) if (N(e, n).length > 0) return n;
	return null;
}, F = 7, I = (e) => {
	let t = e.nextDay, n = P(e, t), r = n !== null && n - t < F ? n : t + F - 1, i = Math.max(1, r - F + 1), a = [];
	for (let n = i; n <= r; n++) a.push({
		day: n,
		done: n < t,
		next: n === t,
		bonus: N(e, n)
	});
	return a;
}, te = (e) => String(e).padStart(2, "0"), L = (e, t, n = Date.now()) => {
	let r = Math.max(0, Math.ceil((t.getTime() - n) / 6e4)), i = Math.floor(r / 60);
	return r < 1 ? e.text("habboretros.time.soon") : i === 0 ? e.text("habboretros.time.minutes", { minutes: r }) : e.text("habboretros.time.hours", {
		hours: i,
		minutes: te(r % 60)
	});
}, R = (e, t) => e.gameData.currency(t).name || e.text("habboretros.reward.points", { type: t }), z = (e, t) => {
	switch (t.kind) {
		case "Currency": return e.text("habboretros.reward.currency", {
			amount: t.amount.toLocaleString(),
			name: R(e, t.currency)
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
}, ne = {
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
}, re = (e) => {
	let t = new URL(e.asset("return.html"), window.location.href);
	return t.search = "", t.href;
}, ie = (e) => e.toLocaleTimeString([], {
	hour: "2-digit",
	minute: "2-digit"
}), B = globalThis.__voltSharedModules["react/jsx-runtime"], V = (e, t) => e[t], H = /* @__PURE__ */ V(B, "Fragment"), U = /* @__PURE__ */ V(B, "jsx"), W = /* @__PURE__ */ V(B, "jsxs"), ae = (e) => e + e % 2, oe = ({ children: e }) => {
	let t = b(null);
	return v(() => {
		let e = t.current, n = e?.firstElementChild;
		if (!e || !(n instanceof HTMLElement)) return;
		let r = () => {
			e.style.width = `${ae(n.offsetWidth)}px`, e.style.height = `${ae(n.offsetHeight)}px`;
		}, i = new ResizeObserver(r);
		return r(), i.observe(n), () => i.disconnect();
	}, []), /* @__PURE__ */ U("div", {
		className: "habboretros-pixel-box",
		ref: t,
		children: e
	});
}, se = (e, t, n) => Math.max(1, Math.min(n, Math.floor(t / e.width), Math.floor(t / e.height))), G = ({ src: e, room: t, largest: n }) => {
	let [r, i] = x(null), a = r?.src === e ? r : null, o = a ? se(a, t, n) : 1;
	return e ? /* @__PURE__ */ U(oe, { children: /* @__PURE__ */ U("img", {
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
}, ce = 40, le = ({ volt: e, typeId: t, wall: n, room: r }) => /* @__PURE__ */ U(G, {
	src: e.gameData.furni(t, n ? "wall" : "floor")?.iconUrl ?? "",
	room: r,
	largest: 2
}), K = ({ volt: e, reward: t, room: n }) => {
	switch (t.kind) {
		case "Currency": return /* @__PURE__ */ U(G, {
			src: e.gameData.currency(t.currency).iconUrl,
			room: n,
			largest: 4
		});
		case "Furni": return /* @__PURE__ */ U(le, {
			volt: e,
			typeId: t.furniClientId,
			wall: t.wallFurni,
			room: n
		});
		case "Badge": return /* @__PURE__ */ U(oe, { children: /* @__PURE__ */ U(u, {
			code: t.badge,
			scale: se({
				width: ce,
				height: ce
			}, n, 2)
		}) });
		case "Effect": return /* @__PURE__ */ U(G, {
			src: e.asset("img/effect.png"),
			room: n,
			largest: 3
		});
	}
}, ue = (e, t) => t.kind === "Currency" ? t.amount.toLocaleString() : z(e, t), de = ({ volt: e, reward: t, bonus: n, room: r = 56 }) => /* @__PURE__ */ W("div", {
	className: "habboretros-reward",
	"data-kind": t.kind,
	"data-bonus": n || void 0,
	title: z(e, t),
	children: [/* @__PURE__ */ U("div", {
		className: "habboretros-reward__art",
		style: { height: r },
		children: /* @__PURE__ */ U(K, {
			volt: e,
			reward: t,
			room: r
		})
	}), /* @__PURE__ */ U("div", {
		className: "habboretros-reward__label",
		"data-amount": t.kind === "Currency" || void 0,
		children: ue(e, t)
	})]
}), et = {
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
}, tt = [
	-1,
	0,
	5
], nt = null, rt = (e) => nt ??= fetch(e.state.config("furnidata.url", "").replace("%timestamp%", String(Date.now()))).then((e) => e.json()).then((e) => [...(e.roomitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !1
})), ...(e.wallitemtypes?.furnitype ?? []).map((e) => ({
	id: e.id,
	className: e.classname,
	name: e.name || e.classname,
	wall: !0
}))]).catch(() => (nt = null, [])), it = ({ volt: e, onPick: t }) => {
	let [n, r] = x(""), [i, o] = x(null);
	_(() => {
		n.length >= 2 && i === null && rt(e).then(o);
	}, [
		n,
		i,
		e
	]);
	let c = y(() => {
		let e = n.trim().toLowerCase();
		return !i || e.length < 2 ? [] : i.filter((t) => t.name.toLowerCase().includes(e) || t.className.toLowerCase().includes(e)).slice(0, 8);
	}, [i, n]);
	return /* @__PURE__ */ W("div", {
		className: "habboretros-search",
		children: [
			/* @__PURE__ */ U(a, {
				value: n,
				onChange: r,
				placeholder: e.text("habboretros.setup.furni_search"),
				maxLength: 40
			}),
			n.length >= 2 && i === null && /* @__PURE__ */ U(s, {}),
			c.length > 0 && /* @__PURE__ */ U("div", {
				className: "habboretros-search__list",
				children: c.map((n) => /* @__PURE__ */ W("button", {
					type: "button",
					className: "habboretros-search__item",
					onClick: () => {
						t(n), r("");
					},
					children: [/* @__PURE__ */ U("span", {
						className: "habboretros-search__art",
						children: /* @__PURE__ */ U(le, {
							volt: e,
							typeId: n.id,
							wall: n.wall,
							room: 32
						})
					}), /* @__PURE__ */ U("span", {
						className: "habboretros-search__name",
						children: n.name
					})]
				}, `${n.wall}-${n.id}`))
			})
		]
	});
}, at = (e, t) => {
	let n = Number.parseInt(e, 10);
	return Number.isFinite(n) ? n : t;
}, q = ({ value: e, min: t, max: n, empty: r, onChange: i }) => {
	let [o, s] = x(null);
	return /* @__PURE__ */ U("div", {
		className: "habboretros-number",
		onBlur: () => s(null),
		children: /* @__PURE__ */ U(a, {
			type: "number",
			value: o ?? (e === 0 && r === 0 ? "" : String(e)),
			onChange: (e) => {
				s(e), i(Math.min(n, Math.max(t, at(e, r))));
			}
		})
	});
}, ot = ({ volt: e, bonus: t, onAdd: n }) => {
	let [i, s] = x({
		...et,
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
	})), d = [...tt, ...tt.includes(i.currency) ? [] : [i.currency]].map((t) => ({
		value: t,
		label: R(e, t)
	})), f = i.kind === "Currency" && i.amount > 0 || i.kind === "Furni" && i.furniName !== "" && i.amount >= 1 && i.amount <= 100 || i.kind === "Badge" && i.badge.trim() !== "" || i.kind === "Effect" && i.effectId > 0 && i.effectSeconds > 0;
	return /* @__PURE__ */ W("div", {
		className: "habboretros-form",
		children: [
			/* @__PURE__ */ W("div", {
				className: "habboretros-form__row",
				children: [t && /* @__PURE__ */ W("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.day") }), /* @__PURE__ */ U(q, {
						value: i.day,
						min: 2,
						max: 365,
						empty: 7,
						onChange: (e) => l({ day: e })
					})]
				}), /* @__PURE__ */ W("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.kind") }), /* @__PURE__ */ U(c, {
						options: u,
						value: i.kind,
						onChange: (e) => l({
							kind: e,
							amount: e === "Currency" ? 100 : 1
						})
					})]
				})]
			}),
			i.kind === "Currency" && /* @__PURE__ */ W("div", {
				className: "habboretros-form__row",
				children: [
					/* @__PURE__ */ W("label", {
						className: "habboretros-field",
						children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.currency") }), /* @__PURE__ */ U(c, {
							options: d,
							value: i.currency,
							onChange: (e) => l({ currency: e })
						})]
					}),
					/* @__PURE__ */ W("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.type") }), /* @__PURE__ */ U(q, {
							value: i.currency,
							min: -1,
							max: 2 ** 31 - 1,
							empty: -1,
							onChange: (e) => l({ currency: e })
						})]
					}),
					/* @__PURE__ */ W("label", {
						className: "habboretros-field habboretros-field--small",
						children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ U(q, {
							value: i.amount,
							min: 1,
							max: 1e6,
							empty: 1,
							onChange: (e) => l({ amount: e })
						})]
					})
				]
			}),
			i.kind === "Furni" && /* @__PURE__ */ W(H, { children: [i.furniName !== "" && /* @__PURE__ */ W("div", {
				className: "habboretros-form__picked",
				children: [/* @__PURE__ */ U("span", {
					className: "habboretros-list__art",
					children: /* @__PURE__ */ U(K, {
						volt: e,
						reward: {
							...i,
							amount: 1
						},
						room: 32
					})
				}), z(e, {
					...i,
					amount: 1
				})]
			}), /* @__PURE__ */ W("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ U(it, {
					volt: e,
					onPick: (e) => l({
						furniName: e.className,
						furniClientId: e.id,
						wallFurni: e.wall,
						furniId: 0
					})
				}), /* @__PURE__ */ W("label", {
					className: "habboretros-field habboretros-field--small",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.amount") }), /* @__PURE__ */ U(q, {
						value: i.amount,
						min: 1,
						max: 100,
						empty: 1,
						onChange: (e) => l({ amount: e })
					})]
				})]
			})] }),
			i.kind === "Badge" && /* @__PURE__ */ U(J, {
				label: e.text("habboretros.setup.badge"),
				hint: e.text("habboretros.setup.badge_hint"),
				children: /* @__PURE__ */ U(a, {
					value: i.badge,
					maxLength: 35,
					onChange: (e) => l({ badge: e.toUpperCase().replace(/\s/g, "") })
				})
			}),
			i.kind === "Effect" && /* @__PURE__ */ W("div", {
				className: "habboretros-form__row",
				children: [/* @__PURE__ */ W("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.effect") }), /* @__PURE__ */ U(q, {
						value: i.effectId,
						min: 0,
						max: 99999,
						empty: 0,
						onChange: (e) => l({ effectId: e })
					})]
				}), /* @__PURE__ */ W("label", {
					className: "habboretros-field",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.minutes") }), /* @__PURE__ */ U(q, {
						value: Math.round(i.effectSeconds / 60),
						min: 1,
						max: 525600,
						empty: 60,
						onChange: (e) => l({ effectSeconds: e * 60 })
					})]
				})]
			}),
			/* @__PURE__ */ W("div", {
				className: "habboretros-form__row habboretros-form__row--end",
				children: [t && /* @__PURE__ */ U(o, {
					checked: i.repeat,
					onChange: (e) => l({ repeat: e }),
					label: e.text("habboretros.setup.repeat")
				}), /* @__PURE__ */ U(r, {
					variant: "secondary",
					disabled: !f,
					onClick: () => n(i),
					children: e.text("habboretros.setup.add")
				})]
			})
		]
	});
}, st = ({ volt: e, rewards: t, onRemove: n }) => t.length === 0 ? /* @__PURE__ */ U("div", {
	className: "habboretros-empty",
	children: e.text("habboretros.setup.no_rewards")
}) : /* @__PURE__ */ U("ul", {
	className: "habboretros-list",
	children: t.map(({ reward: t, index: r }) => /* @__PURE__ */ W("li", {
		className: "habboretros-list__item",
		children: [
			/* @__PURE__ */ U("span", {
				className: "habboretros-list__art",
				children: /* @__PURE__ */ U(K, {
					volt: e,
					reward: t,
					room: 32
				})
			}),
			/* @__PURE__ */ W("span", {
				className: "habboretros-list__name",
				children: [z(e, t), t.day > 0 && /* @__PURE__ */ U("small", { children: e.text(t.repeat ? "habboretros.setup.every_day" : "habboretros.setup.on_day", { day: t.day }) })]
			}),
			/* @__PURE__ */ U("button", {
				type: "button",
				className: "habboretros-list__remove",
				onClick: () => n(r),
				"aria-label": e.text("habboretros.setup.remove"),
				children: "×"
			})
		]
	}, r))
}), ct = ({ volt: e, value: t }) => {
	if (!t) return /* @__PURE__ */ U(H, { children: e.text("habboretros.setup.not_saved") });
	let [n, r = ""] = e.text("habboretros.setup.saved_as", { value: "\0" }).split("\0");
	return /* @__PURE__ */ W(H, { children: [
		n,
		/* @__PURE__ */ U("code", {
			className: "habboretros-mask",
			children: t
		}),
		r
	] });
}, J = ({ label: e, hint: t, children: n }) => /* @__PURE__ */ W("label", {
	className: "habboretros-field",
	children: [
		/* @__PURE__ */ U("span", { children: e }),
		n,
		t && /* @__PURE__ */ U("small", { children: t })
	]
}), lt = ({ volt: e, onPreview: t, onTestVote: u }) => {
	let [d, f] = x("connection"), [p, h] = x(null), [g, v] = x(null), [y, S] = x(null), [C, w] = x(null), [T, E] = x(null), D = re(e), k = String(e.state.player.use()?.userId ?? ""), A = b(u);
	A.current = u;
	let j = (e) => {
		h(e), v({
			...e,
			apiKey: "",
			secret: ""
		});
	};
	_(() => {
		e.messages.request(m.setup, {}).then((t) => t.ok && t.setup ? j(t.setup) : S({
			tone: "bad",
			text: e.text(`habboretros.setup.error.${t.error}`)
		})).catch(() => S({
			tone: "bad",
			text: e.text("habboretros.setup.error.no_answer")
		}));
	}, [e]), _(() => {
		let e = O();
		return e && (e.onmessage = ({ data: t }) => A.current(t, (t) => e.postMessage(t))), () => e?.close();
	}, []);
	let ee = [
		"connection",
		"behaviour",
		"rewards",
		"preview"
	].map((t) => ({
		id: t,
		label: e.text(`habboretros.setup.tab.${t}`)
	}));
	if (!g || !p) return /* @__PURE__ */ U(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ U("div", {
			className: "habboretros-setup",
			children: y ? /* @__PURE__ */ U("div", {
				className: "habboretros-status",
				"data-tone": y.tone,
				children: y.text
			}) : /* @__PURE__ */ U(s, {})
		})
	});
	let M = (e) => v({
		...g,
		...e
	}), N = g.rewards.map((e, t) => ({
		reward: e,
		index: t
	})), P = (e) => M({ rewards: g.rewards.filter((t, n) => n !== e) }), F = (e) => M({ rewards: [...g.rewards, e].sort((e, t) => e.day - t.day) }), I = async () => {
		S({
			tone: "busy",
			text: e.text("habboretros.setup.saving")
		});
		try {
			let t = await e.messages.request(m.save, g);
			t.ok && t.setup ? (j(t.setup), S({
				tone: "good",
				text: e.text("habboretros.setup.saved")
			})) : S({
				tone: "bad",
				text: e.text(`habboretros.setup.error.${t.error}`)
			});
		} catch {
			S({
				tone: "bad",
				text: e.text("habboretros.setup.error.no_answer")
			});
		}
	}, te = async () => {
		w("busy");
		try {
			w(await e.messages.request(m.test, {
				apiKey: g.apiKey,
				slug: g.slug
			}));
		} catch {
			w({
				ok: !1,
				error: "no_answer",
				message: "",
				server: null
			});
		}
	}, L = async (e) => {
		await navigator.clipboard?.writeText(e === "address" ? D : k), E(e);
	}, R = (t) => {
		let n = t.status === "pending" ? "test_review" : t.rank === 0 ? "test_no_rank" : "test_ok";
		return e.text(`habboretros.setup.${n}`, {
			name: t.name,
			rank: t.rank,
			votes: t.votesToday,
			status: t.status
		});
	}, z = [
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
	return /* @__PURE__ */ U(n, {
		title: e.text("habboretros.setup.title"),
		width: 460,
		children: /* @__PURE__ */ W("div", {
			className: "habboretros-setup",
			children: [
				/* @__PURE__ */ U(i, {
					tabs: ee,
					active: d,
					onChange: (e) => f(e)
				}),
				/* @__PURE__ */ W("div", {
					className: "habboretros-setup__page",
					children: [
						d === "connection" && /* @__PURE__ */ W(H, { children: [
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.slug"),
								hint: e.text("habboretros.setup.slug_hint"),
								children: /* @__PURE__ */ U(a, {
									value: g.slug,
									maxLength: 64,
									onChange: (e) => M({ slug: e.trim().toLowerCase() }),
									placeholder: "my-hotel"
								})
							}),
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.api_key"),
								hint: /* @__PURE__ */ U(ct, {
									volt: e,
									value: p.apiKey
								}),
								children: /* @__PURE__ */ U(a, {
									value: g.apiKey,
									maxLength: 190,
									onChange: (e) => M({ apiKey: e.trim() }),
									placeholder: "hrk_..."
								})
							}),
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.secret"),
								hint: /* @__PURE__ */ U(ct, {
									volt: e,
									value: p.secret
								}),
								children: /* @__PURE__ */ U(a, {
									value: g.secret,
									maxLength: 190,
									onChange: (e) => M({ secret: e.trim() }),
									placeholder: "hrus_..."
								})
							}),
							/* @__PURE__ */ W("div", {
								className: "habboretros-field",
								children: [
									/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.return_url") }),
									/* @__PURE__ */ W("div", {
										className: "habboretros-copy",
										children: [/* @__PURE__ */ U("code", { children: D }), /* @__PURE__ */ U(r, {
											variant: "secondary",
											onClick: () => L("address"),
											children: e.text(T === "address" ? "habboretros.setup.copied" : "habboretros.setup.copy")
										})]
									}),
									/* @__PURE__ */ U("small", { children: e.text("habboretros.setup.return_hint") })
								]
							}),
							/* @__PURE__ */ W("div", {
								className: "habboretros-test",
								children: [
									/* @__PURE__ */ U(r, {
										variant: "secondary",
										onClick: te,
										disabled: C === "busy",
										children: e.text("habboretros.setup.test")
									}),
									C === "busy" && /* @__PURE__ */ U(s, {}),
									C && C !== "busy" && /* @__PURE__ */ U("div", {
										className: "habboretros-status",
										"data-tone": C.ok ? "good" : "bad",
										children: C.ok && C.server ? R(C.server) : C.error === "wrong_slug" ? e.text("habboretros.setup.error.wrong_slug", { slug: C.message }) : `${e.text(`habboretros.setup.error.${C.error}`)} ${C.message}`.trim()
									})
								]
							}),
							/* @__PURE__ */ W("div", {
								className: "habboretros-field",
								children: [
									/* @__PURE__ */ U("span", { children: e.text("habboretros.setup.player_id") }),
									/* @__PURE__ */ W("div", {
										className: "habboretros-copy",
										children: [/* @__PURE__ */ U("code", { children: k }), /* @__PURE__ */ U(r, {
											variant: "secondary",
											onClick: () => L("player"),
											children: e.text(T === "player" ? "habboretros.setup.copied" : "habboretros.setup.copy")
										})]
									}),
									/* @__PURE__ */ U("small", { children: e.text("habboretros.setup.player_id_hint") })
								]
							})
						] }),
						d === "behaviour" && /* @__PURE__ */ W(H, { children: [
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.popup"),
								children: /* @__PURE__ */ U(c, {
									options: z,
									value: g.popup,
									onChange: (e) => M({ popup: e })
								})
							}),
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.delay", { seconds: g.popupDelaySeconds }),
								children: /* @__PURE__ */ U(l, {
									value: g.popupDelaySeconds,
									min: 0,
									max: 60,
									onChange: (e) => M({ popupDelaySeconds: e })
								})
							}),
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.open_in"),
								hint: e.text("habboretros.setup.open_hint"),
								children: /* @__PURE__ */ U(c, {
									options: ne,
									value: g.openIn,
									onChange: (e) => M({ openIn: e })
								})
							}),
							/* @__PURE__ */ U(J, {
								label: e.text("habboretros.setup.grace", { hours: g.graceHours }),
								hint: e.text("habboretros.setup.grace_hint"),
								children: /* @__PURE__ */ U(l, {
									value: g.graceHours,
									min: 30,
									max: 72,
									onChange: (e) => M({ graceHours: e })
								})
							}),
							/* @__PURE__ */ U(o, {
								checked: g.toolbar,
								onChange: (e) => M({ toolbar: e }),
								label: e.text("habboretros.setup.toolbar")
							}),
							/* @__PURE__ */ U(o, {
								checked: g.bubbleAlert,
								onChange: (e) => M({ bubbleAlert: e }),
								label: e.text("habboretros.setup.bubble")
							})
						] }),
						d === "rewards" && /* @__PURE__ */ W(H, { children: [
							/* @__PURE__ */ U("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.every_vote")
							}),
							/* @__PURE__ */ U(st, {
								volt: e,
								rewards: N.filter(({ reward: e }) => e.day === 0),
								onRemove: P
							}),
							/* @__PURE__ */ U(ot, {
								volt: e,
								bonus: !1,
								onAdd: F
							}),
							/* @__PURE__ */ U("h4", {
								className: "habboretros-setup__heading",
								children: e.text("habboretros.setup.bonuses")
							}),
							/* @__PURE__ */ U(st, {
								volt: e,
								rewards: N.filter(({ reward: e }) => e.day > 0),
								onRemove: P
							}),
							/* @__PURE__ */ U(ot, {
								volt: e,
								bonus: !0,
								onAdd: F
							})
						] }),
						d === "preview" && /* @__PURE__ */ W("div", {
							className: "habboretros-preview",
							children: [/* @__PURE__ */ U("div", { children: e.text("habboretros.setup.preview_text") }), /* @__PURE__ */ U(r, {
								variant: "secondary",
								onClick: t,
								children: e.text("habboretros.setup.preview")
							})]
						})
					]
				}),
				/* @__PURE__ */ W("div", {
					className: "habboretros-setup__footer",
					children: [y && /* @__PURE__ */ U("div", {
						className: "habboretros-status",
						"data-tone": y.tone,
						children: y.text
					}), /* @__PURE__ */ U(r, {
						variant: "primary",
						onClick: I,
						disabled: y?.tone === "busy",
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
}, Y = ({ volt: e, name: t }) => /* @__PURE__ */ U("img", {
	className: "habboretros-icon",
	src: e.asset(`img/${t}.png`),
	alt: "",
	draggable: !1
}), X = ({ volt: e, rewards: t, bonus: n, room: r }) => /* @__PURE__ */ U("div", {
	className: "habboretros-rewards",
	"data-count": Math.min(t.length, 4),
	children: t.map((t, i) => /* @__PURE__ */ U(de, {
		volt: e,
		reward: t,
		bonus: n,
		room: r
	}, i))
}), dt = ({ volt: e, state: t, canVote: n }) => {
	let r = I(t), i = P(t, t.nextDay), a;
	return a = i === null ? e.text("habboretros.streak.keep") : i === t.nextDay ? e.text(n ? "habboretros.streak.bonus_today" : "habboretros.streak.bonus_next") : e.text("habboretros.streak.bonus_in", { days: i - t.streak }), /* @__PURE__ */ W("section", {
		className: "habboretros-streak",
		children: [/* @__PURE__ */ W("div", {
			className: "habboretros-streak__head",
			children: [
				/* @__PURE__ */ U(Y, {
					volt: e,
					name: "flame"
				}),
				/* @__PURE__ */ W("div", {
					className: "habboretros-streak__title",
					children: [/* @__PURE__ */ U("div", {
						className: "habboretros-streak__count",
						children: t.streak === 0 ? e.text("habboretros.streak.none") : e.text(t.streak === 1 ? "habboretros.streak.day" : "habboretros.streak.days", { days: t.streak })
					}), /* @__PURE__ */ U("div", {
						className: "habboretros-streak__hint",
						children: a
					})]
				}),
				t.bestStreak > 0 && /* @__PURE__ */ U("div", {
					className: "habboretros-streak__best",
					children: e.text("habboretros.streak.best", { days: t.bestStreak })
				})
			]
		}), /* @__PURE__ */ U("ol", {
			className: "habboretros-track",
			children: r.map((t) => /* @__PURE__ */ W("li", {
				className: "habboretros-track__day",
				"data-done": t.done || void 0,
				"data-next": t.next || void 0,
				"data-bonus": t.bonus.length > 0 || void 0,
				children: [/* @__PURE__ */ U("div", {
					className: "habboretros-track__node",
					children: t.bonus.length > 0 ? /* @__PURE__ */ U(K, {
						volt: e,
						reward: t.bonus[0],
						room: 28
					}) : t.done ? /* @__PURE__ */ U(Y, {
						volt: e,
						name: "tick"
					}) : /* @__PURE__ */ U("span", { children: t.day })
				}), /* @__PURE__ */ U("div", {
					className: "habboretros-track__label",
					children: t.next ? e.text(n ? "habboretros.streak.today" : "habboretros.streak.next_vote") : e.text("habboretros.streak.day_short", { day: t.day })
				})]
			}, t.day))
		})]
	});
}, en = ({ volt: e, state: t, actions: n, preview: i }) => {
	let a = ut();
	if (!t.configured) return /* @__PURE__ */ U(Z, {
		volt: e,
		icon: "info",
		title: e.text("habboretros.not_set_up.title"),
		text: e.text("habboretros.not_set_up.text"),
		children: /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})
	});
	let o = t.canVote || i, s = t.milestones.length > 0 ? I(t).find((e) => e.next)?.bonus ?? [] : [];
	return /* @__PURE__ */ W(H, { children: [
		/* @__PURE__ */ W("section", {
			className: "habboretros-hero",
			"data-voted": !o || void 0,
			children: [/* @__PURE__ */ U("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}), o ? /* @__PURE__ */ W(H, { children: [
				/* @__PURE__ */ U("div", {
					className: "habboretros-hero__kicker",
					children: e.text("habboretros.main.kicker")
				}),
				/* @__PURE__ */ U(X, {
					volt: e,
					rewards: t.today,
					room: 64
				}),
				s.length > 0 && /* @__PURE__ */ W("div", {
					className: "habboretros-hero__bonus",
					children: [/* @__PURE__ */ U("span", { children: e.text("habboretros.main.bonus_today") }), /* @__PURE__ */ U(X, {
						volt: e,
						rewards: s,
						bonus: !0,
						room: 36
					})]
				})
			] }) : t.collect ? /* @__PURE__ */ W(H, { children: [
				/* @__PURE__ */ U(Y, {
					volt: e,
					name: "gift"
				}),
				/* @__PURE__ */ U("div", {
					className: "habboretros-hero__title",
					children: e.text("habboretros.collect.title")
				}),
				/* @__PURE__ */ U("div", {
					className: "habboretros-hero__time",
					children: e.text("habboretros.collect.text")
				})
			] }) : /* @__PURE__ */ W(H, { children: [
				/* @__PURE__ */ U(Y, {
					volt: e,
					name: "voted"
				}),
				/* @__PURE__ */ U("div", {
					className: "habboretros-hero__title",
					children: e.text("habboretros.voted.title")
				}),
				/* @__PURE__ */ U("div", {
					className: "habboretros-hero__time",
					children: e.text("habboretros.voted.next", { time: L(e, new Date(t.nextVoteAt), a) })
				})
			] })]
		}),
		/* @__PURE__ */ U(dt, {
			volt: e,
			state: t,
			canVote: o || t.collect
		}),
		/* @__PURE__ */ U("div", {
			className: "habboretros-actions",
			children: o ? /* @__PURE__ */ W(H, { children: [/* @__PURE__ */ U("div", {
				className: "habboretros-actions__main",
				children: /* @__PURE__ */ U(r, {
					variant: "primary",
					onClick: n.voteNow,
					children: e.text("habboretros.main.vote")
				})
			}), /* @__PURE__ */ W("div", {
				className: "habboretros-actions__row",
				children: [/* @__PURE__ */ U(r, {
					variant: "secondary",
					onClick: n.later,
					children: e.text("habboretros.main.later")
				}), /* @__PURE__ */ U(r, {
					variant: "secondary",
					onClick: n.snooze,
					children: e.text("habboretros.main.snooze")
				})]
			})] }) : t.collect ? /* @__PURE__ */ W(H, { children: [/* @__PURE__ */ U("div", {
				className: "habboretros-actions__main",
				children: /* @__PURE__ */ U(r, {
					variant: "primary",
					onClick: n.voteNow,
					children: e.text("habboretros.collect.button")
				})
			}), /* @__PURE__ */ W("div", {
				className: "habboretros-actions__row",
				children: [/* @__PURE__ */ U(r, {
					variant: "secondary",
					onClick: n.close,
					children: e.text("habboretros.close")
				}), /* @__PURE__ */ U(r, {
					variant: "secondary",
					onClick: n.snooze,
					children: e.text("habboretros.main.snooze")
				})]
			})] }) : /* @__PURE__ */ U("div", {
				className: "habboretros-actions__row",
				children: /* @__PURE__ */ U(r, {
					variant: "secondary",
					onClick: n.close,
					children: e.text("habboretros.close")
				})
			})
		})
	] });
}, Z = ({ volt: e, icon: t, title: n, text: r, children: i }) => /* @__PURE__ */ W("div", {
	className: "habboretros-notice",
	"data-icon": t,
	children: [
		/* @__PURE__ */ U("div", {
			className: "habboretros-notice__badge",
			children: /* @__PURE__ */ U(Y, {
				volt: e,
				name: t
			})
		}),
		/* @__PURE__ */ U("div", {
			className: "habboretros-notice__title",
			children: n
		}),
		/* @__PURE__ */ U("div", {
			className: "habboretros-notice__text",
			children: r
		}),
		/* @__PURE__ */ U("div", {
			className: "habboretros-actions__row",
			children: i
		})
	]
}), tn = ({ volt: e, url: t, actions: n, frame: i }) => /* @__PURE__ */ W("div", {
	className: "habboretros-frame",
	children: [/* @__PURE__ */ U("div", {
		className: "habboretros-frame__box",
		children: /* @__PURE__ */ U("iframe", {
			ref: (e) => void (i.current = e),
			src: t,
			title: "HabboRetros",
			sandbox: "allow-scripts allow-forms allow-same-origin allow-popups",
			referrerPolicy: "no-referrer"
		})
	}), /* @__PURE__ */ W("div", {
		className: "habboretros-actions__row",
		children: [/* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: n.back,
			children: e.text("habboretros.frame.back")
		}), /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: n.openInBrowser,
			children: e.text("habboretros.frame.browser")
		})]
	})]
}), nn = ({ volt: e, answer: t, actions: n }) => /* @__PURE__ */ W(H, { children: [
	/* @__PURE__ */ W("section", {
		className: "habboretros-hero",
		"data-result": !0,
		children: [
			/* @__PURE__ */ U("div", {
				className: "habboretros-hero__shine",
				"aria-hidden": !0
			}),
			/* @__PURE__ */ U("div", {
				className: "habboretros-burst",
				"aria-hidden": !0,
				children: Array.from({ length: 12 }, (e, t) => /* @__PURE__ */ U("i", {}, t))
			}),
			/* @__PURE__ */ U("div", {
				className: "habboretros-hero__title",
				children: e.text(t.test ? "habboretros.test.title" : "habboretros.result.title")
			}),
			/* @__PURE__ */ U(X, {
				volt: e,
				rewards: t.rewards,
				room: 64
			}),
			!t.test && /* @__PURE__ */ U("div", {
				className: "habboretros-hero__day",
				children: e.text("habboretros.result.streak", { day: t.streak })
			})
		]
	}),
	t.bonus.length > 0 && /* @__PURE__ */ W("section", {
		className: "habboretros-bonus",
		children: [/* @__PURE__ */ W("div", {
			className: "habboretros-bonus__title",
			children: [/* @__PURE__ */ U(Y, {
				volt: e,
				name: "gift"
			}), e.text("habboretros.result.bonus", { day: t.streak })]
		}), /* @__PURE__ */ U(X, {
			volt: e,
			rewards: t.bonus,
			bonus: !0,
			room: 80
		})]
	}),
	/* @__PURE__ */ U("div", {
		className: "habboretros-next",
		children: t.test ? e.text("habboretros.test.text") : e.text("habboretros.result.next", { time: ie(new Date(t.nextVoteAt)) })
	}),
	/* @__PURE__ */ U("div", {
		className: "habboretros-actions",
		children: /* @__PURE__ */ U("div", {
			className: "habboretros-actions__main",
			children: /* @__PURE__ */ U(r, {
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
]), on = /* @__PURE__ */ new Set(["SharedConnection", "SetupNeedsCheck"]), sn = ({ volt: e, code: t, actions: n }) => {
	let i = ne[t] ?? `habboretros.problem.${t}`, a = e.text(i) === i ? "habboretros.problem.other" : i;
	return /* @__PURE__ */ W(Z, {
		volt: e,
		icon: t === "Pending" ? "clock" : t === "SharedConnection" || t === "AlreadyRewarded" || t === "AlreadyUsed" ? "info" : "warning",
		title: e.text(`${a}_title`),
		text: e.text(a),
		children: [(rn.has(t) || an.has(t)) && /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: rn.has(t) ? n.retry : n.back,
			children: e.text("habboretros.try_again")
		}), /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: n.close,
			children: e.text("habboretros.close")
		})]
	});
}, cn = ({ volt: e, state: t, view: i, preview: a, actions: o, frame: c }) => {
	let l = t.use(), u = i.use();
	_(() => o.closed, [o]);
	let d = a.use(), f = l?.hotelName || e.state.config("hotel.name", "") || e.text("habboretros.the_hotel"), p;
	return p = l ? u.kind === "main" ? /* @__PURE__ */ U(en, {
		volt: e,
		state: l,
		actions: o,
		preview: d
	}) : u.kind === "frame" ? /* @__PURE__ */ U(tn, {
		volt: e,
		url: u.url,
		actions: o,
		frame: c
	}) : u.kind === "waiting" ? /* @__PURE__ */ W(Z, {
		volt: e,
		icon: "tab",
		title: e.text("habboretros.waiting.title"),
		text: e.text("habboretros.waiting.text"),
		children: [/* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: o.openInBrowser,
			children: e.text("habboretros.waiting.again")
		}), /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: o.back,
			children: e.text("habboretros.frame.back")
		})]
	}) : u.kind === "checking" ? /* @__PURE__ */ W("div", {
		className: "habboretros-checking",
		children: [/* @__PURE__ */ U(s, {}), /* @__PURE__ */ U("div", { children: e.text("habboretros.checking") })]
	}) : u.kind === "result" && u.answer.outcome === "Granted" ? /* @__PURE__ */ U(nn, {
		volt: e,
		answer: u.answer,
		actions: o
	}) : u.kind === "result" && u.answer.test && on.has(u.answer.outcome) ? /* @__PURE__ */ U(Z, {
		volt: e,
		icon: "info",
		title: e.text("habboretros.test.wrong_player_title"),
		text: e.text("habboretros.test.wrong_player", { id: e.state.player.get()?.userId ?? "" }),
		children: /* @__PURE__ */ U(r, {
			variant: "secondary",
			onClick: o.close,
			children: e.text("habboretros.close")
		})
	}) : u.kind === "result" ? /* @__PURE__ */ U(sn, {
		volt: e,
		code: u.answer.outcome,
		actions: o
	}) : /* @__PURE__ */ U(sn, {
		volt: e,
		code: u.code,
		actions: o
	}) : /* @__PURE__ */ U(s, {}), /* @__PURE__ */ U(n, {
		title: e.text("habboretros.title", { hotel: f }),
		width: u.kind === "frame" ? 460 : 400,
		children: /* @__PURE__ */ U("div", {
			className: "habboretros",
			"data-view": u.kind,
			children: p
		})
	});
}, Q = "habboretros.main", $ = "habboretros.setup", ln = 15e3, un = 48e4, dn = [
	"Unreachable",
	"RateLimited",
	"SlowDown"
], er = null, tr = e({
	activate(e) {
		let t = e.store(null), n = e.store({ kind: "main" }), r = e.store(!1), i = !1, a = null, o = null, s = null, c = null, l = { current: null }, u = null, d = null, f = null, p = () => e.state.player.get()?.userId, h = (e) => e !== void 0 && e === p();
		M();
		let g = () => {
			u?.channel?.close(), u = null, ee();
		}, _ = () => {
			let n = t.get(), r = !!n && n.configured && n.toolbar && (n.canVote || n.collect) && !i;
			r && !o ? (o = e.toolbar.add({
				id: "habboretros.button",
				icon: e.asset("img/icon.png"),
				label: "habboretros.toolbar",
				order: 30,
				onClick: () => y()
			}), o.setBadge(1)) : !r && o && (o.remove(), o = null);
		}, v = () => {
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
				}), _();
			});
		}, y = (t = !1) => {
			r.set(t);
			let i = n.get();
			i.kind === "checking" || i.kind === "frame" && e.windows.isOpen(Q) && Date.now() - i.at < un || n.set({ kind: "main" }), e.windows.open(Q);
		}, b = null, x = (t) => {
			f = {
				token: t,
				player: p()
			}, b?.timer.cancel(), n.set({ kind: "checking" }), e.windows.open(Q);
			let r = e.timers.after(ln, () => {
				b = null, n.set({
					kind: "problem",
					code: "no_answer"
				});
			});
			b = {
				token: t,
				timer: r
			};
			try {
				e.messages.send(m.verify, { token: t });
			} catch {
				r.cancel(), b = null, n.set({
					kind: "problem",
					code: "no_answer"
				});
			}
		};
		e.messages.on(m.verified, (t) => {
			t.token === (b?.token ?? f?.token) && (b?.timer.cancel(), b = null, dn.includes(t.outcome) || (f = null), n.set({
				kind: "result",
				answer: t
			}), t.outcome === "Granted" && e.sounds.play("credits"));
		});
		let C = (t) => {
			a !== null && (e.windows.close(Q), e.windows.close($)), a = t, i = !1, f = null, b?.timer.cancel(), b = null, c?.cancel(), d?.cancel(), g(), l.current = null, r.set(!1), n.set({ kind: "main" });
		};
		e.messages.on(m.state, (n) => {
			n.session !== a && C(n.session), t.set(n), _(), v(), n.popup && !i && (c?.cancel(), c = e.timers.after(n.popupDelaySeconds * 1e3, () => {
				t.get()?.canVote && !i && !e.windows.isOpen(Q) && y();
			}));
		}), e.messages.on(m.open, ({ view: t }) => t === "Setup" ? e.windows.open($) : y());
		let T = (e, t, r) => !h(t) || !w(e) || n.get().kind === "checking" ? !1 : (r({ type: S }), x(e.token), !0), E = (e) => {
			if (e.origin !== window.location.origin) return;
			let t = !!l.current && e.source === l.current.contentWindow, r = !!u && e.source === u.window;
			if (!t && !r) return;
			let i = e.source, a = n.get(), o = r ? u?.player : a.kind === "frame" ? a.player : void 0;
			T(e.data, o, (e) => i.postMessage(e, window.location.origin)) && r && g();
		};
		window.addEventListener("message", E), er = () => {
			window.removeEventListener("message", E), g();
		};
		let D = async () => {
			let t = a, r = p(), i = () => a === t && h(r);
			if (r === void 0) return n.set({
				kind: "problem",
				code: "link_failed"
			}), null;
			try {
				let t = await e.messages.request(m.link, {});
				return i() ? (t.ok || n.set({
					kind: "problem",
					code: t.error === "not_configured" ? "NotConfigured" : "link_failed"
				}), t.ok ? {
					url: t.url,
					player: r
				} : null) : null;
			} catch {
				return i() && n.set({
					kind: "problem",
					code: "link_failed"
				}), null;
			}
		}, O = async () => {
			let e = A(), t = window.open("about:blank", "_blank");
			n.set({ kind: "waiting" });
			let r = await D();
			if (!r) {
				t?.close();
				return;
			}
			if (!t) {
				n.set({
					kind: "problem",
					code: "popup_blocked"
				});
				return;
			}
			let i = j(e);
			i && (i.onmessage = ({ data: e }) => {
				T(e, r.player, (e) => i.postMessage(e)) && g();
			}), u?.channel?.close(), u = {
				window: t,
				channel: i,
				player: r.player
			}, t.location.href = r.url;
		}, k = async () => {
			let t = await D();
			if (!t) return;
			let r = {
				kind: "frame",
				...t,
				at: Date.now()
			};
			n.set(r), d?.cancel(), d = e.timers.after(un, () => {
				n.get() === r && (e.windows.isOpen(Q) ? k() : n.set({ kind: "main" }));
			});
		}, N = {
			voteNow: async () => {
				t.get()?.openIn === "Tab" ? await O() : await k();
			},
			closed: () => {
				let e = n.get().kind;
				(e === "frame" || e === "waiting") && n.set({ kind: "main" });
			},
			later: () => e.windows.close(Q),
			snooze: () => {
				i = !0, c?.cancel(), e.messages.send(m.snooze, {}), e.windows.close(Q), _();
			},
			back: () => n.set({ kind: "main" }),
			retry: () => f && h(f.player) ? x(f.token) : n.set({ kind: "main" }),
			openInBrowser: O,
			close: () => {
				e.windows.close(Q), n.set({ kind: "main" });
			}
		};
		e.windows.register(Q, () => /* @__PURE__ */ U(cn, {
			volt: e,
			state: t,
			view: n,
			preview: r,
			actions: N,
			frame: l
		})), e.windows.register($, () => /* @__PURE__ */ U(lt, {
			volt: e,
			onPreview: () => y(!0),
			onTestVote: (e, t) => void T(e, p(), t)
		}));
	},
	deactivate() {
		er?.();
	}
});
export { tr as default };
