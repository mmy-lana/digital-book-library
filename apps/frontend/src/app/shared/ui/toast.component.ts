import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import type { Toast } from '../../core/toast.service';

/** Global toast viewport rendering the ToastService queue (specs/02 — Toast). */
@Component({
  selector: 'ui-toast',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="viewport" aria-live="polite" aria-atomic="false">
      @for (toast of toasts(); track toast.id) {
        <div class="toast" [class]="'toast ' + toast.tone" role="status">
          <span class="message">{{ toast.message }}</span>
          <button type="button" class="dismiss" (click)="dismissed.emit(toast.id)" aria-label="Dismiss notification">×</button>
        </div>
      }
    </div>
  `,
  styles: `
    .viewport {
      position: fixed; bottom: 1rem; left: 50%; transform: translateX(-50%);
      z-index: 60; display: flex; flex-direction: column; gap: 0.5rem; width: min(92vw, 420px);
    }
    .toast {
      display: flex; align-items: center; justify-content: space-between; gap: 0.75rem;
      border-radius: var(--radius-control); padding: 0.75rem 1rem;
      background: var(--color-paper-raised); border: 1px solid var(--color-line);
      box-shadow: var(--shadow-book-hover); font-size: 0.875rem;
    }
    .toast.error { border-color: var(--color-spine-red); }
    .toast.error .message::before { content: '⚠ '; color: var(--color-spine-red); }
    .toast.success { border-color: var(--color-spine-green); }
    .toast.success .message::before { content: '✓ '; color: var(--color-spine-green); }
    .dismiss {
      display: flex; align-items: center; justify-content: center;
      min-width: 44px; min-height: 44px; margin: -0.5rem -0.75rem -0.5rem 0;
      background: transparent; border: 0; font-size: 1.25rem; color: var(--color-ink-faint); cursor: pointer;
    }
    .dismiss:focus-visible { outline: 2px solid var(--color-accent); border-radius: var(--radius-control); }
  `,
})
export class ToastViewportComponent {
  toasts = input.required<Toast[]>();
  dismissed = output<string>();
}
