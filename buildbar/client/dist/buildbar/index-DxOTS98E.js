var e = (e) => Object.freeze({
	kind: "request",
	name: e
}), 
// node_modules/volt-plugin-sdk/standins/renderer.js
t = globalThis.__voltSharedModules["@volt/renderer"], n = (e, t) => e[t], b = /* @__PURE__ */ n(t, "BuildersClubPlaceRoomItemMessageComposer"), i = /* @__PURE__ */ n(t, "BuildersClubPlaceWallItemMessageComposer"), a = /* @__PURE__ */ n(t, "CatalogPageMessageEvent"), o = /* @__PURE__ */ n(t, "CatalogPagesListEvent"), s = /* @__PURE__ */ n(t, "GetCatalogIndexComposer"), c = /* @__PURE__ */ n(t, "GetCatalogPageComposer"), l = /* @__PURE__ */ n(t, "GetCommunication"), u = /* @__PURE__ */ n(t, "GetEventDispatcher"), d = /* @__PURE__ */ n(t, "GetRoomContentLoader"), f = /* @__PURE__ */ n(t, "GetRoomEngine"), p = /* @__PURE__ */ n(t, "GetRoomSessionManager"), m = /* @__PURE__ */ n(t, "ObjectDataUpdateMessage"), h = /* @__PURE__ */ n(t, "RoomEngineObjectEvent"), g = /* @__PURE__ */ n(t, "RoomObjectCategory"), _ = /* @__PURE__ */ n(t, "RoomObjectPlacementSource"), v = /* @__PURE__ */ n(t, "RoomSessionChatEvent"), y = /* @__PURE__ */ n(t, "Vector3d"), 
// node_modules/volt-plugin-sdk/standins/react.js
r = globalThis.__voltSharedModules.react, x = (e, t) => e[t], S = /* @__PURE__ */ x(r, "useCallback"), C = /* @__PURE__ */ x(r, "useEffect"), w = /* @__PURE__ */ x(r, "useLayoutEffect"), T = /* @__PURE__ */ x(r, "useMemo"), E = /* @__PURE__ */ x(r, "useRef"), D = /* @__PURE__ */ x(r, "useState"), 
// node_modules/volt-plugin-sdk/standins/volt.js
O = globalThis.__voltSharedModules["volt/api"], k = globalThis.__voltSharedModules["volt/common"], A = globalThis.__voltSharedModules["volt/hooks"];
globalThis.__voltSharedModules["volt/state"];
var j = (e, t) => e[t], ee = /* @__PURE__ */ j(O, "IsTouchLayout"), M = /* @__PURE__ */ j(O, "LocalizeText"), N = /* @__PURE__ */ j(O, "SendMessageComposer"), te = /* @__PURE__ */ j(O, "useVoltLayout"), P = /* @__PURE__ */ j(k, "LayoutFurniImageView"), ne = /* @__PURE__ */ j(A, "useCatalogActions"), 
// src/look.ts
F = (e, { typeId: t, wall: n, param: r }) => {
	let i = e.gameData.furni(t, n ? "wall" : "floor"), a = n && i?.className === "poster" && r !== "";
	return {
		name: a ? M(`poster_${r}_name`) : i?.name ?? "",
		className: i?.className ?? "",
		icon: a ? f().getFurnitureWallIconUrl(t, r) : i?.iconUrl ?? ""
	};
}, 
// node_modules/volt-plugin-sdk/standins/react-jsx-runtime.js
I = globalThis.__voltSharedModules["react/jsx-runtime"], L = (e, t) => e[t], R = /* @__PURE__ */ L(I, "Fragment"), z = /* @__PURE__ */ L(I, "jsx"), B = /* @__PURE__ */ L(I, "jsxs"), 
// src/Options.tsx
V = 200, H = 40, U = 64, re = 100, W = (e) => {
	let t = d().getCollection(e.split("*")[0])?.data;
	if (!t) return null;
	let n = (t.logic?.model?.directions ?? []).map((e) => Math.round(e / 45) % 8), r = t.visualizations?.find((e) => e.size === U)?.animations ?? {}, i = Object.keys(r).map(Number).filter((e) => e >= 0 && e < re);
	return {
		directions: [...new Set(n)].sort(),
		states: [.../* @__PURE__ */ new Set([0, ...i])].sort((e, t) => e - t)
	};
}, ie = ({ volt: e, furni: t, onChange: n, onReplace: r, onRemove: i }) => {
	let a = e.gameData.furni(t.typeId, t.wall ? "wall" : "floor")?.className ?? "", [o, s] = D(() => W(a));
	C(() => {
		let e = 0, t = setInterval(() => {
			let n = W(a);
			n && s(n), (n || ++e >= H) && clearInterval(t);
		}, V);
		return () => clearInterval(t);
	}, [a]);
	let c = t.wall ? [] : o?.directions ?? [], l = t.wall ? [] : o?.states ?? [], u = c.includes(t.direction) ? t.direction : c[0] ?? 2, d = (e) => n({
		...t,
		direction: c[(c.indexOf(u) + e + c.length) % c.length]
	}), f = (e) => /* @__PURE__ */ z(P, {
		productType: t.wall ? "i" : "s",
		productClassId: t.typeId,
		direction: u,
		extraData: t.param,
		state: e > 0 ? e : -1
	});
	return /* @__PURE__ */ B(R, { children: [
		/* @__PURE__ */ B("div", {
			className: "buildbar-preview",
			children: [
				c.length > 1 && /* @__PURE__ */ z("button", {
					type: "button",
					className: "buildbar-mini",
					title: e.text("buildbar.turn.left"),
					"aria-label": e.text("buildbar.turn.left"),
					onClick: () => d(-1),
					children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-left" })
				}),
				/* @__PURE__ */ z("div", {
					className: "buildbar-picture",
					children: f(t.state)
				}),
				c.length > 1 && /* @__PURE__ */ z("button", {
					type: "button",
					className: "buildbar-mini",
					title: e.text("buildbar.turn.right"),
					"aria-label": e.text("buildbar.turn.right"),
					onClick: () => d(1),
					children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-right" })
				})
			]
		}),
		l.length > 1 && /* @__PURE__ */ B(R, { children: [/* @__PURE__ */ z("div", {
			className: "buildbar-label",
			children: e.text("buildbar.state")
		}), /* @__PURE__ */ z("div", {
			className: "buildbar-states",
			children: l.map((r, i) => /* @__PURE__ */ B("button", {
				type: "button",
				className: "buildbar-slot",
				"aria-pressed": r === t.state,
				"aria-label": `${e.text("buildbar.state")} ${i + 1}`,
				onClick: () => n({
					...t,
					state: r
				}),
				children: [/* @__PURE__ */ z("div", {
					className: "buildbar-thumb",
					children: f(r)
				}), /* @__PURE__ */ z("div", {
					className: "buildbar-number",
					children: i + 1
				})]
			}, r))
		})] }),
		/* @__PURE__ */ B("div", {
			className: "buildbar-actions",
			children: [/* @__PURE__ */ z("button", {
				type: "button",
				className: "buildbar-button",
				onClick: r,
				children: e.text("buildbar.change")
			}), /* @__PURE__ */ z("button", {
				type: "button",
				className: "buildbar-button",
				onClick: i,
				children: e.text("buildbar.remove")
			})]
		})
	] });
}, 
// src/Picker.tsx
G = 120, K = 4, q = (e) => [...new Map(e.map((e) => [e.offerId, e])).values()], ae = ({ volt: e, catalogue: t, onPick: n }) => {
	let [r, i] = D([]), [a, o] = D(-1), [s, c] = D(""), [l, u] = D(/* @__PURE__ */ new Map()), [d, f] = D(!1), [p, m] = D(!0), [h, g] = D(G), _ = E(null), v = s.trim().toLowerCase(), y = v.length > 1;
	C(() => {
		let e = !0;
		return t.loadIndex().then((t) => {
			e && (i(t), o(t[0]?.id ?? -1), t.length || m(!1));
		}, () => {
			e && f(!0);
		}), () => {
			e = !1;
		};
	}, [t]), C(() => {
		if (a < 0) return;
		let e = !0, n = y ? r.map((e) => e.id) : [a];
		return m(!0), Promise.all(Array.from({ length: K }, async () => {
			for (let r = n.shift(); e && r !== void 0; r = n.shift()) {
				let n = r, i = await t.loadPage(n).catch(() => null);
				e && i && u((e) => e.get(n) === i ? e : new Map(e).set(n, i));
			}
		})).then(() => {
			e && m(!1);
		}), () => {
			e = !1;
		};
	}, [
		t,
		r,
		a,
		y
	]), C(() => {
		g(G), _.current?.scrollTo(0, 0);
	}, [a, v]);
	let b = T(() => y ? q([...l.values()].flat()).filter((t) => {
		let { name: n, className: r } = F(e, t);
		return `${n} ${r}`.toLowerCase().includes(v);
	}) : q(l.get(a) ?? []), [
		e,
		l,
		a,
		y,
		v
	]);
	return d ? /* @__PURE__ */ z("div", {
		className: "buildbar-note",
		children: e.text("buildbar.unavailable")
	}) : /* @__PURE__ */ B(R, { children: [/* @__PURE__ */ B("div", {
		className: "buildbar-find",
		children: [/* @__PURE__ */ z("input", {
			className: "buildbar-field",
			type: "search",
			autoFocus: !0,
			value: s,
			placeholder: e.text("buildbar.search"),
			"aria-label": e.text("buildbar.search"),
			onChange: (e) => c(e.target.value)
		}), /* @__PURE__ */ B("div", {
			className: "buildbar-select",
			children: [/* @__PURE__ */ z("select", {
				className: "buildbar-field",
				value: a,
				disabled: y,
				"aria-label": e.text("buildbar.pick"),
				onChange: (e) => o(Number(e.target.value)),
				children: r.map((e) => /* @__PURE__ */ z("option", {
					value: e.id,
					children: e.name
				}, e.id))
			}), /* @__PURE__ */ z("i", { className: "buildbar-arrow is-down" })]
		})]
	}), /* @__PURE__ */ B("div", {
		ref: _,
		className: "buildbar-list",
		onScroll: ({ currentTarget: e }) => {
			e.scrollTop + e.clientHeight > e.scrollHeight - 80 && h < b.length && g(h + G);
		},
		children: [b.slice(0, h).map((t) => {
			let { name: r, icon: i } = F(e, t);
			return /* @__PURE__ */ z("button", {
				type: "button",
				className: "buildbar-slot",
				title: r,
				"aria-label": r,
				onClick: () => n(t),
				children: /* @__PURE__ */ z("img", {
					src: i,
					alt: "",
					loading: "lazy",
					draggable: !1
				})
			}, t.offerId);
		}), !b.length && /* @__PURE__ */ z("div", {
			className: "buildbar-note",
			children: e.text(p ? "buildbar.loading" : "buildbar.none")
		})]
	})] });
}, 
// src/place.ts
J = 4, Y = 12, oe = 120, se = 1e3, ce = ({ x: e, y: t }, n, r) => ({
	x: Math.round(Math.max(J, Math.min(e, window.innerWidth - n - J))),
	y: Math.round(Math.max(J, Math.min(t, window.innerHeight - r - J)))
}), le = (e, t) => {
	let [n, r] = D(() => e.storage.get("place", null)), [i, a] = D(null), o = E(null), s = S(() => {
		let e = t.current?.getBoundingClientRect();
		if (!e) return;
		let r = document.querySelector("[data-volt-part=\"chat-field\"]")?.getBoundingClientRect(), i = {
			x: (r?.width ? r.left + r.width / 2 : window.innerWidth / 2) - e.width / 2,
			y: (r?.height ? r.top - Y : window.innerHeight - oe) - e.height
		}, o = document.querySelector(".volt-walk-stick")?.getBoundingClientRect();
		o?.height && o.right > i.x && o.top < i.y + e.height && (i.y = o.top - Y - e.height);
		let s = ce(n ?? i, e.width, e.height);
		a((e) => ((e, t) => e !== null && Math.abs(e.x - t.x) < 1 && Math.abs(e.y - t.y) < 1)(e, s) ? e : s);
	}, [t, n]);
	return w(s), C(() => {
		let e = setInterval(s, se);
		return window.addEventListener("resize", s), () => {
			clearInterval(e), window.removeEventListener("resize", s);
		};
	}, [s]), {
		place: i,
		grip: {
			onPointerDown: (e) => {
				e.button === 0 && i && (e.currentTarget.setPointerCapture(e.pointerId), o.current = {
					x: e.clientX - i.x,
					y: e.clientY - i.y
				});
			},
			onPointerMove: (e) => {
				o.current && r({
					x: e.clientX - o.current.x,
					y: e.clientY - o.current.y
				});
			},
			onLostPointerCapture: () => {
				o.current && n && i && e.storage.set("place", i), o.current = null;
			},
			onDoubleClick: () => {
				e.storage.remove("place"), r(null);
			}
		}
	};
}, 
// src/Bar.tsx
ue = [
	0,
	1,
	2,
	3,
	4,
	5,
	6,
	7,
	8
], de = 3, et = 40, tt = 500, X = 4, nt = {
	2: "buildbar.status.limit",
	3: "buildbar.status.rights",
	4: "buildbar.status.rights",
	5: "buildbar.status.group",
	6: "buildbar.status.visitors"
}, rt = () => {
	let e = f().getSelectedRoomObjectData(f().activeRoomId);
	return e?.operation === "OBJECT_PLACE" ? e : null;
}, it = (e) => !!e && (e.isOwner || e.controllerLevel >= de), at = (e) => it(e.volt.state.room.use()) ? /* @__PURE__ */ z(ot, { ...e }) : null, ot = ({ volt: e, profiles: t, placing: n, height: r, catalogue: i }) => {
	let a = t.bar.use(), o = n.held.use(), s = r.use(), c = t.active(a), l = a.profiles.findIndex((e) => e.id === a.active), u = E(null), { place: d, grip: p } = le(e, u), [m, h] = D(() => e.storage.get("small", !1)), [g, _] = D(null), [v, y] = D(null), [b, x] = D(-1), [w, T] = D(null), O = ee(te()) && o !== null, k = E(0), A = E(!1), { getBuilderFurniPlaceableStatus: j, resetPlacedOfferData: M } = ne(), N = (e) => c?.slots.find((t) => t.slot === e) ?? null, P = (t) => F(e, t).name, I = (t) => F(e, t).icon, L = S(() => {
		let t = nt[j({})];
		return t && e.notifications.bubble({ message: e.text(t) }), !t;
	}, [e, j]);
	C(() => {
		t.bar.get().profiles.length || t.open();
	}, [t]), C(() => n.setCheck(L), [n, L]), C(() => (_(null), n.stop), [n, a.active]);
	let V = (e) => {
		let t = N(e);
		t ? (_(null), o?.slot === e ? n.stop() : L() && n.start(t)) : (n.stop(), _((t) => t?.kind === "pick" && t.slot === e ? null : {
			kind: "pick",
			slot: e
		}));
	}, H = (e) => {
		c && (t.put(c.id, e), o?.slot === e.slot && n.start(e));
	}, U = (e, t) => {
		H({
			slot: e,
			offerId: t.offerId,
			typeId: t.typeId,
			wall: t.wall,
			param: t.param,
			direction: -1,
			state: 0
		}), _(null);
	}, re = async (t) => {
		let r = rt();
		if (x(-1), !r || n.held.get()) return;
		let { id: a, typeId: o } = r;
		f().cancelRoomObjectInsert(), M();
		let s = a < 0 ? await i.find(-a, o).catch(() => null) : null;
		s ? U(t, s) : e.notifications.bubble({ message: e.text("buildbar.only.builders") });
	}, W = (t) => {
		let i = Math.round(Math.max(0, Math.min(et, t.value)) * 100) / 100;
		r.set({
			on: t.on,
			value: i
		}), e.storage.set("height", {
			on: t.on,
			value: i
		}), n.heightChanged();
	}, G = async (e) => {
		let n = e.trim();
		y(null), c && n && n !== c.name && !await t.rename(c.id, n) && y(n);
	}, K = E(() => !1);
	if (K.current = (e) => {
		if (e.key === "Escape" && (g || o)) return g ? _(null) : n.stop(), !0;
		if (!e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return !1;
		let r = /^Digit([1-9])$/.exec(e.code);
		return r ? (e.repeat || V(Number(r[1]) - 1), !0) : e.code !== "ArrowUp" && e.code !== "ArrowDown" ? !1 : (t.step(e.code === "ArrowUp" ? -1 : 1), !0);
	}, C(() => {
		let e = (e) => {
			K.current(e) && (e.preventDefault(), e.stopImmediatePropagation());
		};
		return window.addEventListener("keydown", e, !0), () => window.removeEventListener("keydown", e, !0);
	}, []), !c) return null;
	let q = (e) => {
		e.key === "Enter" && e.currentTarget.blur(), (e.key === "ArrowUp" || e.key === "ArrowDown") && (e.preventDefault(), T(null), W({
			on: !0,
			value: s.value + (e.key === "ArrowUp" ? .1 : -.1)
		}));
	}, J = g?.kind === "options" ? N(g.slot) : null;
	return /* @__PURE__ */ B("div", {
		ref: u,
		className: "buildbar",
		role: "toolbar",
		"aria-label": e.text("buildbar.title"),
		onMouseDown: (e) => {
			e.target.closest("input, select, option") || (e.preventDefault(), u.current?.contains(document.activeElement) && document.activeElement.blur());
		},
		onKeyDown: (e) => {
			(e.target instanceof HTMLInputElement || e.target instanceof HTMLSelectElement || e.key === "Enter" || e.key === " ") && e.stopPropagation();
		},
		style: {
			left: d?.x ?? 0,
			top: d?.y ?? 0,
			visibility: d && !O ? "visible" : "hidden"
		},
		children: [
			o && !g && /* @__PURE__ */ z("div", {
				className: "buildbar-hint",
				children: e.text("buildbar.stop", { name: P(o) })
			}),
			g && (g.kind !== "options" || J) && /* @__PURE__ */ B(st, {
				volt: e,
				bar: u.current,
				slot: g.kind === "profiles" ? -1 : g.slot,
				kind: g.kind,
				title: e.text(g.kind === "pick" ? "buildbar.pick" : "buildbar.profiles"),
				name: J ? P(J) : null,
				onClose: () => _(null),
				children: [
					g.kind === "pick" && /* @__PURE__ */ z(ae, {
						volt: e,
						catalogue: i,
						onPick: (e) => U(g.slot, e)
					}),
					J && /* @__PURE__ */ z(ie, {
						volt: e,
						furni: J,
						onChange: H,
						onReplace: () => _({
							kind: "pick",
							slot: J.slot
						}),
						onRemove: () => {
							o?.slot === J.slot && n.stop(), _(null), t.clear(c.id, J.slot);
						}
					}, J.typeId),
					g.kind === "profiles" && a.profiles.map((n) => /* @__PURE__ */ B("div", {
						className: "buildbar-row",
						"data-active": n.id === a.active || void 0,
						children: [/* @__PURE__ */ B("button", {
							type: "button",
							className: "buildbar-choose",
							onClick: () => {
								_(null), t.select(n.id);
							},
							children: [/* @__PURE__ */ z("div", {
								className: "buildbar-row-name",
								children: n.name
							}), /* @__PURE__ */ z("div", {
								className: "buildbar-icons",
								children: n.slots.slice(0, 5).map((e) => /* @__PURE__ */ z("img", {
									src: I(e),
									alt: "",
									draggable: !1
								}, e.slot))
							})]
						}), a.profiles.length > 1 && /* @__PURE__ */ z("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.delete", { name: n.name }),
							"aria-label": e.text("buildbar.delete", { name: n.name }),
							onClick: () => void t.remove(n),
							children: /* @__PURE__ */ z("i", { className: "buildbar-cross" })
						})]
					}, n.id))
				]
			}),
			/* @__PURE__ */ B("div", {
				className: "buildbar-tab",
				children: [
					v === null ? /* @__PURE__ */ z("button", {
						type: "button",
						className: "buildbar-name",
						title: e.text("buildbar.profiles"),
						"aria-expanded": g?.kind === "profiles",
						onClick: () => _(g?.kind === "profiles" ? null : { kind: "profiles" }),
						children: c.name
					}) : /* @__PURE__ */ z("input", {
						className: "buildbar-field buildbar-rename",
						autoFocus: !0,
						value: v,
						maxLength: a.longestName,
						"aria-label": e.text("buildbar.rename"),
						onFocus: (e) => e.target.select(),
						onChange: (e) => y(e.target.value),
						onBlur: (e) => void G(e.target.value),
						onKeyDown: (e) => {
							e.key === "Enter" && e.currentTarget.blur(), e.key === "Escape" && (e.currentTarget.value = c.name, e.currentTarget.blur());
						}
					}),
					/* @__PURE__ */ z("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text("buildbar.rename"),
						"aria-label": e.text("buildbar.rename"),
						onClick: () => y(c.name),
						children: /* @__PURE__ */ z("i", { className: "buildbar-pencil" })
					}),
					a.profiles.length > 1 && /* @__PURE__ */ B(R, { children: [
						/* @__PURE__ */ z("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.previous"),
							"aria-label": e.text("buildbar.previous"),
							onClick: () => t.step(-1),
							children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-left" })
						}),
						/* @__PURE__ */ z("div", {
							className: "buildbar-count",
							children: `${l + 1}/${a.profiles.length}`
						}),
						/* @__PURE__ */ z("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.following"),
							"aria-label": e.text("buildbar.following"),
							onClick: () => t.step(1),
							children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-right" })
						})
					] }),
					a.profiles.length < a.mostProfiles && /* @__PURE__ */ z("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text("buildbar.add"),
						"aria-label": e.text("buildbar.add"),
						onClick: async () => {
							await t.add() && y(t.active()?.name ?? null);
						},
						children: /* @__PURE__ */ z("i", { className: "buildbar-plus" })
					})
				]
			}),
			/* @__PURE__ */ B("div", {
				className: "buildbar-body",
				children: [
					/* @__PURE__ */ z("div", {
						className: "buildbar-grip",
						title: e.text("buildbar.move"),
						...p
					}),
					/* @__PURE__ */ z("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text(m ? "buildbar.expand" : "buildbar.minimise"),
						"aria-label": e.text(m ? "buildbar.expand" : "buildbar.minimise"),
						"aria-expanded": !m,
						onClick: () => {
							_(null), h(!m), e.storage.set("small", !m);
						},
						children: /* @__PURE__ */ z("i", { className: m ? "buildbar-plus" : "buildbar-minus" })
					}),
					!m && /* @__PURE__ */ B(R, { children: [/* @__PURE__ */ z("div", {
						className: "buildbar-slots",
						children: ue.map((t) => {
							let r = N(t), i = r ? e.text("buildbar.slot", {
								name: P(r),
								number: t + 1
							}) : e.text("buildbar.empty");
							return /* @__PURE__ */ B("button", {
								type: "button",
								className: "buildbar-slot",
								title: i,
								"aria-label": `${t + 1}: ${i}`,
								"aria-pressed": o?.slot === t,
								"data-over": b === t || void 0,
								"data-open": g && g.kind !== "profiles" && g.slot === t || void 0,
								onClick: () => {
									A.current || V(t);
								},
								onContextMenu: (e) => {
									e.preventDefault(), r && _({
										kind: "options",
										slot: t
									});
								},
								onPointerDown: (e) => {
									A.current = !1, window.clearTimeout(k.current), r && e.pointerType === "touch" && (k.current = window.setTimeout(() => {
										A.current = !0, _({
											kind: "options",
											slot: t
										});
									}, tt));
								},
								onPointerEnter: () => {
									rt() && !n.held.get() && x(t);
								},
								onPointerLeave: () => {
									window.clearTimeout(k.current), x(-1);
								},
								onPointerUp: () => {
									window.clearTimeout(k.current), re(t);
								},
								children: [
									r ? /* @__PURE__ */ z("img", {
										src: I(r),
										alt: "",
										draggable: !1
									}) : /* @__PURE__ */ z("i", { className: "buildbar-plus" }),
									/* @__PURE__ */ z("div", {
										className: "buildbar-number",
										children: t + 1
									}),
									r && /* @__PURE__ */ z("div", { className: "buildbar-club" })
								]
							}, t);
						})
					}), /* @__PURE__ */ B("div", {
						className: "buildbar-height",
						children: [/* @__PURE__ */ z("button", {
							type: "button",
							className: "buildbar-lock",
							"aria-pressed": s.on,
							title: e.text("buildbar.height"),
							"aria-label": e.text("buildbar.height"),
							onClick: () => W({
								...s,
								on: !s.on
							}),
							children: "Z"
						}), s.on && /* @__PURE__ */ B(R, { children: [/* @__PURE__ */ z("input", {
							className: "buildbar-field",
							inputMode: "decimal",
							"aria-label": e.text("buildbar.height"),
							value: w ?? s.value.toFixed(2),
							onFocus: (e) => e.target.select(),
							onChange: (e) => T(e.target.value),
							onKeyDown: q,
							onBlur: () => {
								let e = Number.parseFloat((w ?? "").replace(",", "."));
								Number.isFinite(e) && W({
									on: !0,
									value: e
								}), T(null);
							}
						}), /* @__PURE__ */ B("div", {
							className: "buildbar-steps",
							children: [/* @__PURE__ */ z("button", {
								type: "button",
								"aria-label": e.text("buildbar.higher"),
								onClick: () => W({
									on: !0,
									value: s.value + .1
								}),
								children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-up" })
							}), /* @__PURE__ */ z("button", {
								type: "button",
								"aria-label": e.text("buildbar.lower"),
								onClick: () => W({
									on: !0,
									value: s.value - .1
								}),
								children: /* @__PURE__ */ z("i", { className: "buildbar-arrow is-down" })
							})]
						})] })]
					})] })
				]
			})
		]
	});
}, st = ({ volt: e, bar: t, slot: n, kind: r, title: i, name: a, onClose: o, children: s }) => {
	let c = E(null), [l, u] = D({ visibility: "hidden" });
	return w(() => {
		if (!t || !c.current) return;
		let e = t.getBoundingClientRect(), r = t.querySelectorAll(".buildbar-slots > *")[n]?.getBoundingClientRect() ?? e, { offsetWidth: i, offsetHeight: a } = c.current, o = n < 0 ? e.left : r.left + r.width / 2 - i / 2, s = Math.max(X, Math.min(o, window.innerWidth - i - X)) - e.left, l = e.top - a - X > 0 || e.top > window.innerHeight - e.bottom ? {
			left: s,
			bottom: "100%",
			marginBottom: X
		} : {
			left: s,
			top: "100%",
			marginTop: X
		};
		u((e) => e.left === l.left && e.bottom === l.bottom && e.visibility === void 0 ? e : l);
	}), /* @__PURE__ */ B("div", {
		ref: c,
		className: `buildbar-panel is-${r}`,
		role: "dialog",
		"aria-label": a ?? i,
		style: l,
		children: [/* @__PURE__ */ B("div", {
			className: "buildbar-head",
			children: [/* @__PURE__ */ z("div", {
				className: "buildbar-title",
				children: a ?? i
			}), /* @__PURE__ */ z("button", {
				type: "button",
				className: "buildbar-mini",
				title: e.text("buildbar.close"),
				"aria-label": e.text("buildbar.close"),
				onClick: o,
				children: /* @__PURE__ */ z("i", { className: "buildbar-cross" })
			})]
		}), s]
	});
}, 
// src/catalogue.ts
Z = "BUILDERS_CLUB", ct = 15e3, lt = (e, t, n) => new Promise((r, i) => {
	let a = (e) => {
		clearTimeout(s), l().removeMessageEvent(o), e();
	}, o = new e((e) => {
		let t = n(e);
		t !== null && a(() => r(t));
	}), s = setTimeout(() => a(() => i(/* @__PURE__ */ Error("The Builders Club catalogue did not answer."))), ct);
	l().registerMessageEvent(o), t();
}), ut = (e) => [...e.visible && e.pageId >= 0 && e.offerIds.length ? [{
	id: e.pageId,
	name: e.localization,
	offerIds: [...e.offerIds]
}] : [], ...e.children.flatMap(ut)], dt = () => {
	let e = null, t = /* @__PURE__ */ new Map(), n = () => e ??= lt(o, () => N(new s(Z)), (e) => {
		let t = e.getParser();
		return t.catalogType === Z ? ut(t.root) : null;
	}).catch((t) => {
		throw e = null, t;
	}), r = (e) => {
		let n = t.get(e);
		return n || ((n = lt(a, () => N(new c(e, -1, Z)), (t) => {
			let n = t.getParser();
			return n.catalogType !== Z || n.pageId !== e ? null : n.offers.flatMap(({ offerId: e, products: t }) => {
				let n = t.length === 1 ? t[0] : null, r = String(n?.productType).toLowerCase();
				return n && (r === "s" || r === "i") ? [{
					offerId: e,
					typeId: n.furniClassId,
					wall: r === "i",
					param: n.extraParam ?? ""
				}] : [];
			});
		})).catch(() => t.delete(e)), t.set(e, n)), n;
	};
	return {
		loadIndex: n,
		loadPage: r,
		find: async (e, t) => {
			for (let i of await n()) {
				if (!i.offerIds.includes(e)) continue;
				let n = (await r(i.id)).find((n) => n.offerId === e && n.typeId === t);
				if (n) return n;
			}
			return null;
		}
	};
}, 
// src/messages.gen.ts
Q = ((e) => Object.freeze({ ...e }))({
	use: Object.freeze({
		kind: "fromClient",
		name: "buildbar.use"
	}),
	add: e("buildbar.add"),
	clearSlot: e("buildbar.clear_slot"),
	open: e("buildbar.open"),
	remove: e("buildbar.remove"),
	rename: e("buildbar.rename"),
	select: e("buildbar.select"),
	setSlot: e("buildbar.set_slot")
}), 
// src/placing.ts
en = -1, tn = -1e9, nn = (e, t) => {
	let n = e.store(null), r = tn, a = -1, o = -1, s = null, c = 0, l = () => !0, d = (n) => {
		let { on: r, value: i } = t.get();
		e.messages.send(Q.use, {
			typeId: n && !n.wall ? n.typeId : 0,
			hasHeight: r,
			height: i,
			state: n?.state ?? 0
		});
	}, p = (e) => (r--, s = null, f().processRoomObjectPlacement(_.CATALOG, r, e.wall ? g.WALL : g.FLOOR, e.typeId, e.param)), v = () => f().getSelectedRoomObjectData(a)?.id === r, x = () => {
		n.get() && (cancelAnimationFrame(c), v() && f().cancelRoomObjectInsert(), n.set(null), d(null));
	}, S = () => {
		let e = n.get();
		if (!e) return;
		if (!v() || f().activeRoomId !== a) return x();
		if (c = requestAnimationFrame(S), e.wall) return;
		let i = f().getRoomObject(a, r, g.FLOOR);
		if (!i) {
			s = null;
			return;
		}
		if (i !== s) {
			s = i;
			for (let e = 0; e < 8 && o >= 0 && Math.round(i.getDirection().x / 45) % 8 !== o && f().rotateActiveObjectPreview(!0); e++);
			e.state > 0 && i.processUpdateMessage(new m(e.state, null));
		}
		let { on: l, value: u } = t.get(), d = i.getLocation();
		l && d.z !== u && i.setLocation(new y(d.x, d.y, u));
	}, C = (e) => {
		let t = n.get();
		if (t && e.objectId === r) {
			if (e.placedInRoom && !l()) return x();
			e.placedInRoom && (t.wall ? N(new i(en, t.offerId, t.param, e.wallLocation)) : (o = e.direction, N(new b(en, t.offerId, t.param, e.x, e.y, e.direction)))), p(t);
		}
	};
	return u().addEventListener(h.PLACED, C), {
		held: n,
		stop: x,
		start: (e) => {
			x(), a = f().activeRoomId, o = e.direction, p(e) && (n.set(e), d(e), c = requestAnimationFrame(S));
		},
		setCheck: (e) => {
			l = e;
		},
		heightChanged: () => {
			n.get() && d(n.get());
		},
		dispose: () => {
			x(), u().removeEventListener(h.PLACED, C);
		}
	};
}, 
// src/profiles.ts
rn = {
	error: "",
	profiles: [],
	active: 0,
	mostProfiles: 0,
	longestName: 25
}, an = (e) => {
	let t = e.store(rn), n = 0, r = async (r) => {
		let i = ++n;
		try {
			let a = await r;
			return i === n && t.set(a), a.error && e.notifications.bubble({ message: e.text(`buildbar.error.${a.error}`) }), !a.error;
		} catch {
			return e.notifications.bubble({ message: e.text("buildbar.error.server") }), !1;
		}
	}, i = (e = t.get()) => e.profiles.find((t) => t.id === e.active) ?? null, a = (n) => {
		n !== t.get().active && (t.set({
			...t.get(),
			active: n
		}), r(e.messages.request(Q.select, { profileId: n })));
	};
	return {
		bar: t,
		active: i,
		select: a,
		open: () => r(e.messages.request(Q.open, { firstName: e.text("buildbar.first") })),
		add: () => {
			let n = new Set(t.get().profiles.map((e) => e.name.toLowerCase())), i = n.size + 1;
			for (; n.has(e.text("buildbar.next", { number: i }).toLowerCase());) i++;
			return r(e.messages.request(Q.add, { name: e.text("buildbar.next", { number: i }) }));
		},
		rename: (t, n) => r(e.messages.request(Q.rename, {
			profileId: t,
			name: n
		})),
		remove: async (t) => {
			await e.dialogs.confirm({
				title: e.text("buildbar.title"),
				message: e.text("buildbar.delete.ask", { name: t.name })
			}) && await r(e.messages.request(Q.remove, { profileId: t.id }));
		},
		step: (e) => {
			let { profiles: n, active: r } = t.get(), i = n.findIndex((e) => e.id === r);
			n.length > 1 && a(n[(i + e + n.length) % n.length].id);
		},
		put: (t, n) => r(e.messages.request(Q.setSlot, {
			profileId: t,
			furni: n
		})),
		clear: (t, n) => r(e.messages.request(Q.clearSlot, {
			profileId: t,
			slot: n
		}))
	};
}, 
// src/index.tsx
$ = null, on = (e) => {
	let t = p().viewerSession;
	t && u().dispatchEvent(new v(v.CHAT_EVENT, t, t.ownRoomIndex, e, v.CHAT_TYPE_WHISPER));
}, sn = {
	activate(e) {
		let t = e.store(e.storage.get("height", {
			on: !1,
			value: 0
		})), n = e.store(e.storage.get("shown", !0)), r = an(e), i = nn(e, t), a = {
			volt: e,
			profiles: r,
			placing: i,
			height: t,
			catalogue: dt()
		};
		$ = i.dispose, e.screen.add({
			id: "buildbar.bar",
			place: "room",
			component: () => n.use() ? /* @__PURE__ */ z(at, { ...a }) : null
		}), e.roomTools.add({
			id: "buildbar.tool",
			icon: e.asset("img/icon.png"),
			label: "buildbar.title",
			onClick: () => {
				if (!it(e.state.room.get())) return on(e.text("buildbar.no.permission"));
				n.set(!n.get()), e.storage.set("shown", n.get());
			}
		}), e.events.on("room.left", i.stop);
	},
	deactivate() {
		$?.(), $ = null;
	}
};
export { sn as default };
