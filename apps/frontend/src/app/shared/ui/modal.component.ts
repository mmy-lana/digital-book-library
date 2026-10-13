import {
  ChangeDetectionStrategy, Component, effect, input, model, output, viewChild, ElementRef,
} from '@angular/core';

/** Confirm dialog with focus trap, Escape/backdrop close (specs/02 — Modal). */
@Component({
  selector: 'ui-modal',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open()) {
      <div class="backdrop" (click)="cancelled.emit()" aria-hidden="true"></div>
      <div class="dialog" role="alertdialog" aria-modal="true" [attr.aria-label]="title()" (keydown)="onKeydown($event)" tabindex="-1" #dialog>
        <h2 class="font-display text-lg font-semibold text-ink">{{ title() }}</h2>
        <div class="mt-3 text-sm text-ink-soft">
          <ng-content />
        </div>
        <div class="mt-5 flex justify-end gap-2">
          <button type="button" class="btn secondary" (click)="cancelled.emit()">Cancel</button>
          <button type="button" class="btn danger" (click)="confirmed.emit()">Confirm</button>
        </div>
      </div>
    }
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; z-index: 50; background: rgb(34 29 23 / 0.5); }
    .dialog {
      position: fixed; z-index: 51; top: 50%; left: 50%; transform: translate(-50%, -50%);
      width: min(92vw, 440px); border-radius: var(--radius-card);
      background: var(--color-paper-raised); padding: 1.5rem; box-shadow: var(--shadow-book-hover);
    }
    .btn {
      min-height: 44px; padding: 0 1rem; border-radius: var(--radius-control);
      font-weight: 600; cursor: pointer; border: 1px solid var(--color-line);
    }
    .btn.secondary { background: var(--color-paper-raised); color: var(--color-ink); }
    .btn.danger { background: var(--color-spine-red); border-color: var(--color-spine-red); color: #fff; }
    .btn:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
  `,
})
export class ModalComponent {
  open = model.required<boolean>();
  title = input.required<string>();
  confirmed = output<void>();
  cancelled = output<void>();

  private readonly dialog = viewChild<ElementRef<HTMLElement>>('dialog');

  constructor() {
    effect(() => {
      if (this.open()) {
        document.body.style.overflow = 'hidden';
        queueMicrotask(() => this.dialog()?.nativeElement.focus());
      } else {
        document.body.style.overflow = '';
      }
    });
  }

  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      this.cancelled.emit();
      return;
    }
    if (event.key !== 'Tab') return;
    const dialog = event.currentTarget as HTMLElement;
    const focusables = dialog.querySelectorAll<HTMLElement>('button, [href], input, select, textarea');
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
