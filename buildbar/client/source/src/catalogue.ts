import { CatalogPageMessageEvent, CatalogPagesListEvent, GetCatalogIndexComposer, GetCatalogPageComposer, GetCommunication, type NodeData } from 'volt-plugin-sdk/renderer';
import { SendMessageComposer } from 'volt-plugin-sdk/volt';

/** The name of the Builders Club catalogue on the wire. The bar never asks for another one, so it never sees a furni that costs credits. */
const BUILDERS_CLUB = 'BUILDERS_CLUB';
const ANSWER_MS = 15_000;

export interface Offer {
    readonly offerId: number;
    readonly typeId: number;
    readonly wall: boolean;
    readonly param: string;
}

export interface Page {
    readonly id: number;
    readonly name: string;
    readonly offerIds: readonly number[];
}

type EventClass<T> = new (callback: (event: T) => void) => T;

/** Sends a question and gives the first answer that `read` accepts. */
const ask = <T, R>(Event: EventClass<T>, send: () => void, read: (event: T) => R | null): Promise<R> =>
    new Promise((resolve, reject) => {
        const finish = (settle: () => void) => {
            clearTimeout(timer);
            GetCommunication().removeMessageEvent(listener as never);
            settle();
        };
        const listener = new Event((event) => {
            const answer = read(event);

            if (answer !== null) finish(() => resolve(answer));
        });
        const timer = setTimeout(() => finish(() => reject(new Error('The Builders Club catalogue did not answer.'))), ANSWER_MS);

        GetCommunication().registerMessageEvent(listener as never);
        send();
    });

const pagesOf = (node: NodeData): Page[] => [
    ...(node.visible && node.pageId >= 0 && node.offerIds.length ? [{ id: node.pageId, name: node.localization, offerIds: [...node.offerIds] }] : []),
    ...node.children.flatMap(pagesOf)
];

/** The Builders Club warehouse. It keeps each answer until the plugin stops. */
export const createCatalogue = () => {
    let index: Promise<Page[]> | null = null;
    const pages = new Map<number, Promise<Offer[]>>();

    const loadIndex = () => {
        index ??= ask(
            CatalogPagesListEvent as unknown as EventClass<CatalogPagesListEvent>,
            () => SendMessageComposer(new GetCatalogIndexComposer(BUILDERS_CLUB)),
            (event) => {
                const parser = event.getParser();

                return parser.catalogType === BUILDERS_CLUB ? pagesOf(parser.root) : null;
            }
        ).catch((error) => {
            index = null;
            throw error;
        });

        return index;
    };

    const loadPage = (id: number) => {
        let page = pages.get(id);

        if (!page) {
            page = ask(
                CatalogPageMessageEvent as unknown as EventClass<CatalogPageMessageEvent>,
                () => SendMessageComposer(new GetCatalogPageComposer(id, -1, BUILDERS_CLUB)),
                (event) => {
                    const parser = event.getParser();

                    if (parser.catalogType !== BUILDERS_CLUB || parser.pageId !== id) return null;

                    // A bundle has more products. The bar places one furni for each click, so it takes only single furni.
                    return parser.offers.flatMap(({ offerId, products }): Offer[] => {
                        const product = products.length === 1 ? products[0] : null;
                        const type = String(product?.productType).toLowerCase();

                        return product && (type === 's' || type === 'i') ? [{ offerId, typeId: product.furniClassId, wall: type === 'i', param: product.extraParam ?? '' }] : [];
                    });
                }
            );
            page.catch(() => pages.delete(id));
            pages.set(id, page);
        }

        return page;
    };

    return {
        loadIndex,
        loadPage,
        /** The Builders Club offer with this id and furni, or null when the furni does not come from the warehouse. */
        find: async (offerId: number, typeId: number): Promise<Offer | null> => {
            for (const page of await loadIndex()) {
                if (!page.offerIds.includes(offerId)) continue;

                const offer = (await loadPage(page.id)).find((one) => one.offerId === offerId && one.typeId === typeId);

                if (offer) return offer;
            }

            return null;
        }
    };
};

export type Catalogue = ReturnType<typeof createCatalogue>;
