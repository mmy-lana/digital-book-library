import { Injectable, signal } from '@angular/core';

export interface Toast {
  id: string;
  tone: 'success' | 'error' | 'info';
  message: string;
  ttlMs: number;
}

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly _toasts = signal<Toast[]>([]);
  readonly toasts = this._toasts.asReadonly();

  show(message: string, tone: Toast['tone'] = 'info', ttlMs = 4500): void {
    const toast: Toast = { id: crypto.randomUUID(), tone, message, ttlMs };
    this._toasts.update(list => [...list, toast]);
    setTimeout(() => this.dismiss(toast.id), ttlMs);
  }

  error(message: string): void {
    this.show(message, 'error');
  }

  success(message: string): void {
    this.show(message, 'success');
  }

  dismiss(id: string): void {
    this._toasts.update(list => list.filter(t => t.id !== id));
  }
}
