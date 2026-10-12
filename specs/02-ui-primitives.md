## 1. Design Tokens — Paper-White Library

| Token                  | Value (light)                        | Purpose                                        |
|------------------------|--------------------------------------|------------------------------------------------|
| `--color-paper`        | `#FBF8F3`                            | page background (warm paper white)             |
| `--color-paper-raised` | `#FFFFFF`                            | cards, drawers, modals                         |
| `--color-paper-sunken` | `#F1EBE1`                            | wells, skeletons, subtle insets                |
| `--color-ink`          | `#221D17`                            | primary text                                   |
| `--color-ink-soft`     | `#5C5347`                            | secondary text                                 |
| `--color-ink-faint`    | `#8C8272`                            | meta text, placeholders                        |
| `--color-accent`       | `#7A4A24`                            | leather-brown: links, active states, focus ring|
| `--color-accent-soft`  | `#EAD9C6`                            | accent tint backgrounds                        |
| `--color-spine-red`    | `#A03A2C`                            | badges: OnLoan, destructive                    |
| `--color-spine-green`  | `#3E6B4F`                            | badges: Available, success                     |
| `--color-gold`         | `#B98A2F`                            | rating stars                                   |
| `--color-line`         | `#E5DDD0`                            | hairline borders                               |
| `--shadow-book`        | `0 1px 2px rgb(34 29 23 / .06), 0 8px 24px -8px rgb(34 29 23 / .18)` | resting book-card shadow |
| `--shadow-book-hover`  | `0 2px 4px rgb(34 29 23 / .08), 0 14px 32px -8px rgb(34 29 23 / .26)` | hover lift |
| `--font-display`       | `"Fraunces", "Iowan Old Style", Georgia, serif` | serif display type for headings/titles |
| `--font-body`          | `"Inter", system-ui, sans-serif`     | body/UI text                                   |
| `--radius-card`        | `10px`                               | book cards (slight, like a physical cover)     |
| `--radius-control`     | `8px`                                | buttons, inputs                                |
| `--radius-pill`        | `999px`                              | badges, chips                                  |
| `--duration-fast/base` | `120ms / 220ms`                      | transitions, ease `cubic-bezier(.2,0,.2,1)`    |
| `--z-drawer/modal/toast` | `40 / 50 / 60`                     | stacking order                                 |

Dark mode: same hue family inverted (`paper → #1D1913`, `raised → #262019`, `ink → #EFE9DF`), gold and accent unchanged; driven by `prefers-color-scheme` with a manual toggle persisted in localStorage.

## 2. Tailwind v4 `@theme` Mapping

```css
@import "tailwindcss";

@theme {
  --color-paper: #FBF8F3;
  --color-paper-raised: #FFFFFF;
  --color-paper-sunken: #F1EBE1;
  --color-ink: #221D17;
  --color-ink-soft: #5C5347;
  --color-ink-faint: #8C8272;
  --color-accent: #7A4A24;
  --color-accent-soft: #EAD9C6;
  --color-spine-red: #A03A2C;
  --color-spine-green: #3E6B4F;
  --color-gold: #B98A2F;
  --color-line: #E5DDD0;

  --font-display: "Fraunces", "Iowan Old Style", Georgia, serif;
  --font-body: "Inter", system-ui, sans-serif;

  --radius-card: 10px;
  --radius-control: 8px;
  --radius-pill: 999px;

  --shadow-book: 0 1px 2px rgb(34 29 23 / .06), 0 8px 24px -8px rgb(34 29 23 / .18);
  --shadow-book-hover: 0 2px 4px rgb(34 29 23 / .08), 0 14px 32px -8px rgb(34 29 23 / .26);

  --ease-paper: cubic-bezier(.2, 0, .2, 1);
  --touch-target: 44px;   /* enforced min size for all interactive elements */
}
```

Usage conventions: `bg-paper text-ink font-body` on `<body>`; headings `font-display tracking-tight`; cards `bg-paper-raised rounded-card shadow-book hover:shadow-book-hover transition-shadow duration-base`; focus ring `ring-2 ring-accent ring-offset-2 ring-offset-paper` (visible keyboard focus everywhere).

## 3. Mobile-First Breakpoints & Behavior

| Width     | Layout contract                                                                                                        |
|-----------|------------------------------------------------------------------------------------------------------------------------|
| **360px** | Single-column book grid (1-up, card full-width with 96×144px cover left / text right); header collapses to logo + icon buttons; search is icon → expands to full-width SearchBar below header; filters/pagination live in a bottom-anchored Drawer; tap targets ≥44×44px. |
| **390px** | Same as 360px; SearchBar permanently visible under header; book grid still 1-up with roomier padding.                    |
| **430px** | 2-column grid of compact BookCards (cover-top); Drawer remains for filters; bottom safe-area padding respects `env(safe-area-inset-bottom)`. |
| **768px** | 3-column grid; header shows full SearchBar inline; filters become a left sidebar; detail page becomes 2-pane (cover/meta left, description+reviews right). |
| **1024px+** | 4–5-column grid (auto-fill, min 200px per card); max content width 1200px centered; hover states active (card lift, quick "Add to list" button appears); sticky right rail on detail page. |

