import type { BucketRow, FishView, Price, Rarity } from './messages.gen';

export const RARITIES: readonly Rarity[] = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary'];

export const rarityRank = (rarity: Rarity) => RARITIES.indexOf(rarity);

/** The weight as players read it: grams below one kilo, else kilos with two decimals. */
export const weightText = (grams: number) => (grams < 1000 ? `${grams} g` : `${(grams / 1000).toFixed(2)} kg`);

export interface FishColors {
    body: string;
    fin: string;
    belly: string;
}

const HEX = /^#[0-9a-f]{3}([0-9a-f]{3})?$/i;

/** The three colours of the owner's table. A broken colour falls back to a grey fish, so a typo never breaks the picture. */
export const colorsOf = (fish: Pick<FishView, 'colors'>): FishColors => {
    const [body, fin, belly] = fish.colors.split(',').map((color) => color.trim());

    return {
        body: HEX.test(body ?? '') ? body : '#8a96a3',
        fin: HEX.test(fin ?? '') ? fin : '#5d6874',
        belly: HEX.test(belly ?? '') ? belly : '#dfe5ea'
    };
};

export interface BucketEntry {
    fish: FishView;
    row: BucketRow | null;
}

/** The fish of the player first, the rarest on top; then the fish the player has never caught, as shadows. */
export const bucketEntries = (fish: readonly FishView[], rows: readonly BucketRow[]): BucketEntry[] => {
    const byFish = new Map(rows.map((row) => [row.fishId, row]));

    return fish
        .map((one) => ({ fish: one, row: byFish.get(one.id) ?? null }))
        .filter((entry) => entry.row !== null || entry.fish.catchable)
        .sort((a, b) => {
            const caughtA = (a.row?.caught ?? 0) > 0 ? 1 : 0;
            const caughtB = (b.row?.caught ?? 0) > 0 ? 1 : 0;

            return caughtB - caughtA || rarityRank(b.fish.rarity) - rarityRank(a.fish.rarity) || a.fish.name.localeCompare(b.fish.name);
        });
};

/** What the fish in the bucket are worth together, one line per currency. */
export const worth = (entries: readonly BucketEntry[]): Price[] => {
    const total = new Map<number, number>();

    for (const { fish, row } of entries) {
        if (!row || row.count === 0 || fish.price.amount <= 0) continue;

        total.set(fish.price.currency, (total.get(fish.price.currency) ?? 0) + row.count * fish.price.amount);
    }

    return [...total].sort(([a], [b]) => a - b).map(([currency, amount]) => ({ currency, amount }));
};

/** A small random number source that gives the same numbers for the same seed, so a fight follows the server's seed. */
export const seeded = (seed: number) => {
    let state = seed >>> 0 || 1;

    return () => {
        state = (state + 0x6d2b79f5) >>> 0;
        let value = state;
        value = Math.imul(value ^ (value >>> 15), value | 1);
        value ^= value + Math.imul(value ^ (value >>> 7), value | 61);

        return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
    };
};
