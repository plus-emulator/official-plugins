// node_modules/volt-plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Input"), a = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), o = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = globalThis.__voltSharedModules.react, u = (e, t) => e[t], d = /* @__PURE__ */ u(l, "useEffect"), f = /* @__PURE__ */ u(l, "useState"), p = c({
	typing: a("friendcategories.typing"),
	type: o("friendcategories.type"),
	add: s("friendcategories.add"),
	list: s("friendcategories.list"),
	move: s("friendcategories.move"),
	remove: s("friendcategories.remove"),
	rename: s("friendcategories.rename")
}), m = globalThis.__voltSharedModules["react/jsx-runtime"], h = (e, t) => e[t], g = /* @__PURE__ */ h(m, "jsx"), _ = /* @__PURE__ */ h(m, "jsxs"), v = ({ volt: e, opened: t }) => {
	let n = t.use(), [a, o] = f(null), [s, c] = f(""), [l, u] = f(!1), [m, h] = f(""), [v, y] = f(null), b = n?.friendId ?? 0, x = (t) => {
		let n = `friendcategories.error.${t}`;
		return e.text(n) === n ? e.text("friendcategories.error.other") : e.text(n);
	}, S = async (t) => {
		u(!0);
		try {
			let e = await t();
			return o(e), c(e.error ? x(e.error) : ""), e.error === "";
		} catch {
			return c(e.text("friendcategories.error.other")), !1;
		} finally {
			u(!1);
		}
	};
	d(() => {
		S(() => e.messages.request(p.list, { friend: b }));
	}, [b, n?.run]);
	let C = async () => {
		await S(() => e.messages.request(p.add, {
			name: m,
			friend: b
		})) && h("");
	}, w = async () => {
		v && await S(() => e.messages.request(p.rename, {
			categoryId: v.id,
			name: v.name,
			friend: b
		})) && y(null);
	}, T = async (t, n) => {
		await e.dialogs.confirm({
			message: e.text("friendcategories.remove_confirm", { name: n }),
			danger: !0
		}) && await S(() => e.messages.request(p.remove, {
			categoryId: t,
			friend: b
		}));
	}, E = (t) => S(() => e.messages.request(p.move, {
		friend: b,
		categoryId: t
	})), D = a?.categories ?? [], O = a !== null && D.length >= a.mostCategories;
	return /* @__PURE__ */ _("div", {
		className: "friendcategories",
		children: [
			n && b > 0 && /* @__PURE__ */ _("fieldset", {
				className: "friendcategories-put",
				disabled: l,
				children: [/* @__PURE__ */ g("legend", { children: e.text("friendcategories.put", { name: n.friendName }) }), [{
					id: 0,
					name: e.text("friendcategories.none")
				}, ...D].map((e) => /* @__PURE__ */ _("label", {
					className: "friendcategories-choice",
					children: [/* @__PURE__ */ g("input", {
						type: "radio",
						name: "friendcategories-put",
						checked: a?.friendCategoryId === e.id,
						onChange: () => void E(e.id)
					}), /* @__PURE__ */ g("span", { children: e.name })]
				}, e.id))]
			}),
			/* @__PURE__ */ _("div", {
				className: "friendcategories-heading",
				children: [/* @__PURE__ */ g("span", { children: e.text("friendcategories.list") }), a && /* @__PURE__ */ g("span", {
					className: "friendcategories-count",
					children: e.text("friendcategories.count", {
						count: D.length,
						most: a.mostCategories
					})
				})]
			}),
			/* @__PURE__ */ _("ul", {
				className: "friendcategories-list",
				children: [D.length === 0 && /* @__PURE__ */ g("li", {
					className: "friendcategories-empty",
					children: e.text("friendcategories.empty")
				}), D.map((t) => v?.id === t.id ? /* @__PURE__ */ _("li", {
					className: "friendcategories-row",
					children: [
						/* @__PURE__ */ g(i, {
							value: v.name,
							maxLength: a?.longestName,
							onChange: (e) => y({
								id: t.id,
								name: e
							})
						}),
						/* @__PURE__ */ g(r, {
							variant: "primary",
							disabled: l,
							onClick: () => void w(),
							children: e.text("friendcategories.save")
						}),
						/* @__PURE__ */ g(r, {
							disabled: l,
							onClick: () => y(null),
							children: e.text("friendcategories.cancel")
						})
					]
				}, t.id) : /* @__PURE__ */ _("li", {
					className: "friendcategories-row",
					children: [
						/* @__PURE__ */ g("span", {
							className: "friendcategories-name",
							children: t.name
						}),
						/* @__PURE__ */ g(r, {
							disabled: l,
							onClick: () => y({
								id: t.id,
								name: t.name
							}),
							children: e.text("friendcategories.rename")
						}),
						/* @__PURE__ */ g(r, {
							variant: "danger",
							disabled: l,
							onClick: () => void T(t.id, t.name),
							children: e.text("friendcategories.remove")
						})
					]
				}, t.id))]
			}),
			/* @__PURE__ */ _("div", {
				className: "friendcategories-add",
				children: [/* @__PURE__ */ g(i, {
					value: m,
					placeholder: e.text("friendcategories.new"),
					maxLength: a?.longestName,
					onChange: h
				}), /* @__PURE__ */ g(r, {
					variant: "primary",
					disabled: l || O || m.trim() === "",
					onClick: () => void C(),
					children: b > 0 ? e.text("friendcategories.add_for", { name: n?.friendName ?? "" }) : e.text("friendcategories.add")
				})]
			}),
			s && /* @__PURE__ */ g("div", {
				className: "friendcategories-error",
				role: "alert",
				children: s
			})
		]
	});
}, y = 4e3, b = (e, t) => {
	let n = null, r = () => {
		n && e(n.friendId, !1), n = null;
	};
	return { update(i, a) {
		n && n.friendId !== i && r(), a ? n && Date.now() - n.sentAt < y || (n = {
			friendId: i,
			sentAt: Date.now()
		}, e(i, !0), t(y * 2, () => {
			n?.friendId === i && Date.now() - n.sentAt >= y * 2 && r();
		})) : r();
	} };
}, x = ({ volt: e, typers: t, friendId: n, text: r, send: i }) => {
	let a = t.use().get(n);
	return d(() => {
		i.update(n, r.trim().length > 0);
	}, [
		i,
		n,
		r
	]), d(() => () => i.update(n, !1), [i, n]), a ? /* @__PURE__ */ g("div", {
		className: "friendcategories-typing",
		role: "status",
		children: e.text("friendcategories.typing", { name: a.name })
	}) : null;
}, S = 8e3, C = e({ activate(e) {
	let t = e.store(null), r = e.store(/* @__PURE__ */ new Map());
	e.windows.register("friendcategories.window", () => /* @__PURE__ */ g(n, {
		title: e.text("friendcategories.title"),
		width: 300,
		children: /* @__PURE__ */ g(v, {
			volt: e,
			opened: t
		})
	})), e.menus.add({
		id: "friendcategories.menu",
		menu: "friend",
		label: "friendcategories.menu",
		onClick: (n) => {
			t.set({
				friendId: n.userId,
				friendName: n.name,
				run: (t.get()?.run ?? 0) + 1
			}), e.windows.open("friendcategories.window");
		}
	}), e.messages.on(p.typing, ({ friend: t, name: n, typing: i }) => {
		let a = new Map(r.get());
		i ? a.set(t, {
			name: n,
			until: Date.now() + S
		}) : a.delete(t), r.set(a), i && e.timers.after(8050, () => {
			let e = r.get().get(t);
			if (e && e.until <= Date.now()) {
				let e = new Map(r.get());
				e.delete(t), r.set(e);
			}
		});
	});
	let i = b((t, n) => e.messages.send(p.type, {
		friend: t,
		typing: n
	}), (t, n) => e.timers.after(t, n));
	e.screen.add({
		id: "friendcategories.typing",
		place: "messenger",
		component: ({ friendId: t, text: n }) => /* @__PURE__ */ g(x, {
			volt: e,
			typers: r,
			friendId: t,
			text: n,
			send: i
		})
	});
} });
export { C as default };
