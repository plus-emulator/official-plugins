import { type ReactNode, useEffect, useMemo, useRef, useState } from 'react';
import { Button, Checkbox, Dropdown, Input, LoadingSpinner, Slider, Tabs, type VoltPluginApi, Window } from 'volt-plugin-sdk';
import { messages, type OpenIn, type PopupMode, type RewardKind, type RewardLine, type ServerInfo, type SetupView, type TestAnswer } from './messages.gen';
import { FurniIcon, RewardArt } from './Reward';
import { currencyName, onlineCountUrl, readOnlineCount, returnUrl, rewardName, testChannel } from './vote';

type CopyTarget = 'address' | 'player' | 'online';

type Tab = 'connection' | 'behaviour' | 'rewards' | 'preview';

interface Form extends Omit<SetupView, 'apiKey' | 'secret'> {
    /** A new key or secret. Empty keeps the saved one. */
    apiKey: string;
    secret: string;
}

const EMPTY_REWARD: RewardLine = {
    day: 0,
    repeat: false,
    kind: 'Currency',
    currency: -1,
    amount: 100,
    furniId: 0,
    furniName: '',
    furniClientId: 0,
    wallFurni: false,
    badge: '',
    effectId: 0,
    effectSeconds: 3600
};

const COMMON_CURRENCIES = [-1, 0, 5];

interface FurniEntry {
    id: number;
    className: string;
    name: string;
    wall: boolean;
}

interface FurniData {
    roomitemtypes?: { furnitype?: { id: number; classname: string; name?: string }[] };
    wallitemtypes?: { furnitype?: { id: number; classname: string; name?: string }[] };
}

let furniList: Promise<FurniEntry[]> | null = null;

/** The furni data of the hotel, loaded once when the owner first searches. */
const loadFurni = (volt: VoltPluginApi) => {
    furniList ??= fetch(volt.state.config('furnidata.url', '').replace('%timestamp%', String(Date.now())))
        .then((response) => response.json() as Promise<FurniData>)
        .then((data) => [
            ...(data.roomitemtypes?.furnitype ?? []).map((item) => ({ id: item.id, className: item.classname, name: item.name || item.classname, wall: false })),
            ...(data.wallitemtypes?.furnitype ?? []).map((item) => ({ id: item.id, className: item.classname, name: item.name || item.classname, wall: true }))
        ])
        .catch(() => {
            furniList = null;

            return [];
        });

    return furniList;
};

const FurniSearch = ({ volt, onPick }: { volt: VoltPluginApi; onPick(entry: FurniEntry): void }) => {
    const [query, setQuery] = useState('');
    const [all, setAll] = useState<FurniEntry[] | null>(null);

    useEffect(() => {
        if (query.length >= 2 && all === null) void loadFurni(volt).then(setAll);
    }, [query, all, volt]);

    const found = useMemo(() => {
        const words = query.trim().toLowerCase();

        if (!all || words.length < 2) return [];

        return all.filter((item) => item.name.toLowerCase().includes(words) || item.className.toLowerCase().includes(words)).slice(0, 8);
    }, [all, query]);

    return (
        <div className="habboretros-search">
            <Input value={query} onChange={setQuery} placeholder={volt.text('habboretros.setup.furni_search')} maxLength={40} />
            {query.length >= 2 && all === null && <LoadingSpinner />}
            {found.length > 0 && (
                <div className="habboretros-search__list">
                    {found.map((item) => (
                        <button key={`${item.wall}-${item.id}`} type="button" className="habboretros-search__item" onClick={() => {
                                onPick(item);
                                setQuery('');
                            }}>
                            <span className="habboretros-search__art">
                                <FurniIcon volt={volt} typeId={item.id} wall={item.wall} room={32} />
                            </span>
                            <span className="habboretros-search__name">{item.name}</span>
                        </button>
                    ))}
                </div>
            )}
        </div>
    );
};

const number = (text: string, fallback: number) => {
    const value = Number.parseInt(text, 10);

    return Number.isFinite(value) ? value : fallback;
};

/**
 * A number that the owner types freely. The form always gets a value within the limits, and the field shows that value when the owner
 * leaves it. An empty field gives `empty`.
 */
const NumberInput = ({ value, min, max, empty, onChange }: { value: number; min: number; max: number; empty: number; onChange(value: number): void }) => {
    const [typed, setTyped] = useState<string | null>(null);
    const type = (text: string) => {
        setTyped(text);
        onChange(Math.min(max, Math.max(min, number(text, empty))));
    };

    return (
        <div className="habboretros-number" onBlur={() => setTyped(null)}>
            <Input type="number" value={typed ?? (value === 0 && empty === 0 ? '' : String(value))} onChange={type} />
        </div>
    );
};

