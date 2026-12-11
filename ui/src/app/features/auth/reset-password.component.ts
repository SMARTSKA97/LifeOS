import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { AuthShellComponent } from './auth-shell/auth-shell.component';

@Component({
  selector: 'lifeos-reset-password',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, AuthShellComponent],
  templateUrl: './reset-password.component.html'
})
export class ResetPasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '';
  readonly step = signal<'verify' | 'reset' | 'done'>('verify');
  readonly submitting = signal(false);
  readonly errorMessage = signal('');
  readonly showPassword = signal(false);

  readonly verifyForm = this.fb.nonNullable.group({
    email: [this.route.snapshot.queryParamMap.get('email') ?? '', [Validators.required, Validators.email]],
    otp: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]]
  });

  readonly passwordForm = this.fb.nonNullable.group(
    {
      newPassword: ['', [Validators.required, Validators.minLength(15), Validators.maxLength(128)]],
      confirmation: ['', [Validators.required]]
    },
    { validators: ResetPasswordComponent.passwordsMatch }
  );

  private static passwordsMatch(control: AbstractControl): ValidationErrors | null {
    const password = control.get('newPassword')?.value;
    const confirmation = control.get('confirmation')?.value;
    return password && confirmation && password !== confirmation ? { mismatch: true } : null;
  }

  verifyCode(): void {
    if (this.submitting()) return;
    if (this.verifyForm.invalid) {
      this.verifyForm.markAllAsTouched();
      return;
    }

    const { email, otp } = this.verifyForm.getRawValue();
    this.submitting.set(true);
    this.errorMessage.set('');

    this.auth
      .verifyResetOtp(email.trim(), otp.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.step.set('reset');
        },
        error: (error: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(error.error?.error || 'Invalid or expired verification code.');
        }
      });
  }

  submitReset(): void {
    if (this.submitting()) return;
    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      if (this.passwordForm.hasError('mismatch')) {
        this.errorMessage.set('The passwords do not match.');
      }
      return;
    }

    const { email, otp } = this.verifyForm.getRawValue();
    const { newPassword, confirmation } = this.passwordForm.getRawValue();
    this.submitting.set(true);
    this.errorMessage.set('');

    this.auth
      .resetPassword(email.trim(), otp.trim(), newPassword, confirmation)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.step.set('done');
        },
        error: (error: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(error.error?.error || 'Could not reset password. Try again.');
        }
      });
  }
}
