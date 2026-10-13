import { Component, signal } from '@angular/core';

/** Light/dark toggle driven by prefers-color-scheme with a manual, persisted override (specs/02 §1). */
@Component({
  selector: 'app-theme-toggle',
  standalone: true,
  template: `
    <button type="button" class="theme-toggle" (click)="toggle()" [attr.aria-label]="label()" [attr.aria-pressed]="dark()">
      {{ dark() ? '☀' : '☾' }}
    </button>
  `,
  styles: `
    .theme-toggle {
      display: inline-flex; align-items: center; justify-content: center;
      min-width: 44px; min-height: 44px; border-radius: var(--radius-control);
      background: transparent; border: 1px solid var(--color-line);
      color: var(--color-ink-soft); cursor: pointer; font-size: 1rem;
    }
    .theme-toggle:focus-visible { outline: 2px solid var(--color-accent); outline-offset: 2px; }
  `,
})
export class ThemeToggleComponent {
  private readonly stored = localStorage.getItem('dbl.theme');
  readonly dark = signal<boolean>(
    this.stored ? this.stored === 'dark' : window.matchMedia('(prefers-color-scheme: dark)').matches,
  );

  readonly label = () => (this.dark() ? 'Switch to light mode' : 'Switch to dark mode');

  constructor() {
    this.apply();
  }

  toggle(): void {
    this.dark.update(d => !d);
    localStorage.setItem('dbl.theme', this.dark() ? 'dark' : 'light');
    this.apply();
  }

  private apply(): void {
    document.documentElement.classList.toggle('dark', this.dark());
  }
}
