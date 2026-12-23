//#region ../../../../Volt/packages/plugin-sdk/index.js
var e = (e) => e, t = (e) => globalThis.__voltSharedModules["volt-plugin-sdk"][e], n = /* @__PURE__ */ t("Window"), r = /* @__PURE__ */ t("Button"), i = /* @__PURE__ */ t("Input"), a = (e) => Object.freeze({
	kind: "toClient",
	name: e
}), o = (e) => Object.freeze({
	kind: "fromClient",
	name: e
}), s = (e) => Object.freeze({
	kind: "request",
	name: e
}), c = (e) => Object.freeze({ ...e }), l = globalThis.__voltSharedModules.react, u = (e, t) => e[t], d = /* @__PURE__ */ u(l, "useEffect"), f = /* @__PURE__ */ u(l, "useRef"), p = /* @__PURE__ */ u(l, "useState"), m = c({
	typing: a("friendcategories.typing"),
	type: o("friendcategories.type"),
	add: s("friendcategories.add"),
	list: s("friendcategories.list"),
	move: s("friendcategories.move"),
	remove: s("friendcategories.remove"),
	rename: s("friendcategories.rename")
}), h = globalThis.__voltSharedModules["react/jsx-runtime"], g = (e, t) => e[t], _ = /* @__PURE__ */ g(h, "jsx"), v = /* @__PURE__ */ g(h, "jsxs"), y = ({ volt: e, opened: t }) => {
	let n = t.use(), [a, o] = p(null), s = a?.answer ?? null, c = f(0), [l, u] = p(""), [h, g] = p(!1), [y, b] = p(""), [x, S] = p(null), C = n?.friendId ?? 0, w = (t) => {
		let n = `friendcategories.error.${t}`;
		return e.text(n) === n ? e.text("friendcategories.error.other") : e.text(n);
	}, T = async (n) => {
		let r = ++c.current, i = t.get()?.friendId ?? 0;
		g(!0);
		try {
			let e = await n(i);
			return r === c.current && (o({
				friendId: i,
				answer: e
			}), u(e.error ? w(e.error) : "")), e.error === "";
		} catch {
			return r === c.current && u(e.text("friendcategories.error.other")), !1;
		} finally {
			r === c.current && g(!1);
		}
	};
	d(() => {
		T((t) => e.messages.request(m.list, { friend: t }));
	}, [C, n?.run]);
	let E = async () => {
		await T((t) => e.messages.request(m.add, {
			name: y,
			friend: t
		})) && b("");
	}, D = async () => {
		x && await T((t) => e.messages.request(m.rename, {
			categoryId: x.id,
			name: x.name,
			friend: t
		})) && S(null);
	}, O = async (t, n) => {
		await e.dialogs.confirm({
			message: e.text("friendcategories.remove_confirm", { name: n }),
			danger: !0
		}) && await T((n) => e.messages.request(m.remove, {
			categoryId: t,
			friend: n
		}));
	}, k = (t) => T((n) => e.messages.request(m.move, {
		friend: n,
		categoryId: t
	})), A = s?.categories ?? [], j = s !== null && A.length >= s.mostCategories;
	return /* @__PURE__ */ v("div", {
		className: "friendcategories",
		children: [
			n && C > 0 && /* @__PURE__ */ v("fieldset", {
				className: "friendcategories-put",
				disabled: h,
				children: [/* @__PURE__ */ _("legend", { children: e.text("friendcategories.put", { name: n.friendName }) }), [{
					id: 0,
					name: e.text("friendcategories.none")
				}, ...A].map((e) => /* @__PURE__ */ v("label", {
					className: "friendcategories-choice",
					children: [/* @__PURE__ */ _("input", {
						type: "radio",
						name: "friendcategories-put",
						checked: a?.friendId === C && a.answer.friendCategoryId === e.id,
						onChange: () => void k(e.id)
					}), /* @__PURE__ */ _("span", { children: e.name })]
				}, e.id))]
			}),
			/* @__PURE__ */ v("div", {
				className: "friendcategories-heading",
				children: [/* @__PURE__ */ _("span", { children: e.text("friendcategories.list") }), s && /* @__PURE__ */ _("span", {
					className: "friendcategories-count",
					children: e.text("friendcategories.count", {
						count: A.length,
						most: s.mostCategories
					})
				})]
			}),
			/* @__PURE__ */ v("ul", {
				className: "friendcategories-list",
				children: [s && A.length === 0 && /* @__PURE__ */ _("li", {
					className: "friendcategories-empty",
					children: e.text("friendcategories.empty")
				}), A.map((t) => x?.id === t.id ? /* @__PURE__ */ v("li", {
					className: "friendcategories-row",
					children: [
						/* @__PURE__ */ _(i, {
							value: x.name,
							maxLength: s?.longestName,
							onChange: (e) => S({
								id: t.id,
								name: e
							})
						}),
						/* @__PURE__ */ _(r, {
							variant: "primary",
							disabled: h,
							onClick: () => void D(),
							children: e.text("friendcategories.save")
						}),
						/* @__PURE__ */ _(r, {
							disabled: h,
							onClick: () => S(null),
							children: e.text("friendcategories.cancel")
						})
					]
				}, t.id) : /* @__PURE__ */ v("li", {
					className: "friendcategories-row",
					children: [
						/* @__PURE__ */ _("span", {
							className: "friendcategories-name",
							children: t.name
						}),
						/* @__PURE__ */ _(r, {
							disabled: h,
							onClick: () => S({
								id: t.id,
								name: t.name
							}),
							children: e.text("friendcategories.rename")
						}),
						/* @__PURE__ */ _(r, {
							variant: "danger",
							disabled: h,
							onClick: () => void O(t.id, t.name),
							children: e.text("friendcategories.remove")
						})
					]
				}, t.id))]
			}),
			/* @__PURE__ */ v("div", {
				className: "friendcategories-add",
				children: [/* @__PURE__ */ _(i, {
					value: y,
					placeholder: e.text("friendcategories.new"),
					maxLength: s?.longestName,
					onChange: b
				}), /* @__PURE__ */ _(r, {
					variant: "primary",
					disabled: h || j || y.trim() === "",
					onClick: () => void E(),
					children: C > 0 ? e.text("friendcategories.add_for", { name: n?.friendName ?? "" }) : e.text("friendcategories.add")
				})]
			}),
			l && /* @__PURE__ */ _("div", {
				className: "friendcategories-error",
				role: "alert",
				children: l
			})
		]
	});
}, b = 4e3, x = (e, t) => {
	let n = null, r = () => {
		n && e(n.friendId, !1), n = null;
	};
	return { update(i, a) {
		if (n && n.friendId !== i && r(), !a) {
			r();
			return;
		}
		n && Date.now() - n.sentAt < b || (n = {
			friendId: i,
			sentAt: Date.now()
		}, e(i, !0), t(b * 2, () => {
			n?.friendId === i && Date.now() - n.sentAt >= b * 2 && r();
		}));
	} };
}, S = ({ volt: e, typers: t, friendId: n, text: r, send: i }) => {
	let a = t.use().get(n), o = f({
		friendId: n,
		text: r
	});
	return d(() => {
		let e = o.current;
		o.current = {
			friendId: n,
			text: r
		}, e.friendId === n && e.text !== r && i.update(n, r.trim().length > 0);
	}, [
		i,
		n,
		r
	]), d(() => () => i.update(n, !1), [i, n]), a ? /* @__PURE__ */ _("div", {
		className: "friendcategories-typing",
		role: "status",
		children: e.text("friendcategories.typing", { name: a.name })
	}) : null;
}, C = 8e3, w = e({ activate(e) {
	let t = e.store(null), r = e.store(/* @__PURE__ */ new Map());
	e.windows.register("friendcategories.window", () => /* @__PURE__ */ _(n, {
		title: e.text("friendcategories.title"),
		width: 300,
		children: /* @__PURE__ */ _(y, {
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
	}), e.messages.on(m.typing, ({ friend: t, name: n, typing: i }) => {
		let a = new Map(r.get());
		i ? a.set(t, {
			name: n,
			until: Date.now() + C
		}) : a.delete(t), r.set(a), i && e.timers.after(8050, () => {
			let e = r.get().get(t);
			if (e && e.until <= Date.now()) {
				let e = new Map(r.get());
				e.delete(t), r.set(e);
			}
		});
	});
	let i = x((t, n) => e.messages.send(m.type, {
		friend: t,
		typing: n
	}), (t, n) => e.timers.after(t, n));
	e.screen.add({
		id: "friendcategories.typing",
		place: "messenger",
		component: ({ friendId: t, text: n }) => /* @__PURE__ */ _(S, {
			volt: e,
			typers: r,
			friendId: t,
			text: n,
			send: i
		})
	});
} });
//#endregion
export { w as default };
