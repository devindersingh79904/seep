# Seep Design System

Values live in `App.uss` and `Art.cs`; all is drawn in code except the figures of the picture cards. The screens were designed as `Revamp3`, the table, undo and coins again as `Revamp4`, in the Stitch project (SEEP-54), copies in `artifacts/SEEP-54/stitch/`.

**Idea:** a real card table: pick up a card, put it down, done. A quiet teal room, one lit table, white cards, and gold only for what is yours or can be pressed now. One main action per page.

## Colours
| Name | Dark (default) | Light | Use |
|:--|:--|:--|:--|
| Page | `#06262D` | `#F7FAF8` | Background |
| Panel | `#0A3540` | `#FFFFFF` | Dialogs, sheets, rows, player plates, turn bar |
| Inset | `#06262D` | `#EDF2EF` | Fields and tracks inside a panel |
| Line | `#1D6470` | `#C0C8C3` | 1dp edges |
| Text / soft text | `#FFFDF8` / `#B9D3D8` | `#181C1B` / `#4B5652` | Main and secondary text |
| Gold | `#F5C443` | `#FFC563` | Main buttons, your turn, **your team** (as text in the light look `#7A4F00`) |
| Lavender | `#CDBBFF` | `#5B3FB0` as text | **The other team** |
| Mint | `#5EE0B4` | the same | Where a card can go, hints |
| Bad | `#FFB4A8` | `#A3222F` | Not allowed, leaving, deleting |

Themes of the dark look: Peacock (above), Green, Midnight, Maroon and Royal. The light look has a green felt with a golden rim. Card backs: maroon (above), navy `#1D2F6F` and emerald `#0F5B45`. Both are chosen in Settings by tapping their colour.

Cards: white `#FFFEFA`; ♠ ♣ `#111827`, ♥ ♦ `#B91C1C`. Four-colour cards: ♦ `#1D4ED8`, ♣ `#166534`. J, Q and K have a gold bar. Back: maroon `#7A1B36` with gold diamonds.

## Colour is never the only sign
| | Yours | Theirs |
|:--|:--|:--|
| Mark | filled circle | filled diamond |
| Value badge on a house | gold | lavender |

A pakka house has a lock. A card that cannot be played is grey, and a tap on it says why.

## Type
Poppins (Regular, SemiBold, Bold) for Latin and Hindi. Two fallback fonts: Noto Sans Gurmukhi for Punjabi, and four suit symbols from Noto Sans Symbols 2. Sizes (dp): title 38, dialog title 24, heading 19, button 16 to 19, body 15, caption 13, tags on the table 11 to 12.

## Components
- **Button:** at least 48x48dp, fully round ends. The main button of a page is gold, one per page.
- **Choice pills:** one dark track, the selected part gold.
- **Portrait:** initial on a colour, ring in the team colour. On a player's turn the ring turns white, and online it runs out with the time and turns red at the end.
- **Score strip:** both teams' points and seeps, always visible. The middle shows the baazi lead.
- **House:** a small fan of the last cards that make the value, four at most; a round badge with the value in the team colour, a lock when pakka, the owners' names below. No box and no sum. A tap on the house lists every card.
- **Sheet:** slides over the bottom. Back or a tap beside it closes it.
- **Turn bar:** the one place for words during a game. Your picture, whose turn it is, who is next, hint, sort, pile. The reason of a refused move, a hint, a tip and the choices all appear in this same place, so nothing on the table is ever covered.
- **Drag:** the card stays under the finger and moves nothing else. Places it fits have a thin mint edge; only the one below the card turns gold and says in a few words what will happen. No dimming, no sentences. The card comes to rest a little tilted on what it was put on.
- **Two meanings:** both stand side by side at the place while the card is over it. The side the card is let go on is the choice.
- **Players:** round pictures standing on the table without a box, with a fan of card backs for the cards they hold.
- **Home and result:** the same card table as in the game holds the main thing: the cards and Play, or the winner, the points and the prize.
- **Undo:** after a pickup the turn bar shows what was picked up and Undo, with a line that runs out.
- **Turn mark:** three small chevrons in a corner of the table point clockwise; the next player has a "Next" tag.
- **Pile:** two card backs beside the own picture. Cards that are picked up fly there, and a card dropped on it picks up.

## Layout
At least 360x640dp upright or 640x360dp sideways, smaller screens are scaled down and tablets up, inside the safe area. "Large text" and the phone's own text size enlarge everything. The parts of the game page are stacked and never overlap. Your plate is at the bottom of the table, your partner's at the top, the opponents' at the left and right edge, never three in one row; everything on the felt shrinks together until it fits. A test checks this in both looks, both directions and four languages.

## Motion
A held card grows by 12 %, throws a longer shadow and leans up to 11 degrees against the way it is pulled. A flick that ends before the table plays the card like a tap. Cards on the table lie up to 1.8 degrees askew, always the same for a card.
Cards slide for 0.26 s. "Less motion" shows the end position at once and leaves out the confetti, the moving cards on the home page and the face animations.

## Assets and licences
| Asset | Source | Licence |
|:--|:--|:--|
| Card paper, pips, felt, icons, app icon, confetti | Made by us in code | Ours |
| Figures of J, Q and K | "SVG playing cards" by Adrian Kennard, after Goodall & Son, about 1870, in our colours | CC0 |
| Poppins, Noto Sans Gurmukhi, Noto Sans Symbols 2 | Google Fonts | SIL OFL 1.1 |
| Card sounds | "Casino Audio" by Kenney | CC0 |
| Chimes | Made by us in code | Ours |

The licence files are next to the fonts, the sound credits in `Assets/Seep/Audio/CREDITS.txt`, those of the card figures in `Assets/Seep/UI/Resources/Cards/CREDITS.txt`.
