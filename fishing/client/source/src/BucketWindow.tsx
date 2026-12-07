import { Button, CurrencyIcon } from 'volt-plugin-sdk';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { type BucketEntry, bucketEntries, weightText, worth } from './fish';
import { FishArt } from './FishArt';
import type { BucketRow, FishView, Price } from './messages.gen';

interface BucketProps {
    volt: VoltPluginApi;
    fish: PluginStore<readonly FishView[]>;
    rows: PluginStore<readonly BucketRow[]>;
    busy: PluginStore<number | null>;
    sell(fishId: number): void;
}

const PriceLine = ({ prices }: { prices: readonly Price[] }) => (
    <div className="fishing-prices">
        {prices.map((price) => (
            <div key={price.currency} className="fishing-price">
                <CurrencyIcon type={price.currency} />
                <div>{price.amount.toLocaleString()}</div>
            </div>
        ))}
    </div>
);

const Card = ({ volt, entry, busy, sell }: { volt: VoltPluginApi; entry: BucketEntry; busy: boolean; sell(fishId: number): void }) => {
    const { fish, row } = entry;
    const known = (row?.caught ?? 0) > 0;
    const count = row?.count ?? 0;

    if (!known) {
        return (
            <div className="fishing-card" data-unknown="true" data-rarity={fish.rarity}>
                <div className="fishing-card__art">
                    <FishArt fish={fish} scale={3} box={60} shadow="#5d636c" />
                </div>
                <div className="fishing-card__name">{volt.text('fishing.bucket.unknown')}</div>
                <div className="fishing-card__line">{volt.text(`fishing.rarity.${fish.rarity.toLowerCase()}`)}</div>
            </div>
        );
    }

    return (
        <div className="fishing-card" data-rarity={fish.rarity} data-empty={count === 0 || undefined}>
            <div className="fishing-card__art">
                <FishArt fish={fish} scale={3} box={60} />
                <div className="fishing-card__count">×{count.toLocaleString()}</div>
            </div>
            <div className="fishing-card__name" title={fish.name}>
                {fish.name}
            </div>
            <div className="fishing-card__line">{volt.text('fishing.bucket.best', { weight: weightText(row!.bestGrams) })}</div>
            <div className="fishing-card__foot">
                {fish.price.amount > 0 ? (
                    <>
                        <div className="fishing-price" title={volt.text('fishing.bucket.each')}>
                            <CurrencyIcon type={fish.price.currency} />
                            <div>{fish.price.amount.toLocaleString()}</div>
                        </div>
                        <Button variant="secondary" disabled={busy || count === 0} onClick={() => sell(fish.id)}>
                            {volt.text('fishing.bucket.sell')}
                        </Button>
                    </>
                ) : (
                    <div className="fishing-card__line">{volt.text('fishing.bucket.no_price')}</div>
                )}
            </div>
        </div>
    );
};

/** The fish of the player: how many of each kind, the heaviest, and what each one sells for. */
export const BucketContent = ({ volt, fish, rows, busy, sell }: BucketProps) => {
    const entries = bucketEntries(fish.use(), rows.use());
    const selling = busy.use();
    const known = entries.filter((entry) => (entry.row?.caught ?? 0) > 0).length;
    const species = entries.filter((entry) => entry.fish.catchable || (entry.row?.caught ?? 0) > 0).length;
    const total = entries.reduce((sum, entry) => sum + (entry.row?.count ?? 0), 0);
    const value = worth(entries);

    return (
        <div className="fishing-bucket">
            <div className="fishing-bucket__head">
                <div className="fishing-stat">
                    <div className="fishing-stat__value">
                        {known}/{species}
                    </div>
                    <div className="fishing-stat__label">{volt.text('fishing.bucket.species')}</div>
                </div>
                <div className="fishing-stat">
                    <div className="fishing-stat__value">{total.toLocaleString()}</div>
                    <div className="fishing-stat__label">{volt.text('fishing.bucket.fish')}</div>
                </div>
                <div className="fishing-stat fishing-stat--worth">
                    {value.length ? <PriceLine prices={value} /> : <div className="fishing-stat__value">-</div>}
                    <div className="fishing-stat__label">{volt.text('fishing.bucket.worth')}</div>
                </div>
                <Button variant="primary" disabled={selling !== null || value.length === 0} onClick={() => sell(0)}>
                    {volt.text('fishing.bucket.sell_all')}
                </Button>
            </div>
            {entries.length === 0 ? (
                <div className="fishing-bucket__empty">{volt.text('fishing.bucket.empty')}</div>
            ) : (
                <div className="fishing-bucket__grid">
                    {entries.map((entry) => (
                        <Card key={entry.fish.id} volt={volt} entry={entry} busy={selling !== null} sell={sell} />
                    ))}
                </div>
            )}
            {known === 0 && entries.length > 0 && <div className="fishing-bucket__tip">{volt.text('fishing.bucket.tip')}</div>}
        </div>
    );
};