/** The form that adds one reward. A bonus also has its day and whether it repeats. */
const RewardForm = ({ volt, bonus, onAdd }: { volt: VoltPluginApi; bonus: boolean; onAdd(reward: RewardLine): void }) => {
    const [reward, setReward] = useState<RewardLine>({ ...EMPTY_REWARD, day: bonus ? 7 : 0 });
    const change = (part: Partial<RewardLine>) => setReward((before) => ({ ...before, ...part }));
    const kinds: { value: RewardKind; label: string }[] = (['Currency', 'Furni', 'Badge', 'Effect'] as const).map((kind) => ({ value: kind, label: volt.text(`habboretros.kind.${kind.toLowerCase()}`) }));
    const currencies = [...COMMON_CURRENCIES, ...(COMMON_CURRENCIES.includes(reward.currency) ? [] : [reward.currency])].map((type) => ({ value: type, label: currencyName(volt, type) }));
    const ready =
        (reward.kind === 'Currency' && reward.amount > 0) ||
        (reward.kind === 'Furni' && reward.furniName !== '' && reward.amount >= 1 && reward.amount <= 100) ||
        (reward.kind === 'Badge' && reward.badge.trim() !== '') ||
        (reward.kind === 'Effect' && reward.effectId > 0 && reward.effectSeconds > 0);

    return (
        <div className="habboretros-form">
            <div className="habboretros-form__row">
                {bonus && (
                    <label className="habboretros-field habboretros-field--small">
                        <span>{volt.text('habboretros.setup.day')}</span>
                        <NumberInput value={reward.day} min={2} max={365} empty={7} onChange={(day) => change({ day })} />
                    </label>
                )}
                <label className="habboretros-field">
                    <span>{volt.text('habboretros.setup.kind')}</span>
                    <Dropdown options={kinds} value={reward.kind} onChange={(kind) => change({ kind, amount: kind === 'Currency' ? 100 : 1 })} />
                </label>
            </div>
            {reward.kind === 'Currency' && (
                <div className="habboretros-form__row">
                    <label className="habboretros-field">
                        <span>{volt.text('habboretros.setup.currency')}</span>
                        <Dropdown options={currencies} value={reward.currency} onChange={(currency) => change({ currency })} />
                    </label>
                    <label className="habboretros-field habboretros-field--small">
                        <span>{volt.text('habboretros.setup.type')}</span>
                        <NumberInput value={reward.currency} min={-1} max={2 ** 31 - 1} empty={-1} onChange={(currency) => change({ currency })} />
                    </label>
                    <label className="habboretros-field habboretros-field--small">
                        <span>{volt.text('habboretros.setup.amount')}</span>
                        <NumberInput value={reward.amount} min={1} max={1_000_000} empty={1} onChange={(amount) => change({ amount })} />
                    </label>
                </div>
            )}
            {reward.kind === 'Furni' && (
                <>
                    {reward.furniName !== '' && (
                        <div className="habboretros-form__picked">
                            <span className="habboretros-list__art">
                                <RewardArt volt={volt} reward={{ ...reward, amount: 1 }} room={32} />
                            </span>
                            {rewardName(volt, { ...reward, amount: 1 })}
                        </div>
                    )}
                    <div className="habboretros-form__row">
                        <FurniSearch volt={volt} onPick={(item) => change({ furniName: item.className, furniClientId: item.id, wallFurni: item.wall, furniId: 0 })} />
                        <label className="habboretros-field habboretros-field--small">
                            <span>{volt.text('habboretros.setup.amount')}</span>
                            <NumberInput value={reward.amount} min={1} max={100} empty={1} onChange={(amount) => change({ amount })} />
                        </label>
                    </div>
                </>
            )}
            {reward.kind === 'Badge' && (
                <Field label={volt.text('habboretros.setup.badge')} hint={volt.text('habboretros.setup.badge_hint')}>
                    <Input value={reward.badge} maxLength={35} onChange={(badge) => change({ badge: badge.toUpperCase().replace(/\s/g, '') })} />
                </Field>
            )}
            {reward.kind === 'Effect' && (
                <div className="habboretros-form__row">
                    <label className="habboretros-field">
                        <span>{volt.text('habboretros.setup.effect')}</span>
                        <NumberInput value={reward.effectId} min={0} max={99_999} empty={0} onChange={(effectId) => change({ effectId })} />
                    </label>
                    <label className="habboretros-field">
                        <span>{volt.text('habboretros.setup.minutes')}</span>
                        <NumberInput value={Math.round(reward.effectSeconds / 60)} min={1} max={365 * 24 * 60} empty={60} onChange={(minutes) => change({ effectSeconds: minutes * 60 })} />
                    </label>
                </div>
            )}
            <div className="habboretros-form__row habboretros-form__row--end">
                {bonus && <Checkbox checked={reward.repeat} onChange={(repeat) => change({ repeat })} label={volt.text('habboretros.setup.repeat')} />}
                <Button variant="secondary" disabled={!ready} onClick={() => onAdd(reward)}>
                    {volt.text('habboretros.setup.add')}
                </Button>
            </div>
        </div>
    );
};

