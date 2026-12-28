/** The name of a language in another language, or the code when the browser has no name for it. */
export const languageName = (code: string, inLanguage: string) => {
    try {
        const name = new Intl.DisplayNames([inLanguage], { type: 'language' }).of(code) ?? code;
        const [first = ''] = name;

        return first.toLocaleUpperCase(inLanguage) + name.slice(first.length);
    } catch {
        return code;
    }
};

const partsOf = (code: string) => {
    try {
        const { language, script } = new Intl.Locale(code).maximize();

        return { language, script };
    } catch {
        return { language: code.split('-')[0].toLowerCase(), script: undefined };
    }
};

/** The offered language that fits the browser best, or null. The order of the browser languages decides first, then the writing. */
export const offeredLanguage = (offered: readonly string[], browserLanguages: readonly string[]) => {
    for (const wanted of browserLanguages) {
        const { language, script } = partsOf(wanted);
        const same = offered.filter((code) => partsOf(code).language === language);

        if (same.length)
            return same.find((code) => code.toLowerCase() === wanted.toLowerCase()) ?? same.find((code) => partsOf(code).script === script) ?? same[0];
    }

    return null;
};
