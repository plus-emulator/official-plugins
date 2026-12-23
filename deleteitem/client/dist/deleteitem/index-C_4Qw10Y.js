//#region ../../../../Volt/packages/plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Text"), a = /* @__PURE__ */ t("Input"), o = /* @__PURE__ */ t("FurniImage"), s = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), c = (e) => Object.freeze({
	kind: "request",
	name: e
}), l = (e) => Object.freeze({ ...e }), u = /* @__PURE__ */ ((e, t) => e[t])(globalThis.__voltSharedModules.react, "useState"), d = globalThis.__voltSharedModules["react/jsx-runtime"], f = (e, t) => e[t], p = /* @__PURE__ */ f(d, "jsx"), m = /* @__PURE__ */ f(d, "jsxs"), h = (e, t) => Math.min(t, Math.max(1, Number.isFinite(e) ? Math.trunc(e) : 1)), g = ({ volt: e, furni: t, owned: n, busy: s, remove: c, cancel: l }) => {
	let d = Math.max(1, Math.min(n, 500)), [f, g] = u("1"), _ = h(Number.parseInt(f, 10), d), v = s.use(), y = (e) => g(String(h(e, d)));
	return /* @__PURE__ */ m("div", {
		className: "deleteitem",
		children: [
			/* @__PURE__ */ m("div", {
				className: "deleteitem__head",
				children: [/* @__PURE__ */ p("div", {
					className: "deleteitem__image",
					children: /* @__PURE__ */ p(o, {
						typeId: t.typeId,
						kind: t.kind
					})
				}), /* @__PURE__ */ m("div", {
					className: "deleteitem__about",
					children: [/* @__PURE__ */ p(i, {
						bold: !0,
						children: t.name
					}), /* @__PURE__ */ p(i, {
						small: !0,
						variant: "gray",
						children: e.text("deleteitem.owned", { count: n.toLocaleString() })
					})]
				})]
			}),
			n > 1 && /* @__PURE__ */ m("div", {
				className: "deleteitem__amount",
				children: [
					/* @__PURE__ */ p(i, {
						small: !0,
						children: e.text("deleteitem.amount")
					}),
					/* @__PURE__ */ m("div", {
						className: "deleteitem__stepper",
						children: [
							/* @__PURE__ */ p("button", {
								type: "button",
								className: "deleteitem__step",
								"aria-label": e.text("deleteitem.less"),
								disabled: v || _ <= 1,
								onClick: () => y(_ - 1),
								children: "−"
							}),
							/* @__PURE__ */ p(a, {
								type: "number",
								value: f,
								disabled: v,
								onChange: g
							}),
							/* @__PURE__ */ p("button", {
								type: "button",
								className: "deleteitem__step",
								"aria-label": e.text("deleteitem.more"),
								disabled: v || _ >= d,
								onClick: () => y(_ + 1),
								children: "+"
							}),
							/* @__PURE__ */ p(r, {
								variant: "secondary",
								disabled: v || _ >= d,
								onClick: () => y(d),
								children: e.text("deleteitem.max")
							})
						]
					}),
					n > 500 && /* @__PURE__ */ p(i, {
						small: !0,
						variant: "gray",
						children: e.text("deleteitem.limit", { count: 500 .toLocaleString() })
					})
				]
			}),
			/* @__PURE__ */ p(i, {
				small: !0,
				variant: "danger",
				children: e.text("deleteitem.warning")
			}),
			/* @__PURE__ */ m("div", {
				className: "deleteitem__actions",
				children: [/* @__PURE__ */ p(r, {
					variant: "secondary",
					disabled: v,
					onClick: l,
					children: e.text("deleteitem.cancel")
				}), /* @__PURE__ */ p(r, {
					variant: "danger",
					disabled: v || n === 0,
					onClick: () => c(_),
					children: e.text("deleteitem.delete")
				})]
			})
		]
	});
}, _ = l({
	access: s("deleteitem.access"),
	delete: c("deleteitem.delete")
}), v = "deleteitem.window", y = e({ activate(e) {
	let t = e.store(null), r = e.store(!1), i = e.store(!1);
	e.messages.on(_.access, (e) => i.set(e.allowed));
	let a = (e, t) => {
		let n = new Set(t.furni.filter((t) => t.typeId === e.typeId && t.kind === e.kind).flatMap((e) => e.itemIds));
		return e.itemIds.filter((e) => n.has(e));
	}, o = (t) => {
		let n = `deleteitem.error.${t}`;
		return e.text(n) === n ? e.text("deleteitem.error.refused") : e.text(n);
	}, s = async (t, n) => {
		if (!r.get()) {
			r.set(!0);
			try {
				let r = {
					count: n.toLocaleString(),
					name: t.name
				};
				if (!await e.dialogs.confirm({
					title: e.text("deleteitem.title"),
					message: e.text("deleteitem.confirm", r),
					confirmText: e.text("deleteitem.delete"),
					danger: !0
				})) return;
				let i = a(t, e.state.inventory.get());
				if (i.length < n) {
					await e.dialogs.alert({
						title: e.text("deleteitem.title"),
						message: o("refused")
					});
					return;
				}
				let s = await e.messages.request(_.delete, { furni: i.slice(-n) });
				if (!s.ok) {
					await e.dialogs.alert({
						title: e.text("deleteitem.title"),
						message: o(s.error)
					});
					return;
				}
				e.windows.close(v), e.notifications.bubble({ message: e.text("deleteitem.done", {
					count: s.deleted.toLocaleString(),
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
	e.windows.register(v, () => {
		let i = t.use(), o = e.state.inventory.use(), c = i ? a(i, o).length : 0;
		return /* @__PURE__ */ p(n, {
			title: e.text("deleteitem.title"),
			width: 300,
			children: i && /* @__PURE__ */ p(g, {
				owned: c,
				volt: e,
				furni: i,
				busy: r,
				remove: (e) => void s(i, e),
				cancel: () => e.windows.close(v)
			}, i.itemIds.join(","))
		});
	}), e.menus.add({
		id: "deleteitem.delete",
		menu: "inventory-furni",
		label: "deleteitem.action",
		isVisible: (e) => i.get() && e.itemIds.length > 0,
		onClick: (n) => {
			r.get() || (t.set(n), e.windows.open(v));
		}
	});
} });
//#endregion
export { y as default };
