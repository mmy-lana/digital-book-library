import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class LoadingService {
  private readonly pending = signal(0);
  readonly active = this.pending.asReadonly();

  begin(url: string): void {
    this.pending.update(n => n + 1);
  }

  end(url: string): void {
    this.pending.update(n => Math.max(0, n - 1));
  }
}
