import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../../core/services/auth.service';

@Component({
  selector: 'lifeos-lock-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  templateUrl: './lock-screen.component.html'
})
export class LockScreenComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly unlocked = output<void>();
  readonly submitting = signal(false);
  readonly errorMessage = signal('');

  readonly form = this.fb.nonNullable.group({
    passcode: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]]
  });

  unlock(): void {
    if (this.submitting()) return;
    if (this.form.invalid) {
      this.errorMessage.set('Enter your 6-digit passcode.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set('');

    this.auth
      .unlockSession(this.form.controls.passcode.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.form.reset();
          this.unlocked.emit();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.form.reset();
          this.errorMessage.set(err.error?.error || 'Incorrect passcode.');
        }
      });
  }

  signOut(): void {
    this.auth
      .logout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: () => location.replace('/login'), error: () => location.replace('/login') });
  }
}
