import { ChangeDetectionStrategy, Component, booleanAttribute, input, output } from '@angular/core';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type ButtonSize = 'sm' | 'md' | 'lg';

@Component({
  selector: 'ui-button',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      [type]="type()"
      [attr.aria-busy]="loading()"
      [disabled]="disabled() || loading()"
      [class]="classes()"
      (click)="clicked.emit($event)"
    >
      @if (loading()) {
        <span class="inline-block h-4 w-4 animate-spin rounded-full border-2 border-current border-t-transparent" aria-hidden="true"></span>
      }
      <ng-content />
    </button>
  `,
  styles: `
    :host { display: inline-flex; }
    button {
      display: inline-flex; align-items: center; justify-content: center; gap: 0.5rem;
      font-family: var(--font-body); font-weight: 600; border-radius: var(--radius-control);
      transition: background-color var(--duration-fast, 120ms) var(--ease-paper, ease), color 120ms var(--ease-paper, ease), box-shadow 120ms var(--ease-paper, ease);
      cursor: pointer; white-space: nowrap;
    }
    button:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
    button:disabled { opacity: 0.55; cursor: not-allowed; }
    .primary { background: var(--color-accent); color: #fff; border: 1px solid var(--color-accent); }
    .primary:hover:not(:disabled) { filter: brightness(1.08); }
    .secondary { background: var(--color-paper-raised); color: var(--color-ink); border: 1px solid var(--color-line); }
    .secondary:hover:not(:disabled) { background: var(--color-paper-sunken); }
    .ghost { background: transparent; color: var(--color-accent); border: 1px solid transparent; }
    .ghost:hover:not(:disabled) { background: var(--color-accent-soft); }
    .danger { background: var(--color-spine-red); color: #fff; border: 1px solid var(--color-spine-red); }
    .sm { min-height: 32px; padding: 0 0.75rem; font-size: 0.8125rem; }
    .md { min-height: 44px; padding: 0 1rem; font-size: 0.9375rem; }
    .lg { min-height: 48px; padding: 0 1.5rem; font-size: 1rem; }
  `,
})
export class ButtonComponent {
  variant = input<ButtonVariant>('primary');
  size = input<ButtonSize>('md');
  type = input<'button' | 'submit'>('button');
  loading = input(false, { transform: booleanAttribute });
  disabled = input(false, { transform: booleanAttribute });
  clicked = output<MouseEvent>();

  classes(): string {
    return `${this.variant()} ${this.size()}`;
  }
}
