// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Input"), a = /* @__PURE__ */ t("Checkbox"), o = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = globalThis.__voltSharedModules.react, u = (e, t) => e[t], d = /* @__PURE__ */ u(l, "useEffect"), f = /* @__PURE__ */ u(l, "useState"), p = globalThis.__voltSharedModules["react/jsx-runtime"], m = (e, t) => e[t], h = /* @__PURE__ */ m(p, "jsx"), g = /* @__PURE__ */ m(p, "jsxs"), _ = {
	height: "0",
	step: "0.1",
	state: "1",
	rotation: "2"
}, v = (e) => e.trim() === "" ? NaN : Number(e.replace(",", ".")), y = (e) => e >= 0 && e <= 40, b = (e, t) => Number.isInteger(e) && e >= 0 && e <= t, x = [
	{
		direction: "West",
		turn: -45
	},
	{
		direction: "North",
		turn: 45
	},
	{
		direction: "South",
		turn: -135
	},
	{
		direction: "East",
		turn: 135
	}
], S = ({ turn: e }) => /* @__PURE__ */ h("svg", {
	"aria-hidden": "true",
	className: "buildtool-arrow",
	viewBox: "0 0 12 12",
	style: { transform: `rotate(${e}deg)` },
	children: /* @__PURE__ */ h("path", {
		d: "M6 1 L10.5 6 H7.5 V11 H4.5 V6 H1.5 Z",
		fill: "currentColor"
	})
}), C = ({ volt: e, label: t, disabled: n, onPick: i }) => /* @__PURE__ */ g("div", {
	className: "buildtool-pad",
	children: [/* @__PURE__ */ h("div", {
		className: "buildtool-label",
		children: t
	}), /* @__PURE__ */ h("div", {
		className: "buildtool-pad__keys",
		children: x.map(({ direction: t, turn: a }) => /* @__PURE__ */ g(r, {
			disabled: n,
			onClick: () => i(t),
			children: [/* @__PURE__ */ h(S, { turn: a }), /* @__PURE__ */ h("span", {
				className: "buildtool-hidden",
				children: e.text(`buildtool.direction.${t.toLowerCase()}`)
			})]
		}, t))
	})]
}), w = ({ value: e, onChange: t }) => /* @__PURE__ */ h("div", {
	className: "buildtool-field",
	children: /* @__PURE__ */ h(i, {
		type: "text",
		value: e,
		maxLength: 6,
		onChange: t
	})
}), T = ({ volt: e, selection: t, status: i, busy: o, clickSelects: s, tool: c }) => {
	let { count: l, limit: u, canUndo: p, canRedo: m, furni: x } = t.use(), T = e.state.room.use(), E = i.use(), D = o.use(), O = s.use(), [{ height: k, step: A, state: j, rotation: M }, N] = f(_), P = (e, t) => {
		_[e] = t, N({ ..._ });
	};
	if (d(() => e.roomTools.highlightFurni(x), [e, x]), d(() => () => e.roomTools.highlightFurni([]), [e]), d(() => O ? e.roomTools.onAreaSelect(c.selectArea).remove : void 0, [
		e,
		c,
		O
	]), !T) return /* @__PURE__ */ h(n, {
		title: e.text("buildtool.title"),
		width: 268,
		children: /* @__PURE__ */ h("div", {
			className: "buildtool buildtool-note",
			children: e.text("buildtool.no_room")
		})
	});
	let F = !D && l > 0, I = v(k), L = v(A), R = v(j), z = v(M), B = T.isOwner || T.controllerLevel > 0;
	return /* @__PURE__ */ h(n, {
		title: e.text("buildtool.title"),
		width: 268,
		children: /* @__PURE__ */ g("div", {
			className: "buildtool",
			children: [
				/* @__PURE__ */ g("section", {
					className: "buildtool-section",
					children: [
						/* @__PURE__ */ h(a, {
							checked: O,
							label: e.text("buildtool.click_selects"),
							onChange: (e) => s.set(e)
						}),
						/* @__PURE__ */ h("div", {
							className: "buildtool-note",
							children: e.text("buildtool.drag_hint")
						}),
						/* @__PURE__ */ h("div", {
							className: "buildtool-count",
							children: e.text(l === 1 ? "buildtool.selected.one" : "buildtool.selected", {
								count: l,
								limit: u
							})
						}),
						/* @__PURE__ */ g("div", {
							className: "buildtool-row buildtool-row--three",
							children: [
								/* @__PURE__ */ h(r, {
									disabled: !F,
									onClick: () => c.grow("Area"),
									children: e.text("buildtool.area")
								}),
								/* @__PURE__ */ h(r, {
									disabled: !F,
									onClick: () => c.grow("SameKind"),
									children: e.text("buildtool.same_kind")
								}),
								/* @__PURE__ */ h(r, {
									disabled: !F,
									onClick: c.clear,
									children: e.text("buildtool.clear")
								})
							]
						})
					]
				}),
				/* @__PURE__ */ g("section", {
					className: "buildtool-section buildtool-pads",
					children: [/* @__PURE__ */ h(C, {
						volt: e,
						label: e.text("buildtool.move"),
						disabled: !F,
						onPick: c.move
					}), /* @__PURE__ */ h(C, {
						volt: e,
						label: e.text("buildtool.copy"),
						disabled: !F,
						onPick: c.copy
					})]
				}),
				/* @__PURE__ */ g("section", {
					className: "buildtool-section buildtool-grid",
					children: [
						/* @__PURE__ */ h("div", {
							className: "buildtool-label",
							children: e.text("buildtool.height")
						}),
						/* @__PURE__ */ h(w, {
							value: k,
							onChange: (e) => P("height", e)
						}),
						/* @__PURE__ */ h(r, {
							disabled: !F || !y(I),
							onClick: () => c.setHeight(I),
							children: e.text("buildtool.set")
						}),
						/* @__PURE__ */ h("div", {
							className: "buildtool-label",
							children: e.text("buildtool.step")
						}),
						/* @__PURE__ */ h(w, {
							value: A,
							onChange: (e) => P("step", e)
						}),
						/* @__PURE__ */ g("div", {
							className: "buildtool-row",
							children: [/* @__PURE__ */ g(r, {
								disabled: !F || !(L > 0 && y(L)),
								onClick: () => c.raise(L),
								children: [/* @__PURE__ */ h(S, { turn: 0 }), /* @__PURE__ */ h("span", {
									className: "buildtool-hidden",
									children: e.text("buildtool.up")
								})]
							}), /* @__PURE__ */ g(r, {
								disabled: !F || !(L > 0 && y(L)),
								onClick: () => c.raise(-L),
								children: [/* @__PURE__ */ h(S, { turn: 180 }), /* @__PURE__ */ h("span", {
									className: "buildtool-hidden",
									children: e.text("buildtool.down")
								})]
							})]
						}),
						/* @__PURE__ */ h("div", {
							className: "buildtool-label",
							children: e.text("buildtool.state")
						}),
						/* @__PURE__ */ h(w, {
							value: j,
							onChange: (e) => P("state", e)
						}),
						/* @__PURE__ */ h(r, {
							disabled: !F || !b(R, 999),
							onClick: () => c.setState(R),
							children: e.text("buildtool.set")
						}),
						/* @__PURE__ */ h("div", {
							className: "buildtool-label",
							children: e.text("buildtool.rotation")
						}),
						/* @__PURE__ */ h(w, {
							value: M,
							onChange: (e) => P("rotation", e)
						}),
						/* @__PURE__ */ h(r, {
							disabled: !F || !b(z, 7),
							onClick: () => c.rotate(z),
							children: e.text("buildtool.set")
						})
					]
				}),
				/* @__PURE__ */ g("section", {
					className: "buildtool-section buildtool-row buildtool-row--three",
					children: [
						/* @__PURE__ */ h(r, {
							disabled: D || !p,
							onClick: c.undo,
							children: e.text("buildtool.undo")
						}),
						/* @__PURE__ */ h(r, {
							disabled: D || !m,
							onClick: c.redo,
							children: e.text("buildtool.redo")
						}),
						/* @__PURE__ */ h(r, {
							variant: "danger",
							disabled: !F,
							onClick: c.pickUp,
							children: e.text("buildtool.pick_up")
						})
					]
				}),
				(E || !B) && /* @__PURE__ */ h("div", {
					className: "buildtool-note",
					children: E || e.text("buildtool.no_rights")
				})
			]
		})
	});
}, E = c({
	selection: o("buildtool.selection"),
	clear: s("buildtool.clear"),
	copy: s("buildtool.copy"),
	grow: s("buildtool.grow"),
	height: s("buildtool.height"),
	move: s("buildtool.move"),
	pickUp: s("buildtool.pick_up"),
	raise: s("buildtool.raise"),
	redo: s("buildtool.redo"),
	rotate: s("buildtool.rotate"),
	select: s("buildtool.select"),
	selectArea: s("buildtool.select_area"),
	state: s("buildtool.state"),
	undo: s("buildtool.undo")
}), D = "buildtool.main", O = e({ activate(e) {
	let t = e.store({
		count: 0,
		limit: 0,
		canUndo: !1,
		canRedo: !1,
		furni: []
	}), n = e.store(""), r = e.store(!1), i = e.store(!0), a = (t, n) => {
		if (!n.ok) return e.text(`buildtool.error.${n.error ?? "failed"}`);
		if (t === "select" || t === "clear" || t === "select_area") return "";
		let { done: r = 0, failed: i = 0 } = n, a = e.text(`buildtool.done.${t}`, { done: r });
		return i > 0 ? `${a} ${e.text("buildtool.done.failed", { failed: i })}` : a;
	}, o = async (t, i) => {
		if (!r.get()) {
			r.set(!0);
			try {
				n.set(a(t, await i()));
			} catch {
				n.set(e.text("buildtool.error.no_answer"));
			} finally {
				r.set(!1);
			}
		}
	}, s = {
		selectArea: (t) => o("select_area", () => e.messages.request(E.selectArea, t)),
		grow: (t) => o("grow", () => e.messages.request(E.grow, { how: t })),
		clear: () => o("clear", () => e.messages.request(E.clear, {})),
		move: (t) => o("move", () => e.messages.request(E.move, { direction: t })),
		copy: (t) => o("copy", () => e.messages.request(E.copy, { direction: t })),
		setHeight: (t) => o("change", () => e.messages.request(E.height, { height: t })),
		raise: (t) => o("change", () => e.messages.request(E.raise, { by: t })),
		setState: (t) => o("change", () => e.messages.request(E.state, { state: t })),
		rotate: (t) => o("change", () => e.messages.request(E.rotate, { rotation: t })),
		pickUp: async () => {
			let n = t.get().count;
			await e.dialogs.confirm({
				title: e.text("buildtool.pick_up"),
				message: e.text("buildtool.pick_up.confirm", { count: n }),
				confirmText: e.text("buildtool.pick_up")
			}) && await o("pick_up", () => e.messages.request(E.pickUp, {}));
		},
		undo: () => o("undo", () => e.messages.request(E.undo, {})),
		redo: () => o("redo", () => e.messages.request(E.redo, {}))
	};
	e.messages.on(E.selection, (e) => t.set(e)), e.events.on("room.left", () => n.set("")), e.events.on("furni.clicked", (t) => {
		t.kind === "floor" && e.windows.isOpen(D) && i.get() && o("select", () => e.messages.request(E.select, { furni: t.id }));
	}), e.windows.register(D, () => /* @__PURE__ */ h(T, {
		volt: e,
		selection: t,
		status: n,
		busy: r,
		clickSelects: i,
		tool: s
	})), e.roomTools.add({
		id: "buildtool.tool",
		icon: e.asset("img/icon.png"),
		label: "buildtool.title",
		onClick: () => e.windows.toggle(D)
	}), e.links.register("buildtool/open", () => e.windows.open(D));
} });
export { O as default };
