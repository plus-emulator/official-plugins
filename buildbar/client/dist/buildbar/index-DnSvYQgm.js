var e = (e) => Object.freeze({
	kind: "request",
	name: e
}), 
// node_modules/volt-plugin-sdk/standins/react.js
t = globalThis.__voltSharedModules.react, n = (e, t) => e[t], l = /* @__PURE__ */ n(t, "useCallback"), i = /* @__PURE__ */ n(t, "useEffect"), a = /* @__PURE__ */ n(t, "useLayoutEffect"), o = /* @__PURE__ */ n(t, "useMemo"), s = /* @__PURE__ */ n(t, "useRef"), c = /* @__PURE__ */ n(t, "useState"), 
// node_modules/volt-plugin-sdk/standins/renderer.js
r = globalThis.__voltSharedModules["@volt/renderer"], u = (e, t) => e[t], d = /* @__PURE__ */ u(r, "BuildersClubPlaceRoomItemMessageComposer"), f = /* @__PURE__ */ u(r, "BuildersClubPlaceWallItemMessageComposer"), p = /* @__PURE__ */ u(r, "CatalogPageMessageEvent"), m = /* @__PURE__ */ u(r, "CatalogPagesListEvent"), h = /* @__PURE__ */ u(r, "GetCatalogIndexComposer"), g = /* @__PURE__ */ u(r, "GetCatalogPageComposer"), _ = /* @__PURE__ */ u(r, "GetCommunication"), v = /* @__PURE__ */ u(r, "GetEventDispatcher"), y = /* @__PURE__ */ u(r, "GetRoomContentLoader"), b = /* @__PURE__ */ u(r, "GetRoomEngine"), x = /* @__PURE__ */ u(r, "ObjectDataUpdateMessage"), S = /* @__PURE__ */ u(r, "RoomEngineObjectEvent"), C = /* @__PURE__ */ u(r, "RoomObjectCategory"), w = /* @__PURE__ */ u(r, "RoomObjectPlacementSource"), T = /* @__PURE__ */ u(r, "Vector3d"), 
// node_modules/volt-plugin-sdk/standins/volt.js
E = globalThis.__voltSharedModules["volt/api"], D = globalThis.__voltSharedModules["volt/common"], O = globalThis.__voltSharedModules["volt/hooks"];
globalThis.__voltSharedModules["volt/state"];
var k = (e, t) => e[t], ee = /* @__PURE__ */ k(E, "IsTouchLayout"), A = /* @__PURE__ */ k(E, "LocalizeText"), j = /* @__PURE__ */ k(E, "SendMessageComposer"), te = /* @__PURE__ */ k(E, "useVoltLayout"), ne = /* @__PURE__ */ k(D, "LayoutFurniImageView"), re = /* @__PURE__ */ k(O, "useCatalogActions"), 
// src/look.ts
M = (e, { typeId: t, wall: n, param: r }) => {
	let i = e.gameData.furni(t, n ? "wall" : "floor"), a = n && i?.className === "poster" && r !== "";
	return {
		name: a ? A(`poster_${r}_name`) : i?.name ?? "",
		className: i?.className ?? "",
		icon: a ? b().getFurnitureWallIconUrl(t, r) : i?.iconUrl ?? ""
	};
}, 
// node_modules/volt-plugin-sdk/standins/react-jsx-runtime.js
N = globalThis.__voltSharedModules["react/jsx-runtime"], P = (e, t) => e[t], F = /* @__PURE__ */ P(N, "Fragment"), I = /* @__PURE__ */ P(N, "jsx"), L = /* @__PURE__ */ P(N, "jsxs"), 
// src/Options.tsx
R = 200, z = 40, B = 64, V = 100, H = (e) => {
	let t = y().getCollection(e.split("*")[0])?.data;
	if (!t) return null;
	let n = (t.logic?.model?.directions ?? []).map((e) => Math.round(e / 45) % 8), r = t.visualizations?.find((e) => e.size === B)?.animations ?? {}, i = Object.keys(r).map(Number).filter((e) => e >= 0 && e < V);
	return {
		directions: [...new Set(n)].sort(),
		states: [.../* @__PURE__ */ new Set([0, ...i])].sort((e, t) => e - t)
	};
}, ie = ({ volt: e, furni: t, onChange: n, onReplace: r, onRemove: a }) => {
	let o = e.gameData.furni(t.typeId, t.wall ? "wall" : "floor")?.className ?? "", [s, l] = c(() => H(o));
	i(() => {
		let e = 0, t = setInterval(() => {
			let n = H(o);
			n && l(n), (n || ++e >= z) && clearInterval(t);
		}, R);
		return () => clearInterval(t);
	}, [o]);
	let u = t.wall ? [] : s?.directions ?? [], d = t.wall ? [] : s?.states ?? [], f = u.includes(t.direction) ? t.direction : u[0] ?? 2, p = (e) => n({
		...t,
		direction: u[(u.indexOf(f) + e + u.length) % u.length]
	}), m = (e) => /* @__PURE__ */ I(ne, {
		productType: t.wall ? "i" : "s",
		productClassId: t.typeId,
		direction: f,
		extraData: t.param,
		state: e > 0 ? e : -1
	});
	return /* @__PURE__ */ L(F, { children: [
		/* @__PURE__ */ L("div", {
			className: "buildbar-preview",
			children: [
				u.length > 1 && /* @__PURE__ */ I("button", {
					type: "button",
					className: "buildbar-mini",
					title: e.text("buildbar.turn.left"),
					"aria-label": e.text("buildbar.turn.left"),
					onClick: () => p(-1),
					children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-left" })
				}),
				/* @__PURE__ */ I("div", {
					className: "buildbar-picture",
					children: m(t.state)
				}),
				u.length > 1 && /* @__PURE__ */ I("button", {
					type: "button",
					className: "buildbar-mini",
					title: e.text("buildbar.turn.right"),
					"aria-label": e.text("buildbar.turn.right"),
					onClick: () => p(1),
					children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-right" })
				})
			]
		}),
		d.length > 1 && /* @__PURE__ */ L(F, { children: [/* @__PURE__ */ I("div", {
			className: "buildbar-label",
			children: e.text("buildbar.state")
		}), /* @__PURE__ */ I("div", {
			className: "buildbar-states",
			children: d.map((r, i) => /* @__PURE__ */ L("button", {
				type: "button",
				className: "buildbar-slot",
				"aria-pressed": r === t.state,
				"aria-label": `${e.text("buildbar.state")} ${i + 1}`,
				onClick: () => n({
					...t,
					state: r
				}),
				children: [/* @__PURE__ */ I("div", {
					className: "buildbar-thumb",
					children: m(r)
				}), /* @__PURE__ */ I("div", {
					className: "buildbar-number",
					children: i + 1
				})]
			}, r))
		})] }),
		/* @__PURE__ */ L("div", {
			className: "buildbar-actions",
			children: [/* @__PURE__ */ I("button", {
				type: "button",
				className: "buildbar-button",
				onClick: r,
				children: e.text("buildbar.change")
			}), /* @__PURE__ */ I("button", {
				type: "button",
				className: "buildbar-button",
				onClick: a,
				children: e.text("buildbar.remove")
			})]
		})
	] });
}, 
// src/Picker.tsx
U = 120, W = 4, G = (e) => [...new Map(e.map((e) => [e.offerId, e])).values()], ae = ({ volt: e, catalogue: t, onPick: n }) => {
	let [r, a] = c([]), [l, u] = c(-1), [d, f] = c(""), [p, m] = c(/* @__PURE__ */ new Map()), [h, g] = c(!1), [_, v] = c(!0), [y, b] = c(U), x = s(null), S = d.trim().toLowerCase(), C = S.length > 1;
	i(() => {
		let e = !0;
		return t.loadIndex().then((t) => {
			e && (a(t), u(t[0]?.id ?? -1), t.length || v(!1));
		}, () => {
			e && g(!0);
		}), () => {
			e = !1;
		};
	}, [t]), i(() => {
		if (l < 0) return;
		let e = !0, n = C ? r.map((e) => e.id) : [l];
		return v(!0), Promise.all(Array.from({ length: W }, async () => {
			for (let r = n.shift(); e && r !== void 0; r = n.shift()) {
				let n = r, i = await t.loadPage(n).catch(() => null);
				e && i && m((e) => e.get(n) === i ? e : new Map(e).set(n, i));
			}
		})).then(() => {
			e && v(!1);
		}), () => {
			e = !1;
		};
	}, [
		t,
		r,
		l,
		C
	]), i(() => {
		b(U), x.current?.scrollTo(0, 0);
	}, [l, S]);
	let w = o(() => C ? G([...p.values()].flat()).filter((t) => {
		let { name: n, className: r } = M(e, t);
		return `${n} ${r}`.toLowerCase().includes(S);
	}) : G(p.get(l) ?? []), [
		e,
		p,
		l,
		C,
		S
	]);
	return h ? /* @__PURE__ */ I("div", {
		className: "buildbar-note",
		children: e.text("buildbar.unavailable")
	}) : /* @__PURE__ */ L(F, { children: [/* @__PURE__ */ L("div", {
		className: "buildbar-find",
		children: [/* @__PURE__ */ I("input", {
			className: "buildbar-field",
			type: "search",
			autoFocus: !0,
			value: d,
			placeholder: e.text("buildbar.search"),
			"aria-label": e.text("buildbar.search"),
			onChange: (e) => f(e.target.value)
		}), /* @__PURE__ */ L("div", {
			className: "buildbar-select",
			children: [/* @__PURE__ */ I("select", {
				className: "buildbar-field",
				value: l,
				disabled: C,
				"aria-label": e.text("buildbar.pick"),
				onChange: (e) => u(Number(e.target.value)),
				children: r.map((e) => /* @__PURE__ */ I("option", {
					value: e.id,
					children: e.name
				}, e.id))
			}), /* @__PURE__ */ I("i", { className: "buildbar-arrow is-down" })]
		})]
	}), /* @__PURE__ */ L("div", {
		ref: x,
		className: "buildbar-list",
		onScroll: ({ currentTarget: e }) => {
			e.scrollTop + e.clientHeight > e.scrollHeight - 80 && y < w.length && b(y + U);
		},
		children: [w.slice(0, y).map((t) => {
			let { name: r, icon: i } = M(e, t);
			return /* @__PURE__ */ I("button", {
				type: "button",
				className: "buildbar-slot",
				title: r,
				"aria-label": r,
				onClick: () => n(t),
				children: /* @__PURE__ */ I("img", {
					src: i,
					alt: "",
					loading: "lazy",
					draggable: !1
				})
			}, t.offerId);
		}), !w.length && /* @__PURE__ */ I("div", {
			className: "buildbar-note",
			children: e.text(_ ? "buildbar.loading" : "buildbar.none")
		})]
	})] });
}, 
// src/place.ts
K = 4, q = 12, J = 120, oe = 1e3, se = ({ x: e, y: t }, n, r) => ({
	x: Math.round(Math.max(K, Math.min(e, window.innerWidth - n - K))),
	y: Math.round(Math.max(K, Math.min(t, window.innerHeight - r - K)))
}), ce = (e, t) => {
	let [n, r] = c(() => e.storage.get("place", null)), [o, u] = c(null), d = s(null), f = l(() => {
		let e = t.current?.getBoundingClientRect();
		if (!e) return;
		let r = document.querySelector("[data-volt-part=\"chat-field\"]")?.getBoundingClientRect(), i = {
			x: (r?.width ? r.left + r.width / 2 : window.innerWidth / 2) - e.width / 2,
			y: (r?.height ? r.top - q : window.innerHeight - J) - e.height
		}, a = document.querySelector(".volt-walk-stick")?.getBoundingClientRect();
		a?.height && a.right > i.x && a.top < i.y + e.height && (i.y = a.top - q - e.height);
		let o = se(n ?? i, e.width, e.height);
		u((e) => ((e, t) => e !== null && Math.abs(e.x - t.x) < 1 && Math.abs(e.y - t.y) < 1)(e, o) ? e : o);
	}, [t, n]);
	return a(f), i(() => {
		let e = setInterval(f, oe);
		return window.addEventListener("resize", f), () => {
			clearInterval(e), window.removeEventListener("resize", f);
		};
	}, [f]), {
		place: o,
		grip: {
			onPointerDown: (e) => {
				e.button === 0 && o && (e.currentTarget.setPointerCapture(e.pointerId), d.current = {
					x: e.clientX - o.x,
					y: e.clientY - o.y
				});
			},
			onPointerMove: (e) => {
				d.current && r({
					x: e.clientX - d.current.x,
					y: e.clientY - d.current.y
				});
			},
			onLostPointerCapture: () => {
				d.current && n && o && e.storage.set("place", o), d.current = null;
			},
			onDoubleClick: () => {
				e.storage.remove("place"), r(null);
			}
		}
	};
}, 
// src/Bar.tsx
le = [
	0,
	1,
	2,
	3,
	4,
	5,
	6,
	7,
	8
], ue = 3, de = 40, et = 500, Y = 4, tt = {
	2: "buildbar.status.limit",
	3: "buildbar.status.rights",
	4: "buildbar.status.rights",
	5: "buildbar.status.group",
	6: "buildbar.status.visitors"
}, X = () => {
	let e = b().getSelectedRoomObjectData(b().activeRoomId);
	return e?.operation === "OBJECT_PLACE" ? e : null;
}, nt = (e) => {
	let t = e.volt.state.room.use();
	return t && (t.isOwner || t.controllerLevel >= ue) ? /* @__PURE__ */ I(rt, { ...e }) : null;
}, rt = ({ volt: e, profiles: t, placing: n, height: r, catalogue: a }) => {
	let o = t.bar.use(), u = n.held.use(), d = r.use(), f = t.active(o), p = o.profiles.findIndex((e) => e.id === o.active), m = s(null), { place: h, grip: g } = ce(e, m), [_, v] = c(() => e.storage.get("small", !1)), [y, x] = c(null), [S, C] = c(null), [w, T] = c(-1), [E, D] = c(null), O = ee(te()) && u !== null, k = s(0), A = s(!1), { getBuilderFurniPlaceableStatus: j, resetPlacedOfferData: ne } = re(), N = (e) => f?.slots.find((t) => t.slot === e) ?? null, P = (t) => M(e, t).name, R = (t) => M(e, t).icon, z = l(() => {
		let t = tt[j({})];
		return t && e.notifications.bubble({ message: e.text(t) }), !t;
	}, [e, j]);
	i(() => {
		t.bar.get().profiles.length || t.open();
	}, [t]), i(() => n.setCheck(z), [n, z]), i(() => (x(null), n.stop), [n, o.active]);
	let B = (e) => {
		let t = N(e);
		t ? (x(null), u?.slot === e ? n.stop() : z() && n.start(t)) : (n.stop(), x((t) => t?.kind === "pick" && t.slot === e ? null : {
			kind: "pick",
			slot: e
		}));
	}, V = (e) => {
		f && (t.put(f.id, e), u?.slot === e.slot && n.start(e));
	}, H = (e, t) => {
		V({
			slot: e,
			offerId: t.offerId,
			typeId: t.typeId,
			wall: t.wall,
			param: t.param,
			direction: -1,
			state: 0
		}), x(null);
	}, U = async (t) => {
		let r = X();
		if (T(-1), !r || n.held.get()) return;
		let { id: i, typeId: o } = r;
		b().cancelRoomObjectInsert(), ne();
		let s = i < 0 ? await a.find(-i, o).catch(() => null) : null;
		s ? H(t, s) : e.notifications.bubble({ message: e.text("buildbar.only.builders") });
	}, W = (t) => {
		let i = Math.round(Math.max(0, Math.min(de, t.value)) * 100) / 100;
		r.set({
			on: t.on,
			value: i
		}), e.storage.set("height", {
			on: t.on,
			value: i
		}), n.heightChanged();
	}, G = async (e) => {
		let n = e.trim();
		C(null), f && n && n !== f.name && !await t.rename(f.id, n) && C(n);
	}, K = s(() => !1);
	if (K.current = (e) => {
		if (e.key === "Escape" && (y || u)) return y ? x(null) : n.stop(), !0;
		if (!e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return !1;
		let r = /^Digit([1-9])$/.exec(e.code);
		return r ? (e.repeat || B(Number(r[1]) - 1), !0) : e.code !== "ArrowUp" && e.code !== "ArrowDown" ? !1 : (t.step(e.code === "ArrowUp" ? -1 : 1), !0);
	}, i(() => {
		let e = (e) => {
			K.current(e) && (e.preventDefault(), e.stopImmediatePropagation());
		};
		return window.addEventListener("keydown", e, !0), () => window.removeEventListener("keydown", e, !0);
	}, []), !f) return null;
	let q = (e) => {
		e.key === "Enter" && e.currentTarget.blur(), (e.key === "ArrowUp" || e.key === "ArrowDown") && (e.preventDefault(), D(null), W({
			on: !0,
			value: d.value + (e.key === "ArrowUp" ? .1 : -.1)
		}));
	}, J = y?.kind === "options" ? N(y.slot) : null;
	return /* @__PURE__ */ L("div", {
		ref: m,
		className: "buildbar",
		role: "toolbar",
		"aria-label": e.text("buildbar.title"),
		onMouseDown: (e) => {
			e.target.closest("input, select, option") || (e.preventDefault(), m.current?.contains(document.activeElement) && document.activeElement.blur());
		},
		onKeyDown: (e) => {
			(e.target instanceof HTMLInputElement || e.target instanceof HTMLSelectElement || e.key === "Enter" || e.key === " ") && e.stopPropagation();
		},
		style: {
			left: h?.x ?? 0,
			top: h?.y ?? 0,
			visibility: h && !O ? "visible" : "hidden"
		},
		children: [
			u && !y && /* @__PURE__ */ I("div", {
				className: "buildbar-hint",
				children: e.text("buildbar.stop", { name: P(u) })
			}),
			y && (y.kind !== "options" || J) && /* @__PURE__ */ L(it, {
				volt: e,
				bar: m.current,
				slot: y.kind === "profiles" ? -1 : y.slot,
				kind: y.kind,
				title: e.text(y.kind === "pick" ? "buildbar.pick" : "buildbar.profiles"),
				name: J ? P(J) : null,
				onClose: () => x(null),
				children: [
					y.kind === "pick" && /* @__PURE__ */ I(ae, {
						volt: e,
						catalogue: a,
						onPick: (e) => H(y.slot, e)
					}),
					J && /* @__PURE__ */ I(ie, {
						volt: e,
						furni: J,
						onChange: V,
						onReplace: () => x({
							kind: "pick",
							slot: J.slot
						}),
						onRemove: () => {
							u?.slot === J.slot && n.stop(), x(null), t.clear(f.id, J.slot);
						}
					}, J.typeId),
					y.kind === "profiles" && o.profiles.map((n) => /* @__PURE__ */ L("div", {
						className: "buildbar-row",
						"data-active": n.id === o.active || void 0,
						children: [/* @__PURE__ */ L("button", {
							type: "button",
							className: "buildbar-choose",
							onClick: () => {
								x(null), t.select(n.id);
							},
							children: [/* @__PURE__ */ I("div", {
								className: "buildbar-row-name",
								children: n.name
							}), /* @__PURE__ */ I("div", {
								className: "buildbar-icons",
								children: n.slots.slice(0, 5).map((e) => /* @__PURE__ */ I("img", {
									src: R(e),
									alt: "",
									draggable: !1
								}, e.slot))
							})]
						}), o.profiles.length > 1 && /* @__PURE__ */ I("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.delete", { name: n.name }),
							"aria-label": e.text("buildbar.delete", { name: n.name }),
							onClick: () => void t.remove(n),
							children: /* @__PURE__ */ I("i", { className: "buildbar-cross" })
						})]
					}, n.id))
				]
			}),
			/* @__PURE__ */ L("div", {
				className: "buildbar-tab",
				children: [
					S === null ? /* @__PURE__ */ I("button", {
						type: "button",
						className: "buildbar-name",
						title: e.text("buildbar.profiles"),
						"aria-expanded": y?.kind === "profiles",
						onClick: () => x(y?.kind === "profiles" ? null : { kind: "profiles" }),
						children: f.name
					}) : /* @__PURE__ */ I("input", {
						className: "buildbar-field buildbar-rename",
						autoFocus: !0,
						value: S,
						maxLength: o.longestName,
						"aria-label": e.text("buildbar.rename"),
						onFocus: (e) => e.target.select(),
						onChange: (e) => C(e.target.value),
						onBlur: (e) => void G(e.target.value),
						onKeyDown: (e) => {
							e.key === "Enter" && e.currentTarget.blur(), e.key === "Escape" && (e.currentTarget.value = f.name, e.currentTarget.blur());
						}
					}),
					/* @__PURE__ */ I("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text("buildbar.rename"),
						"aria-label": e.text("buildbar.rename"),
						onClick: () => C(f.name),
						children: /* @__PURE__ */ I("i", { className: "buildbar-pencil" })
					}),
					o.profiles.length > 1 && /* @__PURE__ */ L(F, { children: [
						/* @__PURE__ */ I("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.previous"),
							"aria-label": e.text("buildbar.previous"),
							onClick: () => t.step(-1),
							children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-left" })
						}),
						/* @__PURE__ */ I("div", {
							className: "buildbar-count",
							children: `${p + 1}/${o.profiles.length}`
						}),
						/* @__PURE__ */ I("button", {
							type: "button",
							className: "buildbar-mini",
							title: e.text("buildbar.following"),
							"aria-label": e.text("buildbar.following"),
							onClick: () => t.step(1),
							children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-right" })
						})
					] }),
					o.profiles.length < o.mostProfiles && /* @__PURE__ */ I("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text("buildbar.add"),
						"aria-label": e.text("buildbar.add"),
						onClick: async () => {
							await t.add() && C(t.active()?.name ?? null);
						},
						children: /* @__PURE__ */ I("i", { className: "buildbar-plus" })
					})
				]
			}),
			/* @__PURE__ */ L("div", {
				className: "buildbar-body",
				children: [
					/* @__PURE__ */ I("div", {
						className: "buildbar-grip",
						title: e.text("buildbar.move"),
						...g
					}),
					/* @__PURE__ */ I("button", {
						type: "button",
						className: "buildbar-mini",
						title: e.text(_ ? "buildbar.expand" : "buildbar.minimise"),
						"aria-label": e.text(_ ? "buildbar.expand" : "buildbar.minimise"),
						"aria-expanded": !_,
						onClick: () => {
							x(null), v(!_), e.storage.set("small", !_);
						},
						children: /* @__PURE__ */ I("i", { className: _ ? "buildbar-plus" : "buildbar-minus" })
					}),
					!_ && /* @__PURE__ */ L(F, { children: [/* @__PURE__ */ I("div", {
						className: "buildbar-slots",
						children: le.map((t) => {
							let r = N(t), i = r ? e.text("buildbar.slot", {
								name: P(r),
								number: t + 1
							}) : e.text("buildbar.empty");
							return /* @__PURE__ */ L("button", {
								type: "button",
								className: "buildbar-slot",
								title: i,
								"aria-label": `${t + 1}: ${i}`,
								"aria-pressed": u?.slot === t,
								"data-over": w === t || void 0,
								"data-open": y && y.kind !== "profiles" && y.slot === t || void 0,
								onClick: () => {
									A.current || B(t);
								},
								onContextMenu: (e) => {
									e.preventDefault(), r && x({
										kind: "options",
										slot: t
									});
								},
								onPointerDown: (e) => {
									A.current = !1, window.clearTimeout(k.current), r && e.pointerType === "touch" && (k.current = window.setTimeout(() => {
										A.current = !0, x({
											kind: "options",
											slot: t
										});
									}, et));
								},
								onPointerEnter: () => {
									X() && !n.held.get() && T(t);
								},
								onPointerLeave: () => {
									window.clearTimeout(k.current), T(-1);
								},
								onPointerUp: () => {
									window.clearTimeout(k.current), U(t);
								},
								children: [
									r ? /* @__PURE__ */ I("img", {
										src: R(r),
										alt: "",
										draggable: !1
									}) : /* @__PURE__ */ I("i", { className: "buildbar-plus" }),
									/* @__PURE__ */ I("div", {
										className: "buildbar-number",
										children: t + 1
									}),
									r && /* @__PURE__ */ I("div", { className: "buildbar-club" })
								]
							}, t);
						})
					}), /* @__PURE__ */ L("div", {
						className: "buildbar-height",
						children: [/* @__PURE__ */ I("button", {
							type: "button",
							className: "buildbar-lock",
							"aria-pressed": d.on,
							title: e.text("buildbar.height"),
							"aria-label": e.text("buildbar.height"),
							onClick: () => W({
								...d,
								on: !d.on
							}),
							children: "Z"
						}), d.on && /* @__PURE__ */ L(F, { children: [/* @__PURE__ */ I("input", {
							className: "buildbar-field",
							inputMode: "decimal",
							"aria-label": e.text("buildbar.height"),
							value: E ?? d.value.toFixed(2),
							onFocus: (e) => e.target.select(),
							onChange: (e) => D(e.target.value),
							onKeyDown: q,
							onBlur: () => {
								let e = Number.parseFloat((E ?? "").replace(",", "."));
								Number.isFinite(e) && W({
									on: !0,
									value: e
								}), D(null);
							}
						}), /* @__PURE__ */ L("div", {
							className: "buildbar-steps",
							children: [/* @__PURE__ */ I("button", {
								type: "button",
								"aria-label": e.text("buildbar.higher"),
								onClick: () => W({
									on: !0,
									value: d.value + .1
								}),
								children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-up" })
							}), /* @__PURE__ */ I("button", {
								type: "button",
								"aria-label": e.text("buildbar.lower"),
								onClick: () => W({
									on: !0,
									value: d.value - .1
								}),
								children: /* @__PURE__ */ I("i", { className: "buildbar-arrow is-down" })
							})]
						})] })]
					})] })
				]
			})
		]
	});
}, it = ({ volt: e, bar: t, slot: n, kind: r, title: i, name: o, onClose: l, children: u }) => {
	let d = s(null), [f, p] = c({ visibility: "hidden" });
	return a(() => {
		if (!t || !d.current) return;
		let e = t.getBoundingClientRect(), r = t.querySelectorAll(".buildbar-slots > *")[n]?.getBoundingClientRect() ?? e, { offsetWidth: i, offsetHeight: a } = d.current, o = n < 0 ? e.left : r.left + r.width / 2 - i / 2, s = Math.max(Y, Math.min(o, window.innerWidth - i - Y)) - e.left, c = e.top - a - Y > 0 || e.top > window.innerHeight - e.bottom ? {
			left: s,
			bottom: "100%",
			marginBottom: Y
		} : {
			left: s,
			top: "100%",
			marginTop: Y
		};
		p((e) => e.left === c.left && e.bottom === c.bottom && e.visibility === void 0 ? e : c);
	}), /* @__PURE__ */ L("div", {
		ref: d,
		className: `buildbar-panel is-${r}`,
		role: "dialog",
		"aria-label": o ?? i,
		style: f,
		children: [/* @__PURE__ */ L("div", {
			className: "buildbar-head",
			children: [/* @__PURE__ */ I("div", {
				className: "buildbar-title",
				children: o ?? i
			}), /* @__PURE__ */ I("button", {
				type: "button",
				className: "buildbar-mini",
				title: e.text("buildbar.close"),
				"aria-label": e.text("buildbar.close"),
				onClick: l,
				children: /* @__PURE__ */ I("i", { className: "buildbar-cross" })
			})]
		}), u]
	});
}, 
// src/catalogue.ts
Z = "BUILDERS_CLUB", at = 15e3, ot = (e, t, n) => new Promise((r, i) => {
	let a = (e) => {
		clearTimeout(s), _().removeMessageEvent(o), e();
	}, o = new e((e) => {
		let t = n(e);
		t !== null && a(() => r(t));
	}), s = setTimeout(() => a(() => i(/* @__PURE__ */ Error("The Builders Club catalogue did not answer."))), at);
	_().registerMessageEvent(o), t();
}), st = (e) => [...e.visible && e.pageId >= 0 && e.offerIds.length ? [{
	id: e.pageId,
	name: e.localization,
	offerIds: [...e.offerIds]
}] : [], ...e.children.flatMap(st)], ct = () => {
	let e = null, t = /* @__PURE__ */ new Map(), n = () => e ??= ot(m, () => j(new h(Z)), (e) => {
		let t = e.getParser();
		return t.catalogType === Z ? st(t.root) : null;
	}).catch((t) => {
		throw e = null, t;
	}), r = (e) => {
		let n = t.get(e);
		return n || ((n = ot(p, () => j(new g(e, -1, Z)), (t) => {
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
lt = -1, ut = -1e9, dt = (e, t) => {
	let n = e.store(null), r = ut, i = -1, a = -1, o = null, s = 0, c = () => !0, l = (n) => {
		let { on: r, value: i } = t.get();
		e.messages.send(Q.use, {
			typeId: n && !n.wall ? n.typeId : 0,
			hasHeight: r,
			height: i,
			state: n?.state ?? 0
		});
	}, u = (e) => (r--, o = null, b().processRoomObjectPlacement(w.CATALOG, r, e.wall ? C.WALL : C.FLOOR, e.typeId, e.param)), p = () => b().getSelectedRoomObjectData(i)?.id === r, m = () => {
		n.get() && (cancelAnimationFrame(s), p() && b().cancelRoomObjectInsert(), n.set(null), l(null));
	}, h = () => {
		let e = n.get();
		if (!e) return;
		if (!p() || b().activeRoomId !== i) return m();
		if (s = requestAnimationFrame(h), e.wall) return;
		let c = b().getRoomObject(i, r, C.FLOOR);
		if (!c) {
			o = null;
			return;
		}
		if (c !== o) {
			o = c;
			for (let e = 0; e < 8 && a >= 0 && Math.round(c.getDirection().x / 45) % 8 !== a && b().rotateActiveObjectPreview(!0); e++);
			e.state > 0 && c.processUpdateMessage(new x(e.state, null));
		}
		let { on: l, value: u } = t.get(), d = c.getLocation();
		l && d.z !== u && c.setLocation(new T(d.x, d.y, u));
	}, g = (e) => {
		let t = n.get();
		if (t && e.objectId === r) {
			if (e.placedInRoom && !c()) return m();
			e.placedInRoom && (t.wall ? j(new f(lt, t.offerId, t.param, e.wallLocation)) : (a = e.direction, j(new d(lt, t.offerId, t.param, e.x, e.y, e.direction)))), u(t);
		}
	};
	return v().addEventListener(S.PLACED, g), {
		held: n,
		stop: m,
		start: (e) => {
			m(), i = b().activeRoomId, a = e.direction, u(e) && (n.set(e), l(e), s = requestAnimationFrame(h));
		},
		setCheck: (e) => {
			c = e;
		},
		heightChanged: () => {
			n.get() && l(n.get());
		},
		dispose: () => {
			m(), v().removeEventListener(S.PLACED, g);
		}
	};
}, 
// src/profiles.ts
en = {
	error: "",
	profiles: [],
	active: 0,
	mostProfiles: 0,
	longestName: 25
}, tn = (e) => {
	let t = e.store(en), n = 0, r = async (r) => {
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
$ = null, nn = {
	activate(e) {
		let t = e.store(e.storage.get("height", {
			on: !1,
			value: 0
		})), n = e.store(e.storage.get("shown", !0)), r = tn(e), i = dt(e, t), a = {
			volt: e,
			profiles: r,
			placing: i,
			height: t,
			catalogue: ct()
		};
		$ = i.dispose, e.screen.add({
			id: "buildbar.bar",
			place: "room",
			component: () => n.use() ? /* @__PURE__ */ I(nt, { ...a }) : null
		}), e.roomTools.add({
			id: "buildbar.tool",
			icon: e.asset("img/icon.png"),
			label: "buildbar.title",
			onClick: () => {
				n.set(!n.get()), e.storage.set("shown", n.get());
			}
		}), e.events.on("room.left", i.stop);
	},
	deactivate() {
		$?.(), $ = null;
	}
};
export { nn as default };
