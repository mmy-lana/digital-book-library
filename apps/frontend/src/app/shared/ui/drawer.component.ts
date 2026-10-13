import {
  ChangeDetectionStrategy, Component, ElementRef, effect, input, model, output, viewChild,
} from '@angular/core';

/** Side panel with focus trap, Escape/backdrop close, and body scroll lock (specs/02 — Drawer). */
@Component({
  selector: 'ui-drawer',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open()) {
      <div class="backdrop" (click)="close()" aria-hidden="true"></div>
      <div
        class="panel"
        [class.left]="side() === 'left'"
        [class.right]="side() === 'right'"
        [class.bottom]="side() === 'bottom'"
        role="dialog"
        aria-modal="true"
        [attr.aria-label]="title()"
        tabindex="-1"
        (keydown)="onKeydown($event)"
      >
        <div class="flex min-h-[44px] items-center justify-between border-b border-line px-4 py-3">
          <h2 class="font-display text-lg font-semibold text-ink">{{ title() }}</h2>
          <button type="button" class="close" (click)="close()" aria-label="Close panel">×</button>
        </div>
        <div class="drawer-body" #body tabindex="-1">
          <ng-content />
        </div>
      </div>
    }
  `,
  styles: `
    .backdrop {
      position: fixed; inset: 0; z-index: 40;
      background: rgb(34 29 23 / 0.45);
    }
    .panel {
      position: fixed; z-index: 41; background: var(--color-paper-raised);
      display: flex; flex-direction: column;
      box-shadow: var(--shadow-book-hover);
      animation: slide 220ms var(--ease-paper, ease);
    }
    .panel.left { top: 0; bottom: 0; left: 0; width: min(85vw, 360px); }
    .panel.right { top: 0; bottom: 0; right: 0; width: min(85vw, 360px); }
    .panel.bottom {
      left: 0; right: 0; bottom: 0; max-height: 70vh;
      border-radius: var(--radius-card) var(--radius-card) 0 0;
      padding-bottom: env(safe-area-inset-bottom, 0);
    }
    .close {
      display: flex; align-items: center; justify-content: center;
      min-width: 44px; min-height: 44px; font-size: 1.5rem; color: var(--color-ink-soft);
      background: transparent; border: 0; cursor: pointer; border-radius: var(--radius-control);
    }
    .close:focus-visible { outline: 2px solid var(--color-accent); }
    .drawer-body { overflow-y: auto; padding: 1rem; }
    @keyframes slide { from { transform: translateY(8px); opacity: 0; } }
    @media (prefers-reduced-motion: reduce) { .panel { animation: none; } }
  `,
})
export class DrawerComponent {
  open = model.required<boolean>();
  side = input<'left' | 'right' | 'bottom'>('right');
  title = input('');
  closed = output<void>();

  private readonly panel = viewChild<ElementRef<HTMLElement>>('body');

  constructor() {
    effect(() => {
      if (this.open()) {
        document.body.style.overflow = 'hidden';
        queueMicrotask(() => this.panel()?.nativeElement.focus());
      } else {
        document.body.style.overflow = '';
      }
    });
  }

  close(): void {
    this.open.set(false);
    this.closed.emit();
  }

  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      this.close();
      return;
    }
    if (event.key !== 'Tab') return;
    // Focus trap: cycle within the panel
    const panel = (event.currentTarget as HTMLElement);
    const focusables = panel.querySelectorAll<HTMLElement>('button, [href], input, select, textarea, [tabindex]:not([tabindex="-1"])');
    if (focusables.length === 0) return;
    const first = focusables[0];
    const last = focusables[focusables.length - 1];
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  }
}
