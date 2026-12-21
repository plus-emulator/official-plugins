// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Text"), a = /* @__PURE__ */ t("Input"), o = /* @__PURE__ */ t("FurniImage"), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = /* @__PURE__ */ ((e, t) => e[t])(globalThis.__voltSharedModules.react, "useState"), u = globalThis.__voltSharedModules["react/jsx-runtime"], d = (e, t) => e[t], f = /* @__PURE__ */ d(u, "jsx"), p = /* @__PURE__ */ d(u, "jsxs"), m = (e, t) => Math.min(t, Math.max(1, Number.isFinite(e) ? Math.trunc(e) : 1)), h = ({ volt: e, furni: t, busy: n, remove: s, cancel: c }) => {
	let u = t.itemIds.length, d = Math.min(u, 500), [h, g] = l("1"), _ = m(Number.parseInt(h, 10), d), v = n.use(), y = (e) => g(String(m(e, d)));
	return /* @__PURE__ */ p("div", {
		className: "deleteitem",
		children: [
			/* @__PURE__ */ p("div", {
				className: "deleteitem__head",
				children: [/* @__PURE__ */ f("div", {
					className: "deleteitem__image",
					children: /* @__PURE__ */ f(o, {
						typeId: t.typeId,
						kind: t.kind
					})
				}), /* @__PURE__ */ p("div", {
					className: "deleteitem__about",
					children: [/* @__PURE__ */ f(i, {
						bold: !0,
						children: t.name
					}), /* @__PURE__ */ f(i, {
						small: !0,
						variant: "gray",
						children: e.text("deleteitem.owned", { count: u.toLocaleString() })
					})]
				})]
			}),
			u > 1 && /* @__PURE__ */ p("div", {
				className: "deleteitem__amount",
				children: [
					/* @__PURE__ */ f(i, {
						small: !0,
						children: e.text("deleteitem.amount")
					}),
					/* @__PURE__ */ p("div", {
						className: "deleteitem__stepper",
						children: [
							/* @__PURE__ */ f("button", {
								type: "button",
								className: "deleteitem__step",
								"aria-label": e.text("deleteitem.less"),
								disabled: v || _ <= 1,
								onClick: () => y(_ - 1),
								children: "−"
							}),
							/* @__PURE__ */ f(a, {
								type: "number",
								value: h,
								disabled: v,
								onChange: g
							}),
							/* @__PURE__ */ f("button", {
								type: "button",
								className: "deleteitem__step",
								"aria-label": e.text("deleteitem.more"),
								disabled: v || _ >= d,
								onClick: () => y(_ + 1),
								children: "+"
							}),
							/* @__PURE__ */ f(r, {
								variant: "secondary",
								disabled: v || _ >= d,
								onClick: () => y(d),
								children: e.text("deleteitem.max")
							})
						]
					}),
					u > 500 && /* @__PURE__ */ f(i, {
						small: !0,
						variant: "gray",
						children: e.text("deleteitem.limit", { count: 500 .toLocaleString() })
					})
				]
			}),
			/* @__PURE__ */ f(i, {
				small: !0,
				variant: "danger",
				children: e.text("deleteitem.warning")
			}),
			/* @__PURE__ */ p("div", {
				className: "deleteitem__actions",
				children: [/* @__PURE__ */ f(r, {
					variant: "secondary",
					disabled: v,
					onClick: c,
					children: e.text("deleteitem.cancel")
				}), /* @__PURE__ */ f(r, {
					variant: "danger",
					disabled: v,
					onClick: () => s(_),
					children: e.text("deleteitem.delete")
				})]
			})
		]
	});
}, g = c({ delete: s("deleteitem.delete") }), _ = "deleteitem.window", v = e({ activate(e) {
	let t = e.store(null), r = e.store(!1), i = (t) => {
		let n = `deleteitem.error.${t}`;
		return e.text(n) === n ? e.text("deleteitem.error.refused") : e.text(n);
	}, a = async (t, n) => {
		if (r.get()) return;
		let a = {
			count: n.toLocaleString(),
			name: t.name
		};
		if (await e.dialogs.confirm({
			title: e.text("deleteitem.title"),
			message: e.text("deleteitem.confirm", a),
			confirmText: e.text("deleteitem.delete"),
			danger: !0
		})) {
			r.set(!0);
			try {
				let r = await e.messages.request(g.delete, { furni: t.itemIds.slice(-n) });
				if (!r.ok) {
					await e.dialogs.alert({
						title: e.text("deleteitem.title"),
						message: i(r.error)
					});
					return;
				}
				e.windows.close(_), e.notifications.bubble({ message: e.text("deleteitem.done", {
					count: r.deleted.toLocaleString(),
					name: t.name
				}) });
			} catch {
				await e.dialogs.alert({
					title: e.text("deleteitem.title"),
					message: e.text("deleteitem.error.no_answer")
				});
			} finally {
				r.set(!1);
			}
		}
	};
	e.windows.register(_, () => {
		let i = t.use();
		return /* @__PURE__ */ f(n, {
			title: e.text("deleteitem.title"),
			width: 300,
			children: i && /* @__PURE__ */ f(h, {
				volt: e,
				furni: i,
				busy: r,
				remove: (e) => void a(i, e),
				cancel: () => e.windows.close(_)
			}, i.itemIds.join(","))
		});
	}), e.menus.add({
		id: "deleteitem.delete",
		menu: "inventory-furni",
		label: "deleteitem.action",
		isVisible: (e) => e.itemIds.length > 0,
		onClick: (n) => {
			t.set(n), e.windows.open(_);
		}
	});
} });
export { v as default };