const RewardList = ({ volt, rewards, onRemove }: { volt: VoltPluginApi; rewards: { reward: RewardLine; index: number }[]; onRemove(index: number): void }) =>
    rewards.length === 0 ? (
        <div className="habboretros-empty">{volt.text('habboretros.setup.no_rewards')}</div>
    ) : (
        <ul className="habboretros-list">
            {rewards.map(({ reward, index }) => (
                <li key={index} className="habboretros-list__item">
                    <span className="habboretros-list__art">
                        <RewardArt volt={volt} reward={reward} room={32} />
                    </span>
                    <span className="habboretros-list__name">
                        {rewardName(volt, reward)}
                        {reward.day > 0 && <small>{volt.text(reward.repeat ? 'habboretros.setup.every_day' : 'habboretros.setup.on_day', { day: reward.day })}</small>}
                    </span>
                    <button type="button" className="habboretros-list__remove" onClick={() => onRemove(index)} aria-label={volt.text('habboretros.setup.remove')}>
                        ×
                    </button>
                </li>
            ))}
        </ul>
    );

/** The hint under a saved key or secret. The masked value gets a font that has the dot. */
const SavedHint = ({ volt, value }: { volt: VoltPluginApi; value: string }) => {
    if (!value) return <>{volt.text('habboretros.setup.not_saved')}</>;

    const [before, after = ''] = volt.text('habboretros.setup.saved_as', { value: '\u0000' }).split('\u0000');

    return (
        <>
            {before}
            <code className="habboretros-mask">{value}</code>
            {after}
        </>
    );
};

const Field = ({ label, hint, children }: { label: string; hint?: ReactNode; children: ReactNode }) => (
    <label className="habboretros-field">
        <span>{label}</span>
        {children}
        {hint && <small>{hint}</small>}
    </label>
);

interface SetupWindowProps {
    volt: VoltPluginApi;
    onPreview(): void;
    onTestVote(data: unknown, reply: (message: { type: string }) => void): void;
}

