import { useEffect, useMemo, useRef, useState } from 'react';
import type { VoltPluginApi } from 'volt-plugin-sdk';
import type { Catalogue, Offer, Page } from './catalogue';
import { lookOf } from './look';

/** A page of the warehouse can have thousands of furni. The list draws more of them when the player scrolls. */
const STEP = 120;
const PAGES_AT_ONCE = 4;

interface PickerProps {
    volt: VoltPluginApi;
    catalogue: Catalogue;
    onPick(offer: Offer): void;
}

const unique = (offers: readonly Offer[]) => [...new Map(offers.map((offer) => [offer.offerId, offer])).values()];

/** Shows the furni of the Builders Club warehouse, and nothing else. */
export const Picker = ({ volt, catalogue, onPick }: PickerProps) => {
    const [pages, setPages] = useState<readonly Page[]>([]);
    const [pageId, setPageId] = useState(-1);
    const [query, setQuery] = useState('');
    const [found, setFound] = useState<ReadonlyMap<number, readonly Offer[]>>(new Map());
    const [failed, setFailed] = useState(false);
    const [busy, setBusy] = useState(true);
    const [count, setCount] = useState(STEP);
    const list = useRef<HTMLDivElement>(null);
    const words = query.trim().toLowerCase();
    const searching = words.length > 1;

    useEffect(() => {
        let live = true;

        catalogue.loadIndex().then(
            (index) => {
                if (!live) return;

                setPages(index);
                setPageId(index[0]?.id ?? -1);
                if (!index.length) setBusy(false);
            },
            () => {
                if (live) setFailed(true);
            }
        );

        return () => {
            live = false;
        };
    }, [catalogue]);

    // A search looks through every page. The furni show page by page as the answers come.
    useEffect(() => {
        if (pageId < 0) return;

        let live = true;
        const open = searching ? pages.map((page) => page.id) : [pageId];
        const work = async () => {
            for (let id = open.shift(); live && id !== undefined; id = open.shift()) {
                const page = id;
                const offers = await catalogue.loadPage(page).catch(() => null);

                if (live && offers) setFound((before) => (before.get(page) === offers ? before : new Map(before).set(page, offers)));
            }
        };

        setBusy(true);
        void Promise.all(Array.from({ length: PAGES_AT_ONCE }, work)).then(() => {
            if (live) setBusy(false);
        });

        return () => {
            live = false;
        };
    }, [catalogue, pages, pageId, searching]);

    useEffect(() => {
        setCount(STEP);
        list.current?.scrollTo(0, 0);
    }, [pageId, words]);

    const offers = useMemo(() => {
        if (!searching) return unique(found.get(pageId) ?? []);

        return unique([...found.values()].flat()).filter((offer) => {
            const { name, className } = lookOf(volt, offer);

            return `${name} ${className}`.toLowerCase().includes(words);
        });
    }, [volt, found, pageId, searching, words]);

    if (failed) return <div className="buildbar-note">{volt.text('buildbar.unavailable')}</div>;

    return (
        <>
            <div className="buildbar-find">
                <input
                    className="buildbar-field"
                    type="search"
                    autoFocus
                    value={query}
                    placeholder={volt.text('buildbar.search')}
                    aria-label={volt.text('buildbar.search')}
                    onChange={(event) => setQuery(event.target.value)}
                />
                <div className="buildbar-select">
                    <select
                        className="buildbar-field"
                        value={pageId}
                        disabled={searching}
                        aria-label={volt.text('buildbar.pick')}
                        onChange={(event) => setPageId(Number(event.target.value))}>
                        {pages.map((page) => (
                            <option key={page.id} value={page.id}>
                                {page.name}
                            </option>
                        ))}
                    </select>
                    <i className="buildbar-arrow is-down" />
                </div>
            </div>
            <div
                ref={list}
                className="buildbar-list"
                onScroll={({ currentTarget: box }) => {
                    if (box.scrollTop + box.clientHeight > box.scrollHeight - 80 && count < offers.length) setCount(count + STEP);
                }}>
                {offers.slice(0, count).map((offer) => {
                    const { name, icon } = lookOf(volt, offer);

                    return (
                        <button key={offer.offerId} type="button" className="buildbar-slot" title={name} aria-label={name} onClick={() => onPick(offer)}>
                            <img src={icon} alt="" loading="lazy" draggable={false} />
                        </button>
                    );
                })}
                {!offers.length && <div className="buildbar-note">{volt.text(busy ? 'buildbar.loading' : 'buildbar.none')}</div>}
            </div>
        </>
    );
};
