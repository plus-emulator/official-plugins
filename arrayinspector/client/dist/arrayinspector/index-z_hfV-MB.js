//#region ../../../../Volt/packages/plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Input"), a = /* @__PURE__ */ t("ScrollArea"), o = /* @__PURE__ */ t("LoadingSpinner"), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = globalThis.__voltSharedModules.react, u = (e, t) => e[t], d = /* @__PURE__ */ u(l, "useEffect"), f = /* @__PURE__ */ u(l, "useRef"), p = /* @__PURE__ */ u(l, "useState"), m = c({
	page: s("arrayinspector.page"),
	set: s("arrayinspector.set")
}), h = globalThis.__voltSharedModules["react/jsx-runtime"], g = (e, t) => e[t], _ = /* @__PURE__ */ g(h, "Fragment"), v = /* @__PURE__ */ g(h, "jsx"), y = /* @__PURE__ */ g(h, "jsxs"), b = {
	furni: "Furni",
	user: "User",
	global: "Global",
	context: "Context"
}, x = (e) => e === "furni" || e === "user", S = ({ volt: e, variable: t }) => {
	let n = t.use();
	return n ? /* @__PURE__ */ v(C, {
		volt: e,
		target: n
	}, `${n.holder}:${n.itemId}`) : null;
}, C = ({ volt: e, target: t }) => {
	let [s, c] = p("0"), [l, u] = p(0), [h, g] = p(1), [S, C] = p(0), [w, T] = p({ state: "loading" }), [E, D] = p(null), [O, k] = p(""), A = f(0), j = b[t.holder];
	d(() => {
		let n = ++A.current;
		T({ state: "loading" }), D(null), e.messages.request(m.page, {
			holder: j,
			variable: t.itemId,
			owner: l,
			page: h
		}).then((e) => n === A.current && T({
			state: "ready",
			page: e
		}), () => n === A.current && T({ state: "failed" }));
	}, [
		e,
		j,
		t.itemId,
		l,
		h,
		S
	]);
	let M = () => {
		let e = Number.parseInt(s.trim(), 10);
		u(Number.isFinite(e) && e > 0 ? e : 0), g(1);
	}, N = async () => {
		if (E) {
			try {
				let { result: n } = await e.messages.request(m.set, {
					holder: j,
					variable: t.itemId,
					owner: l,
					...E,
					value: E.value.trim()
				});
				k(n === "Done" ? "" : e.text(`arrayinspector.set.${n}`));
			} catch {
				k(e.text("arrayinspector.no_answer"));
			}
			C((e) => e + 1);
		}
	}, P = w.state === "ready" ? w.page : null, F = P?.fields.length ? P.fields : [{
		id: 0,
		name: e.text("arrayinspector.value")
	}], I = { gridTemplateColumns: `56px repeat(${F.length}, minmax(60px, 1fr))` };
	return /* @__PURE__ */ v(n, {
		title: e.text("arrayinspector.title"),
		width: 460,
		children: /* @__PURE__ */ y("div", {
			className: "arrayinspector",
			children: [
				/* @__PURE__ */ y("div", {
					className: "arrayinspector-head",
					children: [/* @__PURE__ */ v("div", {
						className: "arrayinspector-name",
						children: e.text("arrayinspector.variable", { name: t.name })
					}), /* @__PURE__ */ v(r, {
						variant: "secondary",
						onClick: () => C((e) => e + 1),
						children: e.text("arrayinspector.refresh")
					})]
				}),
				x(t.holder) && /* @__PURE__ */ y("div", {
					className: "arrayinspector-owner",
					children: [
						/* @__PURE__ */ v("div", {
							className: "arrayinspector-label",
							children: e.text(`arrayinspector.owner.${t.holder}`)
						}),
						/* @__PURE__ */ v(i, {
							type: "number",
							value: s,
							maxLength: 10,
							onChange: c
						}),
						/* @__PURE__ */ v(r, {
							onClick: M,
							children: e.text("arrayinspector.load")
						})
					]
				}),
				w.state === "loading" && /* @__PURE__ */ v("div", {
					className: "arrayinspector-empty",
					children: /* @__PURE__ */ v(o, {})
				}),
				w.state === "failed" && /* @__PURE__ */ v("div", {
					className: "arrayinspector-empty",
					children: e.text("arrayinspector.no_answer")
				}),
				P && !P.found && /* @__PURE__ */ v("div", {
					className: "arrayinspector-empty",
					children: e.text("arrayinspector.not_array")
				}),
				P?.found && P.length === 0 && /* @__PURE__ */ v("div", {
					className: "arrayinspector-empty",
					children: e.text("arrayinspector.empty")
				}),
				P?.found && P.length > 0 && /* @__PURE__ */ y(_, { children: [
					/* @__PURE__ */ v("div", {
						className: "arrayinspector-label",
						children: e.text("arrayinspector.summary", {
							filled: P.filled,
							length: P.length
						})
					}),
					/* @__PURE__ */ y("div", {
						className: "arrayinspector-table",
						children: [/* @__PURE__ */ y("div", {
							className: "arrayinspector-row arrayinspector-row--head",
							style: I,
							children: [/* @__PURE__ */ v("div", { children: e.text("arrayinspector.index") }), F.map((e) => /* @__PURE__ */ v("div", { children: e.name }, e.id))]
						}), /* @__PURE__ */ v(a, {
							height: 240,
							children: P.entries.map((e) => /* @__PURE__ */ y("div", {
								className: "arrayinspector-row",
								style: I,
								children: [/* @__PURE__ */ v("div", { children: e.index }), F.map((t, n) => {
									let r = e.filled ? e.values[n] ?? "0" : "/", i = E?.index === e.index && E.field === t.id;
									return P.writable && e.filled ? /* @__PURE__ */ v("div", {
										className: `arrayinspector-cell${i ? " is-picked" : ""}`,
										role: "button",
										tabIndex: 0,
										onClick: () => D({
											index: e.index,
											field: t.id,
											value: r
										}),
										onKeyDown: (n) => n.key === "Enter" && D({
											index: e.index,
											field: t.id,
											value: r
										}),
										children: r
									}, t.id) : /* @__PURE__ */ v("div", { children: r }, t.id);
								})]
							}, e.index))
						})]
					}),
					E && /* @__PURE__ */ y("div", {
						className: "arrayinspector-owner",
						children: [
							/* @__PURE__ */ v("div", {
								className: "arrayinspector-label",
								children: e.text("arrayinspector.edit", { index: E.index })
							}),
							/* @__PURE__ */ v(i, {
								value: E.value,
								maxLength: 64,
								onChange: (e) => D({
									...E,
									value: e
								})
							}),
							/* @__PURE__ */ v(r, {
								onClick: () => void N(),
								children: e.text("arrayinspector.save")
							})
						]
					}),
					!!O && /* @__PURE__ */ v("div", {
						className: "arrayinspector-notice",
						children: O
					}),
					/* @__PURE__ */ y("div", {
						className: "arrayinspector-pager",
						children: [
							/* @__PURE__ */ v(r, {
								disabled: P.page <= 1,
								onClick: () => g(P.page - 1),
								children: e.text("arrayinspector.previous")
							}),
							/* @__PURE__ */ v("div", { children: e.text("arrayinspector.page", {
								page: P.page,
								pages: Math.max(1, P.pages)
							}) }),
							/* @__PURE__ */ v(r, {
								disabled: P.page >= P.pages,
								onClick: () => g(P.page + 1),
								children: e.text("arrayinspector.next")
							})
						]
					})
				] })
			]
		})
	});
}, w = "arrayinspector.main", T = e({ activate(e) {
	let t = e.store(null);
	e.windows.register(w, () => /* @__PURE__ */ v(S, {
		volt: e,
		variable: t
	})), e.menus.add({
		id: "arrayinspector.open",
		menu: "wired-variable",
		label: "arrayinspector.open",
		onClick: (n) => {
			t.set(n), e.windows.open(w);
		}
	}), e.events.on("room.left", () => e.windows.close(w));
} });
//#endregion
export { T as default };
