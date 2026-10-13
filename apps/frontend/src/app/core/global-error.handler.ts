import { ErrorHandler, Injectable, inject } from '@angular/core';
import { ApiRequestError } from './api';
import { ToastService } from './toast.service';

/** Maps ApiRequestError → toast; never silent. */
@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private readonly toast = inject(ToastService);

  handleError(err: unknown): void {
    if (err instanceof ApiRequestError) {
      const prefix = err.status === 429 ? 'Slow down — ' : '';
      this.toast.error(prefix + err.message);
      console.error('[api]', err.code, err.status, err.message, err.requestId);
      return;
    }
    console.error('[unhandled]', err);
  }
}

export const provideGlobalErrorHandler = () => ({ provide: ErrorHandler, useClass: GlobalErrorHandler });
