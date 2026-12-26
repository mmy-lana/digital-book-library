/**
 * Unit tests for the design-system primitives (specs/02 component signatures).
 * Components are exercised at the class level: input contracts, computed helpers,
 * and output emissions. (Angular's JIT compiler under vitest does not register
 * signal inputs, so TestBed templates are intentionally avoided; inputs are set
 * through the same signal node that setInput writes to.)
 */
import { describe, expect, it, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { ɵSIGNAL as SIGNAL } from '@angular/core';
import type { Type } from '@angular/core';
import type { BookSummaryDto, ReviewDto } from '@db/shared';

import { ButtonComponent } from './button.component';
import { BadgeComponent, StatusBadgeComponent, statusLabel, statusTone } from './badge.component';
import { BookCardComponent } from './book-card.component';
import { CoverComponent } from './cover.component';
import { RatingStarsComponent } from './rating-stars.component';
import { SearchBarComponent } from './search-bar.component';
import { PaginationComponent } from './pagination.component';
import { DrawerComponent } from './drawer.component';
import { SkeletonComponent } from './skeleton.component';
import { ToastViewportComponent } from './toast.component';
import { EmptyStateComponent } from './empty-state.component';
import { ModalComponent } from './modal.component';
import { FilterBarComponent } from './filter-bar.component';
import { ReviewCardComponent, StatusSelectComponent } from './review-card.component';

/** Signal inputs require an injection context at construction. */
const make = <T>(factory: () => T): T => TestBed.runInInjectionContext(factory);

/** Writes to a read-only signal input (mirrors setInput, without a template). */
function setInput<T>(component: T, prop: string, value: unknown): T {
  const node = (component[prop as keyof T] as unknown as {
    [SIGNAL]: { value: unknown; transformFn?: (v: unknown) => unknown };
  })[SIGNAL];
  node.value = node.transformFn ? node.transformFn(value) : value;
  return component;
}

function create<C extends object>(ctor: Type<C>, inputs: Record<string, unknown> = {}): C {
  const c = make(() => new ctor());
  for (const [k, v] of Object.entries(inputs)) setInput(c, k, v);
  return c;
}

const book: BookSummaryDto = {
  id: 'b1', title: 'Beloved', publishedYear: 1987, status: 'Available',
  averageRating: 4.5, reviewCount: 2,
  authors: [{ id: 'a1', fullName: 'Toni Morrison', sortName: 'Morrison, Toni' }],
  genres: [{ id: 'g1', name: 'Fiction' }],
};

describe('ButtonComponent', () => {
  it('defaults to primary/md/button and computes its class contract', () => {
    const c = create(ButtonComponent);
    expect(c.variant()).toBe('primary');
    expect(c.size()).toBe('md');
    expect(c.type()).toBe('button');
    expect(c.classes()).toBe('primary md');
  });

  it('accepts every variant/size pair', () => {
    for (const v of ['primary', 'secondary', 'ghost', 'danger'] as const) {
      for (const s of ['sm', 'md', 'lg'] as const) {
        expect(create(ButtonComponent, { variant: v, size: s }).classes()).toBe(`${v} ${s}`);
      }
    }
  });
});

describe('BadgeComponent / StatusBadgeComponent', () => {
  it('renders label and tone inputs', () => {
    const c = create(BadgeComponent, { label: 'On Loan', tone: 'danger' });
    expect(c.label()).toBe('On Loan');
    expect(c.toneClass()).toBe('danger');
  });

  it('maps book statuses to tones per specs/02', () => {
    expect(statusTone('Available')).toBe('success');
    expect(statusTone('OnLoan')).toBe('danger');
    expect(statusTone('InCataloguing')).toBe('neutral');
    expect(statusTone('Retired')).toBe('neutral');
  });

  it('derives status badge tone from status', () => {
    expect(create(StatusBadgeComponent, { status: 'Available' }).tone()).toBe('success');
  });

  it('shows human status labels (the API enum is OnLoan, the UI says "On loan")', () => {
    expect(statusLabel('Available')).toBe('Available');
    expect(statusLabel('OnLoan')).toBe('On loan');
    expect(statusLabel('InCataloguing')).toBe('In cataloguing');
    expect(statusLabel('Retired')).toBe('Retired');
    expect(create(StatusBadgeComponent, { status: 'OnLoan' }).label()).toBe('On loan');
  });
});

describe('BookCardComponent', () => {
  it('exposes the book input and author line', () => {
    const c = create(BookCardComponent, { book });
    expect(c.book().id).toBe('b1');
    expect(c.authorsLine()).toBe('Toni Morrison');
    expect(c.showQuickActions()).toBe(false);
  });

  it('joins multiple authors', () => {
    const c = create(BookCardComponent, { book: { ...book, authors: [
      { id: 'a1', fullName: 'Toni Morrison', sortName: 'M' },
      { id: 'a2', fullName: 'Slavery Archive', sortName: 'S' },
    ] } });
    expect(c.authorsLine()).toBe('Toni Morrison, Slavery Archive');
  });

  it('links the card to the book route and carries the catalog query params', () => {
    const c = create(BookCardComponent, { book, queryParams: { q: 'morrison', page: '2' } });
    // The clickable surface is a router link, so the card renders a real href
    // (open in new tab / middle click / keyboard) instead of a scripted button.
    expect(c.linkCommands()).toEqual(['/books', 'b1']);
    expect(c.queryParams()).toEqual({ q: 'morrison', page: '2' });
    expect(create(BookCardComponent, { book }).queryParams()).toEqual({});
  });
});

describe('CoverComponent', () => {
  it('derives initials from the title', () => {
    expect(create(CoverComponent, { title: 'The Name of the Rose' }).initials()).toBe('TN');
    expect(create(CoverComponent, { title: 'Beloved' }).initials()).toBe('B');
  });

  it('picks a stable spine color per title', () => {
    const c = create(CoverComponent, { title: 'Beloved' });
    expect(c.spineColor()).toBe(c.spineColor());
    expect(c.spineColor()).toMatch(/^#/);
  });

  it('tracks image failure state', () => {
    const c = create(CoverComponent);
    expect(c.failed()).toBe(false);
    c.failed.set(true);
    expect(c.failed()).toBe(true);
  });
});

describe('RatingStarsComponent', () => {
  it('computes 5 star entries with fill from value', () => {
    const stars = create(RatingStarsComponent, { value: 4.5 }).stars();
    expect(stars.length).toBe(5);
    expect(stars.filter(s => s.filled).length).toBe(4); // 4.5 rounds down to 4 filled stars
    expect(stars[4].filled).toBe(false);
  });

  it('marks partial ratings correctly', () => {
    const stars = create(RatingStarsComponent, { value: 2 }).stars();
    expect(stars.filter(s => s.filled).length).toBe(2);
  });

  it('labels the display value for aria', () => {
    expect(create(RatingStarsComponent, { value: 3 }).displayLabel()).toContain('3 out of 5');
  });
});

describe('SearchBarComponent', () => {
  it('debounces submitted emission', () => {
    vi.useFakeTimers();
    const c = create(SearchBarComponent);
    const spy = vi.fn();
    c.submitted.subscribe(spy);
    c.onInput('borges');
    expect(spy).not.toHaveBeenCalled();
    vi.advanceTimersByTime(350);
    expect(spy).toHaveBeenCalledWith('borges');
    vi.useRealTimers();
  });

  it('emits cleared and resets the model on clear', () => {
    const c = create(SearchBarComponent);
    c.query.set('borges');
    const cleared = vi.fn();
    c.cleared.subscribe(cleared);
    c.clear();
    expect(c.query()).toBe('');
    expect(cleared).toHaveBeenCalledTimes(1);
  });
});

describe('PaginationComponent', () => {
  const make = (page: number, total: number) => create(PaginationComponent, {
    page, totalPages: total, pageSize: 12, totalCount: 248,
  });

  it('emits changed for valid page moves only', () => {
    const c = make(2, 21);
    const spy = vi.fn();
    c.changed.subscribe(spy);
    c.go(3);
    expect(spy).toHaveBeenCalledWith(3);
    c.go(0);
    c.go(99);
    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('builds a windowed page list with ellipsis markers', () => {
    const pages = make(5, 21).pages();
    expect(pages[0]).toBe(1);
    expect(pages[pages.length - 1]).toBe(21);
    expect(pages).toContain(-1);
    expect(pages).toContain(5);
  });

  it('lists every page when few pages exist', () => {
    expect(make(1, 5).pages()).toEqual([1, 2, 3, 4, 5]);
  });
});

describe('DrawerComponent', () => {
  it('closes via the close() action and emits closed', () => {
    const c = create(DrawerComponent, { open: true });
    const spy = vi.fn();
    c.closed.subscribe(spy);
    c.close();
    expect(c.open()).toBe(false);
    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('closes on Escape', () => {
    const c = create(DrawerComponent, { open: true });
    const spy = vi.fn();
    c.closed.subscribe(spy);
    c.onKeydown({ key: 'Escape' } as KeyboardEvent);
    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('traps Tab cycling within the panel', () => {
    const c = create(DrawerComponent, { open: true });
    const panel = document.createElement('div');
    const first = document.createElement('button');
    const last = document.createElement('button');
    panel.append(first, last);
    document.body.append(panel);
    const tab = new KeyboardEvent('keydown', { key: 'Tab', shiftKey: true, bubbles: true });
    Object.defineProperty(tab, 'currentTarget', { value: panel });
    const spyPrevent = vi.spyOn(tab, 'preventDefault');
    first.focus();
    c.onKeydown(tab);
    expect(spyPrevent).toHaveBeenCalled();
    panel.remove();
  });
});

describe('SkeletonComponent', () => {
  it('supports cover, rect, and text shapes with line counts', () => {
    for (const shape of ['cover', 'rect', 'text'] as const) {
      expect(create(SkeletonComponent, { shape }).shape()).toBe(shape);
    }
    expect(create(SkeletonComponent, { lines: 3 }).lines()).toBe(3);
  });
});

describe('ToastViewportComponent', () => {
  it('requires a toast list input with the Toast shape', () => {
    const c = create(ToastViewportComponent);
    const toasts = [{ id: 't1', tone: 'error' as const, message: 'Boom', ttlMs: 4000 }];
    setInput(c, 'toasts', toasts);
    expect(c.toasts()[0].tone).toBe('error');
  });
});

describe('EmptyStateComponent', () => {
  it('exposes title, description, and action contract', () => {
    const c = create(EmptyStateComponent, { title: 'No results', description: 'Try again.', actionLabel: 'Clear search' });
    expect(c.title()).toBe('No results');
    expect(c.actionLabel()).toBe('Clear search');
    const spy = vi.fn();
    c.actioned.subscribe(spy);
    c.actioned.emit();
    expect(spy).toHaveBeenCalledTimes(1);
  });
});

describe('ModalComponent', () => {
  it('emits confirmed and cancelled', () => {
    const c = create(ModalComponent, { open: true });
    const confirmed = vi.fn();
    const cancelled = vi.fn();
    c.confirmed.subscribe(confirmed);
    c.cancelled.subscribe(cancelled);
    c.confirmed.emit();
    c.cancelled.emit();
    expect(confirmed).toHaveBeenCalledTimes(1);
    expect(cancelled).toHaveBeenCalledTimes(1);
  });

  it('Escape triggers cancelled through the keydown handler', () => {
    const c = create(ModalComponent, { open: true });
    const cancelled = vi.fn();
    c.cancelled.subscribe(cancelled);
    c.onKeydown({ key: 'Escape' } as KeyboardEvent);
    expect(cancelled).toHaveBeenCalledTimes(1);
  });
});

describe('FilterBarComponent', () => {
  it('models genre and status selection', () => {
    const c = create(FilterBarComponent, { genres: [{ id: 'g1', name: 'Fiction' }] });
    expect(c.statuses).toEqual(['Available', 'OnLoan', 'InCataloguing', 'Retired']);
    c.genre.set('Fiction'); // model signals are writable
    c.status.set('OnLoan');
    expect(c.genre()).toBe('Fiction');
    expect(c.status()).toBe('OnLoan');
  });
});

describe('ReviewCardComponent', () => {
  const review: ReviewDto = {
    id: 'r1', bookId: 'b1', user: { id: 'u1', displayName: 'Riley Reader' },
    rating: 5, title: 'A haunting masterpiece', body: 'Morrison writes memory like weather.',
    isPublished: true, createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z',
  };

  it('renders a date label from createdAt', () => {
    expect(create(ReviewCardComponent, { review }).dateLabel()).toMatch(/\d{4}/);
  });
});

describe('StatusSelectComponent', () => {
  it('offers the four reading item statuses', () => {
    const c = create(StatusSelectComponent, { status: 'WantToRead' });
    expect(c.itemStatuses).toEqual(['WantToRead', 'Reading', 'Finished', 'Paused']);
    c.status.set('Reading');
    expect(c.status()).toBe('Reading');
  });
});
