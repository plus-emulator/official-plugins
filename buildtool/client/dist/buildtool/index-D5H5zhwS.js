// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Input"), a = /* @__PURE__ */ t("Checkbox"), o = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = /* @__PURE__ */ ((e, t) => e[t])(globalThis.__voltSharedModules.react, "useState"), u = globalThis.__voltSharedModules["react/jsx-runtime"], d = (e, t) => e[t], f = /* @__PURE__ */ d(u, "jsx"), p = /* @__PURE__ */ d(u, "jsxs"), m = {
	height: "0",
	step: "0.1",
	state: "1",
	rotation: "2"
}, h = (e) => e.trim() === "" ? NaN : Number(e.replace(",", ".")), g = (e) => e >= 0 && e <= 40, _ = (e, t) => Number.isInteger(e) && e >= 0 && e <= t, v = [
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
], y = ({ turn: e }) => /* @__PURE__ */ f("svg", {
	"aria-hidden": "true",
	className: "buildtool-arrow",
	viewBox: "0 0 12 12",
	style: { transform: `rotate(${e}deg)` },
	children: /* @__PURE__ */ f("path", {
		d: "M6 1 L10.5 6 H7.5 V11 H4.5 V6 H1.5 Z",
		fill: "currentColor"
	})
}), b = ({ volt: e, label: t, disabled: n, onPick: i }) => /* @__PURE__ */ p("div", {
	className: "buildtool-pad",
	children: [/* @__PURE__ */ f("div", {
		className: "buildtool-label",
		children: t
	}), /* @__PURE__ */ f("div", {
		className: "buildtool-pad__keys",
		children: v.map(({ direction: t, turn: a }) => /* @__PURE__ */ p(r, {
			disabled: n,
			onClick: () => i(t),
			children: [/* @__PURE__ */ f(y, { turn: a }), /* @__PURE__ */ f("span", {
				className: "buildtool-hidden",
				children: e.text(`buildtool.direction.${t.toLowerCase()}`)
			})]
		}, t))
	})]
}), x = ({ value: e, onChange: t }) => /* @__PURE__ */ f("div", {
	className: "buildtool-field",
	children: /* @__PURE__ */ f(i, {
		type: "text",
		value: e,
		maxLength: 6,
		onChange: t
	})
}), S = ({ volt: e, selection: t, status: i, busy: o, clickSelects: s, tool: c }) => {
	let { count: u, limit: d, canUndo: v, canRedo: S } = t.use(), C = e.state.room.use(), w = i.use(), T = o.use(), E = s.use(), [{ height: D, step: O, state: k, rotation: A }, j] = l(m), M = (e, t) => {
		m[e] = t, j({ ...m });
	};
	if (!C) return /* @__PURE__ */ f(n, {
		title: e.text("buildtool.title"),
		width: 268,
		children: /* @__PURE__ */ f("div", {
			className: "buildtool buildtool-note",
			children: e.text("buildtool.no_room")
		})
	});
	let N = !T && u > 0, P = h(D), F = h(O), I = h(k), L = h(A), R = C.isOwner || C.controllerLevel > 0;
	return /* @__PURE__ */ f(n, {
		title: e.text("buildtool.title"),
		width: 268,
		children: /* @__PURE__ */ p("div", {
			className: "buildtool",
			children: [
				/* @__PURE__ */ p("section", {
					className: "buildtool-section",
					children: [
						/* @__PURE__ */ f(a, {
							checked: E,
							label: e.text("buildtool.click_selects"),
							onChange: (e) => s.set(e)
						}),
						/* @__PURE__ */ f("div", {
							className: "buildtool-count",
							children: e.text(u === 1 ? "buildtool.selected.one" : "buildtool.selected", {
								count: u,
								limit: d
							})
						}),
						/* @__PURE__ */ p("div", {
							className: "buildtool-row buildtool-row--three",
							children: [
								/* @__PURE__ */ f(r, {
									disabled: !N,
									onClick: () => c.grow("Area"),
									children: e.text("buildtool.area")
								}),
								/* @__PURE__ */ f(r, {
									disabled: !N,
									onClick: () => c.grow("SameKind"),
									children: e.text("buildtool.same_kind")
								}),
								/* @__PURE__ */ f(r, {
									disabled: !N,
									onClick: c.clear,
									children: e.text("buildtool.clear")
								})
							]
						})
					]
				}),
				/* @__PURE__ */ p("section", {
					className: "buildtool-section buildtool-pads",
					children: [/* @__PURE__ */ f(b, {
						volt: e,
						label: e.text("buildtool.move"),
						disabled: !N,
						onPick: c.move
					}), /* @__PURE__ */ f(b, {
						volt: e,
						label: e.text("buildtool.copy"),
						disabled: !N,
						onPick: c.copy
					})]
				}),
				/* @__PURE__ */ p("section", {
					className: "buildtool-section buildtool-grid",
					children: [
						/* @__PURE__ */ f("div", {
							className: "buildtool-label",
							children: e.text("buildtool.height")
						}),
						/* @__PURE__ */ f(x, {
							value: D,
							onChange: (e) => M("height", e)
						}),
						/* @__PURE__ */ f(r, {
							disabled: !N || !g(P),
							onClick: () => c.setHeight(P),
							children: e.text("buildtool.set")
						}),
						/* @__PURE__ */ f("div", {
							className: "buildtool-label",
							children: e.text("buildtool.step")
						}),
						/* @__PURE__ */ f(x, {
							value: O,
							onChange: (e) => M("step", e)
						}),
						/* @__PURE__ */ p("div", {
							className: "buildtool-row",
							children: [/* @__PURE__ */ p(r, {
								disabled: !N || !(F > 0 && g(F)),
								onClick: () => c.raise(F),
								children: [/* @__PURE__ */ f(y, { turn: 0 }), /* @__PURE__ */ f("span", {
									className: "buildtool-hidden",
									children: e.text("buildtool.up")
								})]
							}), /* @__PURE__ */ p(r, {
								disabled: !N || !(F > 0 && g(F)),
								onClick: () => c.raise(-F),
								children: [/* @__PURE__ */ f(y, { turn: 180 }), /* @__PURE__ */ f("span", {
									className: "buildtool-hidden",
									children: e.text("buildtool.down")
								})]
							})]
						}),
						/* @__PURE__ */ f("div", {
							className: "buildtool-label",
							children: e.text("buildtool.state")
						}),
						/* @__PURE__ */ f(x, {
							value: k,
							onChange: (e) => M("state", e)
						}),
						/* @__PURE__ */ f(r, {
							disabled: !N || !_(I, 999),
							onClick: () => c.setState(I),
							children: e.text("buildtool.set")
						}),
						/* @__PURE__ */ f("div", {
							className: "buildtool-label",
							children: e.text("buildtool.rotation")
						}),
						/* @__PURE__ */ f(x, {
							value: A,
							onChange: (e) => M("rotation", e)
						}),
						/* @__PURE__ */ f(r, {
							disabled: !N || !_(L, 7),
							onClick: () => c.rotate(L),
							children: e.text("buildtool.set")
						})
					]
				}),
				/* @__PURE__ */ p("section", {
					className: "buildtool-section buildtool-row buildtool-row--three",
					children: [
						/* @__PURE__ */ f(r, {
							disabled: T || !v,
							onClick: c.undo,
							children: e.text("buildtool.undo")
						}),
						/* @__PURE__ */ f(r, {
							disabled: T || !S,
							onClick: c.redo,
							children: e.text("buildtool.redo")
						}),
						/* @__PURE__ */ f(r, {
							variant: "danger",
							disabled: !N,
							onClick: c.pickUp,
							children: e.text("buildtool.pick_up")
						})
					]
				}),
				(w || !R) && /* @__PURE__ */ f("div", {
					className: "buildtool-note",
					children: w || e.text("buildtool.no_rights")
				})
			]
		})
	});
}, C = c({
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
	state: s("buildtool.state"),
	undo: s("buildtool.undo")
}), w = "buildtool.main", T = e({ activate(e) {
	let t = e.store({
		count: 0,
		limit: 0,
		canUndo: !1,
		canRedo: !1
	}), n = e.store(""), r = e.store(!1), i = e.store(!0), a = (t, n) => {
		if (!n.ok) return e.text(`buildtool.error.${n.error ?? "failed"}`);
		if (t === "select" || t === "clear") return "";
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
		grow: (t) => o("grow", () => e.messages.request(C.grow, { how: t })),
		clear: () => o("clear", () => e.messages.request(C.clear, {})),
		move: (t) => o("move", () => e.messages.request(C.move, { direction: t })),
		copy: (t) => o("copy", () => e.messages.request(C.copy, { direction: t })),
		setHeight: (t) => o("change", () => e.messages.request(C.height, { height: t })),
		raise: (t) => o("change", () => e.messages.request(C.raise, { by: t })),
		setState: (t) => o("change", () => e.messages.request(C.state, { state: t })),
		rotate: (t) => o("change", () => e.messages.request(C.rotate, { rotation: t })),
		pickUp: async () => {
			let n = t.get().count;
			await e.dialogs.confirm({
				title: e.text("buildtool.pick_up"),
				message: e.text("buildtool.pick_up.confirm", { count: n }),
				confirmText: e.text("buildtool.pick_up")
			}) && await o("pick_up", () => e.messages.request(C.pickUp, {}));
		},
		undo: () => o("undo", () => e.messages.request(C.undo, {})),
		redo: () => o("redo", () => e.messages.request(C.redo, {}))
	};
	e.messages.on(C.selection, (e) => t.set(e)), e.events.on("room.left", () => n.set("")), e.events.on("furni.clicked", (t) => {
		t.kind === "floor" && e.windows.isOpen(w) && i.get() && o("select", () => e.messages.request(C.select, { furni: t.id }));
	}), e.windows.register(w, () => /* @__PURE__ */ f(S, {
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
		onClick: () => e.windows.toggle(w)
	}), e.links.register("buildtool/open", () => e.windows.open(w));
} });
export { T as default };