export const SetupWindow = ({ volt, onPreview, onTestVote }: SetupWindowProps) => {
    const [tab, setTab] = useState<Tab>('connection');
    const [saved, setSaved] = useState<SetupView | null>(null);
    const [form, setForm] = useState<Form | null>(null);
    const [status, setStatus] = useState<{ tone: 'good' | 'bad' | 'busy'; text: string } | null>(null);
    const [test, setTest] = useState<TestAnswer | 'busy' | null>(null);
    const [copied, setCopied] = useState<CopyTarget | null>(null);
    const [online, setOnline] = useState<number | null | 'busy'>('busy');
    const address = returnUrl(volt);
    const player = String(volt.state.player.use()?.userId ?? '');
    const takeTestVote = useRef(onTestVote);

    takeTestVote.current = onTestVote;

    const take = (view: SetupView) => {
        setSaved(view);
        setForm({ ...view, apiKey: '', secret: '' });
    };

    useEffect(() => {
        volt.messages
            .request(messages.setup, {})
            .then((answer) => (answer.ok && answer.setup ? take(answer.setup) : setStatus({ tone: 'bad', text: volt.text(`habboretros.setup.error.${answer.error}`) })))
            .catch(() => setStatus({ tone: 'bad', text: volt.text('habboretros.setup.error.no_answer') }));
    }, [volt]);

    useEffect(() => void readOnlineCount().then(setOnline), []);

    useEffect(() => {
        const channel = testChannel();

        if (channel) channel.onmessage = ({ data }) => takeTestVote.current(data, (message) => channel.postMessage(message));

        return () => channel?.close();
    }, []);

    const tabs = (['connection', 'behaviour', 'rewards', 'preview'] as const).map((id) => ({ id, label: volt.text(`habboretros.setup.tab.${id}`) }));

    if (!form || !saved) {
        return (
            <Window title={volt.text('habboretros.setup.title')} width={460}>
                <div className="habboretros-setup">{status ? <div className="habboretros-status" data-tone={status.tone}>{status.text}</div> : <LoadingSpinner />}</div>
            </Window>
        );
    }

    const change = (part: Partial<Form>) => setForm({ ...form, ...part });
    const rewards = form.rewards.map((reward, index) => ({ reward, index }));
    const removeReward = (index: number) => change({ rewards: form.rewards.filter((_, at) => at !== index) });
    const addReward = (reward: RewardLine) => change({ rewards: [...form.rewards, reward].sort((a, b) => a.day - b.day) });

    const save = async () => {
        setStatus({ tone: 'busy', text: volt.text('habboretros.setup.saving') });

        try {
            const answer = await volt.messages.request(messages.save, form);

            if (answer.ok && answer.setup) {
                take(answer.setup);
                setStatus({ tone: 'good', text: volt.text('habboretros.setup.saved') });
            } else setStatus({ tone: 'bad', text: volt.text(`habboretros.setup.error.${answer.error}`) });
        } catch {
            setStatus({ tone: 'bad', text: volt.text('habboretros.setup.error.no_answer') });
        }
    };

    const testConnection = async () => {
        setTest('busy');

        try {
            setTest(await volt.messages.request(messages.test, { apiKey: form.apiKey, slug: form.slug }));
        } catch {
            setTest({ ok: false, error: 'no_answer', message: '', server: null });
        }
    };

    const copy = async (what: CopyTarget) => {
        await navigator.clipboard?.writeText({ address, player, online: onlineCountUrl() }[what]);
        setCopied(what);
    };

    const connected = (server: ServerInfo) => {
        const key = server.status === 'pending' ? 'test_review' : server.rank === 0 ? 'test_no_rank' : 'test_ok';

        return volt.text(`habboretros.setup.${key}`, { name: server.name, rank: server.rank, votes: server.votesToday, status: server.status });
    };

    const popupModes: { value: PopupMode; label: string }[] = (['Daily', 'EveryLogin', 'Never'] as const).map((mode) => ({ value: mode, label: volt.text(`habboretros.setup.popup.${mode.toLowerCase()}`) }));
    const openModes: { value: OpenIn; label: string }[] = (['Window', 'Tab'] as const).map((mode) => ({ value: mode, label: volt.text(`habboretros.setup.open.${mode.toLowerCase()}`) }));

    return (
        <Window title={volt.text('habboretros.setup.title')} width={460}>
            <div className="habboretros-setup">
                <Tabs tabs={tabs} active={tab} onChange={(id) => setTab(id as Tab)} />
                <div className="habboretros-setup__page">
                    {tab === 'connection' && (
                        <>
                            <Field label={volt.text('habboretros.setup.slug')} hint={volt.text('habboretros.setup.slug_hint')}>
                                <Input value={form.slug} maxLength={64} onChange={(slug) => change({ slug: slug.trim().toLowerCase() })} placeholder="my-hotel" />
                            </Field>
                            <Field label={volt.text('habboretros.setup.api_key')} hint={<SavedHint volt={volt} value={saved.apiKey} />}>
                                <Input value={form.apiKey} maxLength={190} onChange={(apiKey) => change({ apiKey: apiKey.trim() })} placeholder="hrk_..." />
                            </Field>
                            <Field label={volt.text('habboretros.setup.secret')} hint={<SavedHint volt={volt} value={saved.secret} />}>
                                <Input value={form.secret} maxLength={190} onChange={(secret) => change({ secret: secret.trim() })} placeholder="hrus_..." />
                            </Field>
                            <div className="habboretros-field">
                                <span>{volt.text('habboretros.setup.return_url')}</span>
                                <div className="habboretros-copy">
                                    <code>{address}</code>
                                    <Button variant="secondary" onClick={() => copy('address')}>{volt.text(copied === 'address' ? 'habboretros.setup.copied' : 'habboretros.setup.copy')}</Button>
                                </div>
                                <small>{volt.text('habboretros.setup.return_hint')}</small>
                            </div>
                            <div className="habboretros-test">
                                <Button variant="secondary" onClick={testConnection} disabled={test === 'busy'}>
                                    {volt.text('habboretros.setup.test')}
                                </Button>
                                {test === 'busy' && <LoadingSpinner />}
                                {test && test !== 'busy' && (
                                    <div className="habboretros-status" data-tone={test.ok ? 'good' : 'bad'}>
                                        {test.ok && test.server
                                            ? connected(test.server)
                                            : test.error === 'wrong_slug'
                                              ? volt.text('habboretros.setup.error.wrong_slug', { slug: test.message })
                                              : `${volt.text(`habboretros.setup.error.${test.error}`)} ${test.message}`.trim()}
                                    </div>
                                )}
                            </div>
                            <div className="habboretros-field">
                                <span>{volt.text('habboretros.setup.player_id')}</span>
                                <div className="habboretros-copy">
                                    <code>{player}</code>
                                    <Button variant="secondary" onClick={() => copy('player')}>{volt.text(copied === 'player' ? 'habboretros.setup.copied' : 'habboretros.setup.copy')}</Button>
                                </div>
                                <small>{volt.text('habboretros.setup.player_id_hint')}</small>
                            </div>
                            <div className="habboretros-field">
                                <span>{volt.text('habboretros.setup.online')}</span>
                                <div className="habboretros-copy">
                                    <code>{onlineCountUrl()}</code>
                                    <Button variant="secondary" onClick={() => copy('online')}>{volt.text(copied === 'online' ? 'habboretros.setup.copied' : 'habboretros.setup.copy')}</Button>
                                </div>
                                {online !== 'busy' && (
                                    <div className="habboretros-status" data-tone={online === null ? 'bad' : 'good'}>
                                        {online === null ? volt.text('habboretros.setup.online_missing') : volt.text('habboretros.setup.online_ok', { count: online })}
                                    </div>
                                )}
                                <small>{volt.text('habboretros.setup.online_hint')}</small>
                            </div>
                        </>
                    )}
                    {tab === 'behaviour' && (
                        <>
                            <Field label={volt.text('habboretros.setup.popup')}>
                                <Dropdown options={popupModes} value={form.popup} onChange={(popup) => change({ popup })} />
                            </Field>
                            <Field label={volt.text('habboretros.setup.delay', { seconds: form.popupDelaySeconds })}>
                                <Slider value={form.popupDelaySeconds} min={0} max={60} onChange={(popupDelaySeconds) => change({ popupDelaySeconds })} />
                            </Field>
                            <Field label={volt.text('habboretros.setup.open_in')} hint={volt.text('habboretros.setup.open_hint')}>
                                <Dropdown options={openModes} value={form.openIn} onChange={(openIn) => change({ openIn })} />
                            </Field>
                            <Field label={volt.text('habboretros.setup.grace', { hours: form.graceHours })} hint={volt.text('habboretros.setup.grace_hint')}>
                                <Slider value={form.graceHours} min={30} max={72} onChange={(graceHours) => change({ graceHours })} />
                            </Field>
                            <Checkbox checked={form.toolbar} onChange={(toolbar) => change({ toolbar })} label={volt.text('habboretros.setup.toolbar')} />
                            <Checkbox checked={form.bubbleAlert} onChange={(bubbleAlert) => change({ bubbleAlert })} label={volt.text('habboretros.setup.bubble')} />
                        </>
                    )}
                    {tab === 'rewards' && (
                        <>
                            <h4 className="habboretros-setup__heading">{volt.text('habboretros.setup.every_vote')}</h4>
                            <RewardList volt={volt} rewards={rewards.filter(({ reward }) => reward.day === 0)} onRemove={removeReward} />
                            <RewardForm volt={volt} bonus={false} onAdd={addReward} />
                            <h4 className="habboretros-setup__heading">{volt.text('habboretros.setup.bonuses')}</h4>
                            <RewardList volt={volt} rewards={rewards.filter(({ reward }) => reward.day > 0)} onRemove={removeReward} />
                            <RewardForm volt={volt} bonus onAdd={addReward} />
                        </>
                    )}
                    {tab === 'preview' && (
                        <div className="habboretros-preview">
                            <div>{volt.text('habboretros.setup.preview_text')}</div>
                            <Button variant="secondary" onClick={onPreview}>{volt.text('habboretros.setup.preview')}</Button>
                        </div>
                    )}
                </div>
                <div className="habboretros-setup__footer">
                    {status && (
                        <div className="habboretros-status" data-tone={status.tone}>
                            {status.text}
                        </div>
                    )}
                    <Button variant="primary" onClick={save} disabled={status?.tone === 'busy'}>
                        {volt.text('habboretros.setup.save')}
                    </Button>
                </div>
            </div>
        </Window>
    );
};
