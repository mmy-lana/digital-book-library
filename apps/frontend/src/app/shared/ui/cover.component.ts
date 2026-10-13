import { ChangeDetectionStrategy, Component, input, signal } from '@angular/core';

/** Book cover image with a spine-colored fallback placeholder showing title initials (ui-cover). */
@Component({
  selector: 'ui-cover',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="relative w-full overflow-hidden bg-paper-sunken" [attr.aspect-ratio]="'2 / 3'">
      @if (src() && !failed()) {
        <img
          [src]="src()"
          [alt]="'Cover of ' + title()"
          loading="lazy"
          class="absolute inset-0 h-full w-full object-cover"
          (error)="failed.set(true)"
        />
      } @else {
        <div class="spine-block absolute inset-0 flex flex-col items-center justify-center gap-1" [style.--spine-base]="spineColor()">
          <span class="font-display text-2xl font-bold text-ink" aria-hidden="true">{{ initials() }}</span>
          <span class="px-2 text-center text-[0.625rem] font-medium uppercase tracking-wider text-ink-soft">{{ title() }}</span>
        </div>
      }
    </div>
  `,
  styles: `
    :host { display: block; }
    div[aspect-ratio] { aspect-ratio: 2 / 3; }
    /* Mode-aware spine tint: mixes the base hue with the raised surface so the
       placeholder text (var(--color-ink)) always passes contrast in light and dark. */
    .spine-block {
      background: color-mix(in srgb, var(--spine-base, var(--color-accent)) 22%, var(--color-paper-raised));
    }
  `,
})
export class CoverComponent {
  src = input<string | undefined>(undefined);
  title = input.required<string>();

  readonly failed = signal(false);

  private static readonly spines = ['#7A4A24', '#3E6B4F', '#A03A2C', '#2F4858', '#5C5347', '#B98A2F'];

  initials(): string {
    return this.title()
      .split(/\s+/)
      .filter(w => /[a-zA-Z0-9]/.test(w))
      .slice(0, 2)
      .map(w => w[0]!.toUpperCase())
      .join('');
  }

  spineColor(): string {
    const hash = Array.from(this.title()).reduce((acc, ch) => acc + ch.charCodeAt(0), 0);
    return CoverComponent.spines[hash % CoverComponent.spines.length];
  }
}
