import { type CSSProperties, type KeyboardEvent, useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { PluginStore, RoomState, VoltPluginApi } from 'volt-plugin-sdk';
import { GetRoomEngine } from 'volt-plugin-sdk/renderer';
import { IsTouchLayout, useCatalogActions, useVoltLayout } from 'volt-plugin-sdk/volt';
import type { Catalogue, Offer } from './catalogue';
import { lookOf } from './look';
import type { SlotView } from './messages.gen';
import { Options } from './Options';
import { Picker } from './Picker';
import type { Height, Placing } from './placing';
import { usePlace } from './place';
import type { Profiles } from './profiles';

const SLOTS = [0, 1, 2, 3, 4, 5, 6, 7, 8];
/** The level of a group admin. Builders Club asks for it, or for the owner of the room. */
const GROUP_ADMIN = 3;
const HIGHEST = 40;
const LONG_PRESS_MS = 500;
const EDGE = 4;

/** BuilderFurniPlaceableStatus of Volt, with the text for each reason not to place. */
const REASONS: Readonly<Record<number, string>> = {
    2: 'buildbar.status.limit',
    3: 'buildbar.status.rights',
    4: 'buildbar.status.rights',
    5: 'buildbar.status.group',
    6: 'buildbar.status.visitors'
};

type Panel = { readonly kind: 'pick' | 'options'; readonly slot: number } | { readonly kind: 'profiles' };

export interface BarProps {
    volt: VoltPluginApi;
    profiles: Profiles;
    placing: Placing;
    height: PluginStore<Height>;
    catalogue: Catalogue;
}

/** The furni that Volt holds at the pointer, for example a furni that the player drags out of the warehouse. */
const dragged = () => {
    const data = GetRoomEngine().getSelectedRoomObjectData(GetRoomEngine().activeRoomId);

    return data?.operation === 'OBJECT_PLACE' ? data : null;
};

export const mayUse = (room: RoomState | null) => !!room && (room.isOwner || room.controllerLevel >= GROUP_ADMIN);

/** Only a player who may place Builders Club furni in this room sees the bar. */
export const Bar = (props: BarProps) => (mayUse(props.volt.state.room.use()) ? <OpenBar {...props} /> : null);

const OpenBar = ({ volt, profiles, placing, height, catalogue }: BarProps) => {
    const answer = profiles.bar.use();
    const held = placing.held.use();
    const lock = height.use();
    const profile = profiles.active(answer);
    const at = answer.profiles.findIndex((one) => one.id === answer.active);
    const root = useRef<HTMLDivElement>(null);
    const { place, grip } = usePlace(volt, root);
    const [small, setSmall] = useState(() => volt.storage.get('small', false));
    const [panel, setPanel] = useState<Panel | null>(null);
    const [name, setName] = useState<string | null>(null);
    const [over, setOver] = useState(-1);
    const [typed, setTyped] = useState<string | null>(null);
    // On a phone Volt puts its own Cancel, Rotate and Place buttons where the bar is.
    const isAway = IsTouchLayout(useVoltLayout()) && held !== null;
    const press = useRef(0);
    const wasLong = useRef(false);
    const { getBuilderFurniPlaceableStatus, resetPlacedOfferData } = useCatalogActions();

    const furniIn = (slot: number): SlotView | null => profile?.slots.find((one) => one.slot === slot) ?? null;
    const nameOf = (furni: SlotView) => lookOf(volt, furni).name;
    const iconOf = (furni: SlotView) => lookOf(volt, furni).icon;

    const mayPlace = useCallback(() => {
        // Volt looks at the player and the room here. The offer only has to be there.
        const reason = REASONS[getBuilderFurniPlaceableStatus({} as never)];

        if (reason) volt.notifications.bubble({ message: volt.text(reason) });

        return !reason;
    }, [volt, getBuilderFurniPlaceableStatus]);

    useEffect(() => {
        if (!profiles.bar.get().profiles.length) void profiles.open();
    }, [profiles]);

    useEffect(() => placing.setCheck(mayPlace), [placing, mayPlace]);

    // Another profile has other furni, so nothing of the old one stays open or at the pointer.
    useEffect(() => {
        setPanel(null);

        return placing.stop;
    }, [placing, answer.active]);

    const use = (slot: number) => {
        const furni = furniIn(slot);

        if (!furni) {
            placing.stop();
            setPanel((now) => (now?.kind === 'pick' && now.slot === slot ? null : { kind: 'pick', slot }));
            return;
        }

        setPanel(null);

        if (held?.slot === slot) placing.stop();
        else if (mayPlace()) placing.start(furni);
    };

    const save = (furni: SlotView) => {
        if (!profile) return;

        void profiles.put(profile.id, furni);
        if (held?.slot === furni.slot) placing.start(furni);
    };

    const attach = (slot: number, offer: Offer) => {
        save({ slot, offerId: offer.offerId, typeId: offer.typeId, wall: offer.wall, param: offer.param, direction: -1, state: 0 });
        setPanel(null);
    };

    const drop = async (slot: number) => {
        const furni = dragged();

        setOver(-1);

        if (!furni || placing.held.get()) return;

        // Volt holds a furni of any catalogue as its offer with a minus. The warehouse decides if it is a Builders Club furni.
        const { id, typeId } = furni;

        GetRoomEngine().cancelRoomObjectInsert();
        resetPlacedOfferData();

        const offer = id < 0 ? await catalogue.find(-id, typeId).catch(() => null) : null;

        if (offer) attach(slot, offer);
        else volt.notifications.bubble({ message: volt.text('buildbar.only.builders') });
    };

    const setHeight = (next: Height) => {
        const value = Math.round(Math.max(0, Math.min(HIGHEST, next.value)) * 100) / 100;

        height.set({ on: next.on, value });
        volt.storage.set('height', { on: next.on, value });
        placing.heightChanged();
    };

    const saveName = async (typedName: string) => {
        const next = typedName.trim();

        setName(null);
        if (profile && next && next !== profile.name && !(await profiles.rename(profile.id, next))) setName(next);
    };

    const keys = useRef<(event: globalThis.KeyboardEvent) => boolean>(() => false);

    keys.current = (event) => {
        if (event.key === 'Escape' && (panel || held)) {
            if (panel) setPanel(null);
            else placing.stop();

            return true;
        }

        if (!event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return false;

        const slot = /^Digit([1-9])$/.exec(event.code);

        if (slot) {
            if (!event.repeat) use(Number(slot[1]) - 1);

            return true;
        }

        if (event.code !== 'ArrowUp' && event.code !== 'ArrowDown') return false;

        profiles.step(event.code === 'ArrowUp' ? -1 : 1);

        return true;
    };

    useEffect(() => {
        const onKey = (event: globalThis.KeyboardEvent) => {
            if (!keys.current(event)) return;

            event.preventDefault();
            event.stopImmediatePropagation();
        };

        window.addEventListener('keydown', onKey, true);

        return () => window.removeEventListener('keydown', onKey, true);
    }, []);

    if (!profile) return null;

    const number = (event: KeyboardEvent<HTMLInputElement>) => {
        if (event.key === 'Enter') event.currentTarget.blur();
        if (event.key === 'ArrowUp' || event.key === 'ArrowDown') {
            event.preventDefault();
            setTyped(null);
            setHeight({ on: true, value: lock.value + (event.key === 'ArrowUp' ? 0.1 : -0.1) });
        }
    };

    const optionsOf = panel?.kind === 'options' ? furniIn(panel.slot) : null;

    return (
        <div
            ref={root}
            className="buildbar"
            role="toolbar"
            aria-label={volt.text('buildbar.title')}
            // A click on the bar leaves the focus in the chat field, so the player can go on typing there.
            onMouseDown={(event) => {
                if ((event.target as Element).closest('input, select, option')) return;

                event.preventDefault();
                if (root.current?.contains(document.activeElement)) (document.activeElement as HTMLElement).blur();
            }}
            // The room listens to all keys: Enter in a field of the bar would send the text as chat.
            onKeyDown={(event) => {
                if (event.target instanceof HTMLInputElement || event.target instanceof HTMLSelectElement || event.key === 'Enter' || event.key === ' ') event.stopPropagation();
            }}
            style={{ left: place?.x ?? 0, top: place?.y ?? 0, visibility: place && !isAway ? 'visible' : 'hidden' }}>
            {held && !panel && <div className="buildbar-hint">{volt.text('buildbar.stop', { name: nameOf(held) })}</div>}
            {panel && (panel.kind !== 'options' || optionsOf) && (
                <PanelBox
                    volt={volt}
                    bar={root.current}
                    slot={panel.kind === 'profiles' ? -1 : panel.slot}
                    kind={panel.kind}
                    title={volt.text(panel.kind === 'pick' ? 'buildbar.pick' : 'buildbar.profiles')}
                    name={optionsOf ? nameOf(optionsOf) : null}
                    onClose={() => setPanel(null)}>
                    {panel.kind === 'pick' && <Picker volt={volt} catalogue={catalogue} onPick={(offer) => attach(panel.slot, offer)} />}
                    {optionsOf && (
                        <Options
                            key={optionsOf.typeId}
                            volt={volt}
                            furni={optionsOf}
                            onChange={save}
                            onReplace={() => setPanel({ kind: 'pick', slot: optionsOf.slot })}
                            onRemove={() => {
                                if (held?.slot === optionsOf.slot) placing.stop();

                                setPanel(null);
                                void profiles.clear(profile.id, optionsOf.slot);
                            }}
                        />
                    )}
                    {panel.kind === 'profiles' &&
                        answer.profiles.map((one) => (
                            <div key={one.id} className="buildbar-row" data-active={one.id === answer.active || undefined}>
                                <button
                                    type="button"
                                    className="buildbar-choose"
                                    onClick={() => {
                                        setPanel(null);
                                        profiles.select(one.id);
                                    }}>
                                    <div className="buildbar-row-name">{one.name}</div>
                                    <div className="buildbar-icons">
                                        {one.slots.slice(0, 5).map((furni) => (
                                            <img key={furni.slot} src={iconOf(furni)} alt="" draggable={false} />
                                        ))}
                                    </div>
                                </button>
                                {answer.profiles.length > 1 && (
                                    <button
                                        type="button"
                                        className="buildbar-mini"
                                        title={volt.text('buildbar.delete', { name: one.name })}
                                        aria-label={volt.text('buildbar.delete', { name: one.name })}
                                        onClick={() => void profiles.remove(one)}>
                                        <i className="buildbar-cross" />
                                    </button>
                                )}
                            </div>
                        ))}
                </PanelBox>
            )}
            <div className="buildbar-tab">
                {name === null ? (
                    <button
                        type="button"
                        className="buildbar-name"
                        title={volt.text('buildbar.profiles')}
                        aria-expanded={panel?.kind === 'profiles'}
                        onClick={() => setPanel(panel?.kind === 'profiles' ? null : { kind: 'profiles' })}>
                        {profile.name}
                    </button>
                ) : (
                    <input
                        className="buildbar-field buildbar-rename"
                        autoFocus
                        value={name}
                        maxLength={answer.longestName}
                        aria-label={volt.text('buildbar.rename')}
                        onFocus={(event) => event.target.select()}
                        onChange={(event) => setName(event.target.value)}
                        onBlur={(event) => void saveName(event.target.value)}
                        onKeyDown={(event) => {
                            if (event.key === 'Enter') event.currentTarget.blur();
                            if (event.key === 'Escape') {
                                event.currentTarget.value = profile.name;
                                event.currentTarget.blur();
                            }
                        }}
                    />
                )}
                <button type="button" className="buildbar-mini" title={volt.text('buildbar.rename')} aria-label={volt.text('buildbar.rename')} onClick={() => setName(profile.name)}>
                    <i className="buildbar-pencil" />
                </button>
                {answer.profiles.length > 1 && (
                    <>
                        <button type="button" className="buildbar-mini" title={volt.text('buildbar.previous')} aria-label={volt.text('buildbar.previous')} onClick={() => profiles.step(-1)}>
                            <i className="buildbar-arrow is-left" />
                        </button>
                        <div className="buildbar-count">{`${at + 1}/${answer.profiles.length}`}</div>
                        <button type="button" className="buildbar-mini" title={volt.text('buildbar.following')} aria-label={volt.text('buildbar.following')} onClick={() => profiles.step(1)}>
                            <i className="buildbar-arrow is-right" />
                        </button>
                    </>
                )}
                {answer.profiles.length < answer.mostProfiles && (
                    <button
                        type="button"
                        className="buildbar-mini"
                        title={volt.text('buildbar.add')}
                        aria-label={volt.text('buildbar.add')}
                        onClick={async () => {
                            if (await profiles.add()) setName(profiles.active()?.name ?? null);
                        }}>
                        <i className="buildbar-plus" />
                    </button>
                )}
            </div>
            <div className="buildbar-body">
                <div className="buildbar-grip" title={volt.text('buildbar.move')} {...grip} />
                <button
                    type="button"
                    className="buildbar-mini"
                    title={volt.text(small ? 'buildbar.expand' : 'buildbar.minimise')}
                    aria-label={volt.text(small ? 'buildbar.expand' : 'buildbar.minimise')}
                    aria-expanded={!small}
                    onClick={() => {
                        setPanel(null);
                        setSmall(!small);
                        volt.storage.set('small', !small);
                    }}>
                    <i className={small ? 'buildbar-plus' : 'buildbar-minus'} />
                </button>
                {!small && (
                    <>
                        <div className="buildbar-slots">
                            {SLOTS.map((slot) => {
                                const furni = furniIn(slot);
                                const label = furni ? volt.text('buildbar.slot', { name: nameOf(furni), number: slot + 1 }) : volt.text('buildbar.empty');

                                return (
                                    <button
                                        key={slot}
                                        type="button"
                                        className="buildbar-slot"
                                        title={label}
                                        aria-label={`${slot + 1}: ${label}`}
                                        aria-pressed={held?.slot === slot}
                                        data-over={over === slot || undefined}
                                        data-open={(panel && panel.kind !== 'profiles' && panel.slot === slot) || undefined}
                                        onClick={() => {
                                            if (!wasLong.current) use(slot);
                                        }}
                                        onContextMenu={(event) => {
                                            event.preventDefault();
                                            if (furni) setPanel({ kind: 'options', slot });
                                        }}
                                        onPointerDown={(event) => {
                                            wasLong.current = false;
                                            window.clearTimeout(press.current);

                                            if (furni && event.pointerType === 'touch') {
                                                press.current = window.setTimeout(() => {
                                                    wasLong.current = true;
                                                    setPanel({ kind: 'options', slot });
                                                }, LONG_PRESS_MS);
                                            }
                                        }}
                                        onPointerEnter={() => {
                                            if (dragged() && !placing.held.get()) setOver(slot);
                                        }}
                                        onPointerLeave={() => {
                                            window.clearTimeout(press.current);
                                            setOver(-1);
                                        }}
                                        onPointerUp={() => {
                                            window.clearTimeout(press.current);
                                            void drop(slot);
                                        }}>
                                        {furni ? <img src={iconOf(furni)} alt="" draggable={false} /> : <i className="buildbar-plus" />}
                                        <div className="buildbar-number">{slot + 1}</div>
                                        {furni && <div className="buildbar-club" />}
                                    </button>
                                );
                            })}
                        </div>
                        <div className="buildbar-height">
                            <button
                                type="button"
                                className="buildbar-lock"
                                aria-pressed={lock.on}
                                title={volt.text('buildbar.height')}
                                aria-label={volt.text('buildbar.height')}
                                onClick={() => setHeight({ ...lock, on: !lock.on })}>
                                Z
                            </button>
                            {lock.on && (
                                <>
                                    <input
                                        className="buildbar-field"
                                        inputMode="decimal"
                                        aria-label={volt.text('buildbar.height')}
                                        value={typed ?? lock.value.toFixed(2)}
                                        onFocus={(event) => event.target.select()}
                                        onChange={(event) => setTyped(event.target.value)}
                                        onKeyDown={number}
                                        onBlur={() => {
                                            const value = Number.parseFloat((typed ?? '').replace(',', '.'));

                                            if (Number.isFinite(value)) setHeight({ on: true, value });

                                            setTyped(null);
                                        }}
                                    />
                                    <div className="buildbar-steps">
                                        <button type="button" aria-label={volt.text('buildbar.higher')} onClick={() => setHeight({ on: true, value: lock.value + 0.1 })}>
                                            <i className="buildbar-arrow is-up" />
                                        </button>
                                        <button type="button" aria-label={volt.text('buildbar.lower')} onClick={() => setHeight({ on: true, value: lock.value - 0.1 })}>
                                            <i className="buildbar-arrow is-down" />
                                        </button>
                                    </div>
                                </>
                            )}
                        </div>
                    </>
                )}
            </div>
        </div>
    );
};

interface PanelBoxProps {
    volt: VoltPluginApi;
    bar: HTMLDivElement | null;
    slot: number;
    kind: string;
    title: string;
    name: string | null;
    onClose(): void;
    children: React.ReactNode;
}

/** A panel at its slot, above the bar, or below it when the bar is high on the screen. It never leaves the screen. */
const PanelBox = ({ volt, bar, slot, kind, title, name, onClose, children }: PanelBoxProps) => {
    const box = useRef<HTMLDivElement>(null);
    const [style, setStyle] = useState<CSSProperties>({ visibility: 'hidden' });

    useLayoutEffect(() => {
        if (!bar || !box.current) return;

        const around = bar.getBoundingClientRect();
        const target = bar.querySelectorAll('.buildbar-slots > *')[slot]?.getBoundingClientRect() ?? around;
        const { offsetWidth: width, offsetHeight: height } = box.current;
        const centre = slot < 0 ? around.left : target.left + target.width / 2 - width / 2;
        const left = Math.max(EDGE, Math.min(centre, window.innerWidth - width - EDGE)) - around.left;
        const isAbove = around.top - height - EDGE > 0 || around.top > window.innerHeight - around.bottom;
        const next: CSSProperties = isAbove ? { left, bottom: '100%', marginBottom: EDGE } : { left, top: '100%', marginTop: EDGE };

        setStyle((now) => (now.left === next.left && now.bottom === next.bottom && now.visibility === undefined ? now : next));
    });

    return (
        <div ref={box} className={`buildbar-panel is-${kind}`} role="dialog" aria-label={name ?? title} style={style}>
            <div className="buildbar-head">
                <div className="buildbar-title">{name ?? title}</div>
                <button type="button" className="buildbar-mini" title={volt.text('buildbar.close')} aria-label={volt.text('buildbar.close')} onClick={onClose}>
                    <i className="buildbar-cross" />
                </button>
            </div>
            {children}
        </div>
    );
};
