import { Component, inject, isDevMode, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ApiClient } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { ToastService } from '../../core/toast.service';
import { ButtonComponent } from '../../shared/ui';
import type { AuthResponseDto } from '@db/shared';

/** Sign-in page (dev accounts seeded per specs/01 §6). */
@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: [FormsModule, ButtonComponent],
  template: `
    <div class="mx-auto mt-10 max-w-sm rounded-card bg-paper-raised p-6 shadow-book">
      <h1 class="font-display text-2xl font-semibold text-ink">Sign in</h1>
      <form (ngSubmit)="submit()" class="mt-4 flex flex-col gap-3">
        <label class="text-sm font-medium text-ink" for="email">Email</label>
        <input id="email" type="email" required autocomplete="email"
          class="min-h-[44px] rounded-control border border-line bg-paper-raised px-3 text-ink"
          [(ngModel)]="email" name="email" placeholder="reader@library.test" />
        <label class="text-sm font-medium text-ink" for="password">Password</label>
        <input id="password" type="password" required autocomplete="current-password"
          class="min-h-[44px] rounded-control border border-line bg-paper-raised px-3 text-ink"
          [(ngModel)]="password" name="password" />
        @if (error(); as err) { <p class="text-sm text-spine-red" role="alert">{{ err }}</p> }
        <ui-button type="submit" [loading]="busy()">Sign in</ui-button>
      </form>
      <!-- Demo credentials are a local-development convenience only: a production
           build hides the hint and leaves the form empty. -->
      @if (showDemoAccounts) {
        <p class="mt-4 text-xs text-ink-faint">Demo accounts: reader&#64;library.test / Reader#Library2026 · admin&#64;library.test / Admin#Library2026</p>
      }
    </div>
  `,
})
export class LoginPageComponent {
  private readonly api = inject(ApiClient);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  /** True only in development builds (`ng serve` / unoptimized build). */
  readonly showDemoAccounts = isDevMode();
  readonly email = signal(this.showDemoAccounts ? 'reader@library.test' : '');
  readonly password = signal(this.showDemoAccounts ? 'Reader#Library2026' : '');
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  async submit(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const { data } = await this.api.post<AuthResponseDto>('/api/auth/login', {
        email: this.email(), password: this.password(),
      });
      this.auth.setSession(data.accessToken, data.user);
      this.toast.success(`Welcome back, ${data.user.displayName}!`);
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '/';
      void this.router.navigateByUrl(returnUrl);
    } catch (err) {
      this.error.set((err as Error).message || 'Sign-in failed.');
    } finally {
      this.busy.set(false);
    }
  }
}
