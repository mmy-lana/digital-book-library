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
        <div class="spine-block absolute inset-0" [style.--spine-base]="spineColor()">
          <span class="spine-band" aria-hidden="true"></span>
          <div class="flex h-full flex-col items-center justify-center gap-2 px-3 text-center">
            <span class="monogram font-display" aria-hidden="true">{{ initials() }}</span>
            <!-- Decorative duplicate of the card title (announced once, by the h3). -->
            <span aria-hidden="true" class="line-clamp-2 px-1 text-xs font-medium uppercase leading-tight tracking-wider text-ink-soft">{{ title() }}</span>
          </div>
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
    /* A drawn spine edge and a hairline frame make the placeholder read as a
       bound book instead of a colour swatch — all CSS, no cover artwork. */
    .spine-band {
      position: absolute; inset: 0 auto 0 0; width: 0.55rem;
      background: color-mix(in srgb, var(--spine-base, var(--color-accent)) 55%, var(--color-paper-raised));
      box-shadow: inset -1px 0 0 rgb(34 29 23 / .14);
    }
    .spine-block::after {
      content: ''; position: absolute; inset: 0; pointer-events: none;
      box-shadow: inset 0 0 0 1px rgb(34 29 23 / .10);
    }
    .monogram {
      display: inline-flex; align-items: center; justify-content: center;
      width: 3.25rem; height: 3.25rem; border-radius: 999px;
      border: 1px solid color-mix(in srgb, var(--spine-base, var(--color-accent)) 45%, transparent);
      font-size: 1.375rem; font-weight: 700; color: var(--color-ink);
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
