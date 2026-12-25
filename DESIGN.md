# Seep Design System

Our own design. It replaces the Stitch screens, which the owner did not like. Values live in `App.uss` and `Art.cs`; everything is drawn in code, so there are no pictures to licence or scale.

**Idea:** a real card table at night. A dark navy room, a lit felt table with a golden rim, white cards that stand out, gold for everything that is yours or can be pressed.

## Colours
| Name | Hex | Use |
|:--|:--|:--|
| Page | `#102E4E` to `#061324` | Background, top to bottom |
| Felt | `#127A7C` to `#09404C` | Table, centre to edge, with a faint diamond pattern |
| Rim | `#B9861B` | 4dp edge of the table |
| Dialog | `#163457` | Dialogs, sheets, the bid and move panels |
| Text | `#FFFDF8` | Main text |
| Muted | `#C9D6E4` | Secondary text |
| Gold | `#F5C443` | Main buttons, selection, **your team** |
| Lavender | `#CDBBFF` | **The other team** |
| Danger | `#8E2433` | Conceding, leaving, deleting |
| Ink | `#1D1403` | Text on gold and white |

Themes: Peacock (above), Green, Midnight, Maroon and Royal change the page, felt and dialogs only. Card backs: maroon (above), navy `#1D2F6F` and emerald `#0F5B45`. Both are chosen in Settings by tapping their colour.

Cards: white `#FFFEFA`; ♠ ♣ `#111827`, ♥ ♦ `#B91C1C`. Four-colour cards: ♦ `#1D4ED8`, ♣ `#166534`. J, Q and K have a gold bar. Back: maroon `#7A1B36` with gold diamonds.

## Colour is never the only sign
| | Yours | Theirs |
|:--|:--|:--|
| Mark | filled circle | filled diamond |
| Owner chip on a house | round | square |

A pakka house has a gold border **and** a lock. A card that cannot be played is grey, and a tap on it says why.

## Type
Poppins (Regular, SemiBold, Bold) for Latin and Hindi. Two fallback fonts: Noto Sans Gurmukhi for Punjabi, and four suit symbols from Noto Sans Symbols 2. Sizes (dp): title 38, dialog title 24, heading 19, button 16 to 19, body 15, caption 13, tags on the table 11 to 12.

## Components
- **Button:** at least 48x48dp, radius 16 to 20. The main button of a page is gold with a darker lower edge, one per page.
- **Choice pills:** one dark track, the selected part gold.
- **Portrait:** initial on a colour, ring in the team colour. On a player's turn the ring turns white, and online it runs out with the time and turns red at the end.
- **Score strip:** both teams' points and seeps, always visible. The middle shows the baazi lead.
- **House:** value, lock when pakka, owner chips, the cards.
- **Sheet:** slides over the bottom. Back or a tap beside it closes it.
- **Mode button (home):** 66dp high, a picture in a circle, a name and one line. Gold for online, teal for solo, violet for pass and play. One page, one main thing: nothing else on the home page is coloured.
- **Tick and cross:** a card that has several moves waits with a cross on the left, the move in words, and a gold tick on the right.
- **Drag:** the card is drawn above the finger. Green edge: can be used. Gold edge: will be used.
- **Pile:** two card backs beside the own picture. Cards that are picked up fly there, and a card dropped on it picks up.
- **Toast:** one white line on the table that says in plain words why a move is not allowed.

## Layout
At least 360x640dp, smaller screens are scaled down and tablets up, inside the safe area, portrait. Players sit around the table: the partner (or the only opponent) at the top, the opponents on the left and right rim. Between them is one free area for houses and cards; everything in it shrinks together until it fits, so cards never cover a player or each other. A test checks this at every turn on five screen sizes.

## Motion
Cards slide for 0.26 s. "Less motion" shows the end position at once and leaves out the confetti.

## Assets and licences
| Asset | Source | Licence |
|:--|:--|:--|
| Cards, felt, icons, app icon, confetti | Made by us in code | Ours |
| Poppins, Noto Sans Gurmukhi, Noto Sans Symbols 2 | Google Fonts | SIL OFL 1.1 |
| Card sounds | "Casino Audio" by Kenney | CC0 |
| Chimes | Made by us in code | Ours |

The licence files are next to the fonts, the sound credits in `Assets/Seep/Audio/CREDITS.txt`.
