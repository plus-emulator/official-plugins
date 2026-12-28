const TWO_32 = 2 ** 32;

/**
 * FNV-1a with 64 bits over the UTF-16 code units, low byte first, as 16 lower case hex characters.
 * The server part has the same function: a change on one side breaks the translation of the hotel texts.
 */
export const textHash = (text: string) => {
    let high = 0xcbf29ce4;
    let low = 0x84222325;

    // The prime is 2^40 + 0x1b3. The two halves keep every step exact in a normal number.
    const add = (byte: number) => {
        const mixed = (low ^ byte) >>> 0;
        const product = mixed * 0x1b3;

        high = (high * 0x1b3 + Math.floor(product / TWO_32) + mixed * 0x100) % TWO_32;
        low = product % TWO_32;
    };

    for (let index = 0; index < text.length; index++) {
        const unit = text.charCodeAt(index);

        add(unit & 0xff);
        add(unit >>> 8);
    }

    return high.toString(16).padStart(8, '0') + low.toString(16).padStart(8, '0');
};