Interaction rules: all transitions respect `prefers-reduced-motion` (no lift/shadow animation, instant states); infinite-feel pagination uses explicit page controls (not scroll-jacking) on all widths; Drawer and Modal trap focus and close on Escape / backdrop tap; every icon-only button has an `aria-label`.

## 4. Atomic Component Signatures (Angular, standalone + signals)

```typescript
// Button — primary/secondary/ghost/danger, sizes sm|md|lg, loading & disabled states
@Component({ selector: 'ui-button' })
export class ButtonComponent {
  variant = input<'primary' | 'secondary' | 'ghost' | 'danger'>('primary');
  size = input<'sm' | 'md' | 'lg'>('md');            // md & lg ≥ 44px tall; sm used only in dense desktop UIs
  type = input<'button' | 'submit'>('button');
  loading = input(false, { transform: booleanAttribute });
  disabled = input(false, { transform: booleanAttribute });
  clicked = output<MouseEvent>();
}
// <ui-button variant="primary" size="lg" [loading]="saving()" (clicked)="save()">Save</ui-button>

// BookCard — the signature primitive; renders cover, serif title, authors, status badge, rating
@Component({ selector: 'ui-book-card' })
export class BookCardComponent {
  book = input.required<BookSummaryDto>();
  showQuickActions = input(false);                    // desktop hover "Add to list"
  opened = output<string>();                          // book id → /books/:id
  addedToList = output<{ bookId: string; listId: string }>();
}
// Cover aspect 2:3, lazy-loaded image with paper-sunken skeleton; status badge color:
// Available=spine-green, OnLoan=spine-red, InCataloguing=ink-faint, Retired=ink-faint/50%.

// RatingStars — read-only display or interactive input
@Component({ selector: 'ui-rating-stars' })
export class RatingStarsComponent {
  value = input.required<number>();                   // 0–5, supports halves for averages
  interactive = input(false);
  size = input<'sm' | 'md'>('sm');
  changed = output<number>();                         // 1–5 when interactive
}
// aria: role="radiogroup" when interactive, each star a labeled radio ≥ 44×44px hit area.

// SearchBar — debounced full-text search input
@Component({ selector: 'ui-search-bar' })
export class SearchBarComponent {
  query = model<string>('');
  placeholder = input('Search titles, authors, descriptions…');
  debounceMs = input(300);
  submitted = output<string>();
  cleared = output<void>();
}
// Emits model updates after debounce; shows clear (×) button when non-empty; Enter triggers submit.

// Pagination — explicit page controls
@Component({ selector: 'ui-pagination' })
export class PaginationComponent {
  page = input.required<number>();
  totalPages = input.required<number>();
  pageSize = input.required<number>();
  totalCount = input.required<number>();
  changed = output<number>();                         // new page
}
// Renders « ‹ 1 … n › »; window of 5 page buttons; on mobile shows "Page 2 of 21" + prev/next only.

// Drawer — side panel (mobile filters, reading lists)
@Component({ selector: 'ui-drawer' })
export class DrawerComponent {
  open = model.required<boolean>();
  side = input<'left' | 'right' | 'bottom'>('right');
  title = input('');
  closed = output<void>();
}
// Focus trap, Escape closes, backdrop tap closes, body scroll lock, aria-modal dialog.

// Badge / Chip
@Component({ selector: 'ui-badge' })
export class BadgeComponent {
  tone = input<'neutral' | 'success' | 'danger' | 'accent'>('neutral');
  label = input.required<string>();
}

// Skeleton — loading placeholder
@Component({ selector: 'ui-skeleton' })
export class SkeletonComponent {
  shape = input<'text' | 'rect' | 'cover'>('text');
  lines = input(1);
}

// Toast — global error/success notifications
@Component({ selector: 'ui-toast' })
export class ToastViewportComponent { /* renders signal-driven ToastService queue */
  toasts = input.required<Toast[]>();                 // { id, tone: 'success'|'error'|'info', message, ttlMs }
  dismissed = output<string>();
}

// EmptyState — zero-result / first-run
@Component({ selector: 'ui-empty-state' })
export class EmptyStateComponent {
  icon = input('book');
  title = input.required<string>();
  description = input('');
  actionLabel = input('');
  actioned = output<void>();
}

// Modal — confirm destructive actions
@Component({ selector: 'ui-modal' })
export class ModalComponent {
  open = model.required<boolean>();
  title = input.required<string>();
  confirmed = output<void>();
  cancelled = output<void>();
}
```

Additional composed primitives: `ui-cover` (image with fallback spine-colored placeholder showing title initials), `ui-filter-bar` (genre chips + status select), `ui-review-card` (review display), `ui-status-select` (reading item status changer).

---
