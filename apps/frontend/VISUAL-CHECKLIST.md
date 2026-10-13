# Visual Checklist — Paper-White Library (specs/02 §3)

Storybook-free visual verification matrix. Run the dev server (`CI=true pnpm dev:frontend`)
and walk each breakpoint; or build and serve `dist/frontend`. The Task 5 gate verifies
360–1024px in headless Chrome; this checklist documents the contract each width must meet.

| Width   | Catalog grid                          | Header                                   | Search                     | Filters / Pagination           | Detail page                      | Touch targets |
|---------|----------------------------------------|------------------------------------------|----------------------------|--------------------------------|----------------------------------|---------------|
| 360px   | 1-up, card full-width, 96×144 cover left + text right | Logo + icon buttons only | Icon → expands to full-width SearchBar under header | Filters + pagination in bottom Drawer | Stacked cover → meta → description → reviews | ≥44×44px |
| 390px   | 1-up, roomier padding                  | Logo + icon buttons                      | SearchBar permanently visible under header | Bottom Drawer                 | Stacked                          | ≥44×44px |
| 430px   | 2-column compact cards, cover-top      | Logo + icon buttons                      | SearchBar under header     | Bottom Drawer; bottom padding respects `env(safe-area-inset-bottom)` | Stacked | ≥44×44px |
| 768px   | 3-column grid                          | Full SearchBar inline                    | Inline                     | Filters become left sidebar    | 2-pane (cover/meta left, description + reviews right) | ≥44×44px |
| 1024px+ | 4–5 columns, auto-fill, min 200px card, max 1200px centered | Sticky header + right rail | Inline                     | Sidebar; hover states active (card lift, "Add to list") | Sticky right rail | ≥44×44px |

Cross-cutting rules (all widths):
- Explicit page controls (`ui-pagination`) — never scroll-jacked pagination.
- Drawer and Modal trap focus; close on Escape and backdrop tap; body scroll locked while open.
- Every icon-only button has an `aria-label` (search clear, drawer close, toast dismiss, pager arrows).
- Visible keyboard focus ring (`focus-visible` outline in accent) on all interactive primitives.
- All transitions respect `prefers-reduced-motion` (lift/shadow/shimmer disabled, instant states).
- Book-card status badges: Available = spine-green, OnLoan = spine-red, InCataloguing/Retired = faint ink.
- Fluid layout: no horizontal scroll at any width in the matrix.

Dark mode: `prefers-color-scheme` plus manual toggle (Task 5) persisted in `localStorage`;
gold `#B98A2F` and leather-brown accent unchanged between themes.
