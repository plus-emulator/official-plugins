import type { Track } from './pass';

const ticketColors = {
    Gold: { base: '#ffce15', light: '#fff494', dark: '#df8300', ink: '#703500' },
    Free: { base: '#48c4ff', light: '#b7f4ff', dark: '#1484ca', ink: '#003c6a' }
};

export const PixelTicket = ({ track, width }: { track: Track; width: number }) => {
    const { base, light, dark, ink } = ticketColors[track];

    return (
        <svg className="battlepass-pixel-ticket" width={width} height={Math.round((width * 36) / 64)} viewBox="0 0 64 36" aria-hidden="true">
            <g shapeRendering="crispEdges">
                <path fill="#181611" d="M2 0H62V2H64V14H62V16H60V20H62V22H64V34H62V36H2V34H0V22H2V20H4V16H2V14H0V2H2Z" />
                <path fill={ink} d="M2 2H62V12H60V14H58V22H60V24H62V32H60V34H4V32H2V24H4V22H6V14H4V12H2Z" />
                <path fill={dark} d="M2 2H62V12H60V14H58V22H60V24H62V30H60V32H4V30H2V24H4V22H6V14H4V12H2Z" />
                <path fill={base} d="M2 2H62V12H60V14H58V22H60V24H62V28H60V30H4V28H2V24H4V22H6V14H4V12H2Z" />
                <path fill={light} d="M2 2H62V4H4V12H2ZM2 24H4V28H2ZM4 12H6V14H4ZM6 14H8V22H6ZM4 22H6V24H4Z" />
                <path fill="#fff" opacity=".28" d="M4 4H60V12H58V16H8V12H4Z" />
                <path fill={dark} d="M60 4H62V12H60ZM58 12H60V14H58ZM56 14H58V22H56ZM58 22H60V24H58ZM60 24H62V28H60Z" />
                <path stroke={light} strokeWidth="2" strokeDasharray="4 2" d="M13 5V29M55 5V29" />
                <path stroke={ink} strokeWidth="2" strokeDasharray="4 2" d="M11 4V28M53 4V28" />
            </g>
            <path fill={light} stroke="#221c13" strokeWidth="2.4" strokeLinejoin="round" d="M32 5L35.7 12.5L44 13.7L38 19.6L39.4 28L32 24L24.6 28L26 19.6L20 13.7L28.3 12.5Z" />
            <path fill="#fff" d="M32 8L34.7 13.7L41 14.6L32 17L26.3 25.3L27.4 19L23 14.6L29.3 13.7Z" />
        </svg>
    );
};

/** Drawn signs. They take their colours from CSS, so a theme can change them and they stay sharp at every size. */

/** The small ticket beside a text. */
export const TicketIcon = ({ size = 22 }: { size?: number }) => (
    <svg className="battlepass-ticket-icon" width={size} height={Math.round((size * 16) / 22)} viewBox="0 0 22 16" aria-hidden="true">
        <path
            className="battlepass-ticket-icon__body"
            d="M2.5 1.5h17a1 1 0 0 1 1 1v3a2.5 2.5 0 0 0 0 5v3a1 1 0 0 1-1 1h-17a1 1 0 0 1-1-1v-3a2.5 2.5 0 0 0 0-5v-3a1 1 0 0 1 1-1z"
        />
        <path className="battlepass-ticket-icon__star" d="M11 4.2l1.15 2.35 2.6.38-1.88 1.83.44 2.59L11 10.13l-2.31 1.22.44-2.59-1.88-1.83 2.6-.38z" />
    </svg>
);

/** The ticket under the name of a track: 92 x 56, with a notch in each side. */
export const TicketShape = () => (
    <svg className="battlepass-ticket__shape" width="92" height="56" viewBox="0 0 92 56" aria-hidden="true">
        <path className="battlepass-ticket__body" d="M8 2h76a6 6 0 0 1 6 6v13a7 7 0 0 0 0 14v13a6 6 0 0 1-6 6H8a6 6 0 0 1-6-6V35a7 7 0 0 0 0-14V8a6 6 0 0 1 6-6z" />
        <path className="battlepass-ticket__shine" d="M9 5h74a4 4 0 0 1 4 4v10.2a9.6 9.6 0 0 0-2.6 8.8H7.6A9.6 9.6 0 0 0 5 19.2V9a4 4 0 0 1 4-4z" />
        <path className="battlepass-ticket__stitch" d="M12 9.5h68M12 46.5h68" />
    </svg>
);

/** The emblem of the tier of the player: a block with six corners. */
export const EmblemShape = ({ size = 40 }: { size?: number }) => (
    <svg className="battlepass-emblem__shape" width={size} height={(size * 44) / 40} viewBox="0 0 40 44" aria-hidden="true">
        <path className="battlepass-emblem__body" d="M20 2l17 9.5v21L20 42 3 32.5v-21z" />
        <path className="battlepass-emblem__shine" d="M20 5.4l14 7.9V22H6v-8.7z" />
        <path className="battlepass-emblem__rim" d="M20 5.4l14 7.9v17.4l-14 7.9-14-7.9V13.3z" />
    </svg>
);

/** The large tick on a claimed card. */
export const TickMark = () => (
    <svg className="battlepass-tick" width="40" height="40" viewBox="0 0 40 40" aria-hidden="true">
        <path className="battlepass-tick__edge" d="M9 21l8 8 14-17" />
        <path className="battlepass-tick__fill" d="M9 21l8 8 14-17" />
    </svg>
);

export const PadlockIcon = () => (
    <svg className="battlepass-padlock" width="18" height="20" viewBox="0 0 18 20" aria-hidden="true">
        <path className="battlepass-padlock__edge" d="M5 9V7a4 4 0 0 1 8 0v2" />
        <path className="battlepass-padlock__shackle" d="M5 9V7a4 4 0 0 1 8 0v2" />
        <rect className="battlepass-padlock__body" x="2" y="9" width="14" height="10" rx="2" />
        <path className="battlepass-padlock__hole" d="M8 12h2v4H8z" />
    </svg>
);

export const ClockIcon = () => (
    <svg className="battlepass-icon" width="12" height="12" viewBox="0 0 12 12" aria-hidden="true">
        <circle cx="6" cy="6" r="4.75" fill="none" stroke="currentColor" strokeWidth="1.5" />
        <path d="M6 3.5V6l1.75 1.25" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" />
    </svg>
);
