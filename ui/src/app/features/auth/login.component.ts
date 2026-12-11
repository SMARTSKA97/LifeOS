import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { AuthShellComponent } from './auth-shell/auth-shell.component';

@Component({
  selector: 'lifeos-login',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, AuthShellComponent],
  templateUrl: './login.component.html'
})
export class LoginComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '';
  readonly formReady = signal(false);
  readonly formUnavailable = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');
  readonly showPassword = signal(false);
  readonly needsTwoFactor = signal(false);
  readonly useRecoveryCode = signal(false);

  readonly form = this.fb.nonNullable.group({
    identifier: ['', [Validators.required]],
    password: ['', [Validators.required]]
  });

  readonly twoFactorForm = this.fb.nonNullable.group({
    code: ['', [Validators.required]]
  });

  ngOnInit(): void {
    this.auth
      .getFormToken()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.formReady.set(true),
        error: () => this.formUnavailable.set(true)
      });
  }

  submit(): void {
    if (this.submitting()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { identifier, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.errorMessage.set('');

    this.auth
      .signIn(identifier, password, this.returnUrl)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => {
          if (result.requiresTwoFactor) {
            this.submitting.set(false);
            this.needsTwoFactor.set(true);
            return;
          }
          if (result.returnUrl) {
            location.replace(result.returnUrl);
          }
        },
        error: (error: HttpErrorResponse) => {
          this.form.controls.password.reset();
          this.submitting.set(false);
          if (error.status === 429) {
            this.errorMessage.set('Too many attempts. Wait a minute and try again.');
          } else if (error.status === 401) {
            this.errorMessage.set('Sign-in failed. Check your credentials and try again.');
          } else {
            this.errorMessage.set(error.error?.error || 'The sign-in request could not be completed. Try again.');
          }
        }
      });
  }

  submitTwoFactor(): void {
    if (this.submitting()) return;
    if (this.twoFactorForm.invalid) {
      this.twoFactorForm.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set('');

    this.auth
      .signInTwoFactor(this.twoFactorForm.controls.code.value.trim(), this.useRecoveryCode(), this.returnUrl)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => location.replace(result.returnUrl),
        error: (error: HttpErrorResponse) => {
          this.submitting.set(false);
          this.twoFactorForm.controls.code.reset();
          this.errorMessage.set(
            error.status === 429
              ? 'Too many attempts. Wait a minute and try again.'
              : 'Invalid authenticator or recovery code.'
          );
        }
      });
  }
}
