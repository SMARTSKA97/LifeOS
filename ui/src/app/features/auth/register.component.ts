import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  AsyncValidatorFn,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap, timer } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { DatePickerComponent } from '../../shared/date-picker/date-picker.component';
import { AuthShellComponent } from './auth-shell/auth-shell.component';

const DRAFT_KEY = 'lifeos_register_draft';

@Component({
  selector: 'lifeos-register',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, AuthShellComponent, DatePickerComponent],
  templateUrl: './register.component.html'
})
export class RegisterComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '';
  readonly step = signal<1 | 2 | 3 | 4>(1);
  readonly submitting = signal(false);
  readonly verifying = signal(false);
  readonly errorMessage = signal('');
  readonly statusMessage = signal('');
  readonly showPassword = signal(false);
  readonly resendCountdown = signal(0);
  private countdownId: ReturnType<typeof setInterval> | null = null;

  readonly steps = [
    { id: 1 as const, label: 'Basic' },
    { id: 2 as const, label: 'Account' },
    { id: 3 as const, label: 'Security' },
    { id: 4 as const, label: 'Verify' }
  ];

  readonly progressWidth = computed(() => `${((this.step() - 1) / 3) * 100}%`);

  readonly form = this.fb.nonNullable.group(
    {
      name: ['', [Validators.required, Validators.maxLength(100)]],
      dateOfBirth: ['', [Validators.required]],
      email: ['', [Validators.required, Validators.email, Validators.maxLength(254)], [this.emailAvailableValidator()]],
      userName: [
        '',
        [Validators.required, Validators.minLength(3), Validators.maxLength(32), Validators.pattern(/^[A-Za-z0-9._-]+$/)],
        [this.usernameAvailableValidator()]
      ],
      password: ['', [Validators.required, Validators.minLength(15), Validators.maxLength(128)]],
      confirmation: ['', [Validators.required]]
    },
    { validators: RegisterComponent.passwordsMatch }
  );

  readonly otpControl = this.fb.nonNullable.control('', [Validators.required, Validators.pattern(/^\d{6}$/)]);

  constructor() {
    this.destroyRef.onDestroy(() => this.stopResendTimer());
  }

  ngOnInit(): void {
    this.restoreDraft();
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.saveDraft());
  }

  private static passwordsMatch(control: AbstractControl): ValidationErrors | null {
    const password = control.get('password')?.value;
    const confirmation = control.get('confirmation')?.value;
    return password && confirmation && password !== confirmation ? { mismatch: true } : null;
  }

  private emailAvailableValidator(): AsyncValidatorFn {
    return control => {
      const value = String(control.value ?? '').trim();
      if (!value || control.errors) return of(null);
      return timer(300).pipe(
        switchMap(() => this.auth.checkEmail(value)),
        map(res => (res.available ? null : { taken: true })),
        catchError(() => of(null))
      );
    };
  }

  private usernameAvailableValidator(): AsyncValidatorFn {
    return control => {
      const value = String(control.value ?? '').trim();
      if (!value || control.errors) return of(null);
      return timer(300).pipe(
        switchMap(() => this.auth.checkUsername(value)),
        map(res => (res.available ? null : { taken: true })),
        catchError(() => of(null))
      );
    };
  }

  nextFromBasic(): void {
    this.errorMessage.set('');
    this.form.controls.name.markAsTouched();
    this.form.controls.dateOfBirth.markAsTouched();
    if (this.form.controls.name.valid && this.form.controls.dateOfBirth.valid) {
      this.step.set(2);
      this.saveDraft();
    }
  }

  nextFromAccount(): void {
    this.errorMessage.set('');
    this.form.controls.email.markAsTouched();
    this.form.controls.userName.markAsTouched();
    if (this.form.controls.email.valid && this.form.controls.userName.valid) {
      this.step.set(3);
      this.saveDraft();
    }
  }

  passwordLength(): number {
    return this.form.controls.password.value.length;
  }

  initiate(): void {
    if (this.submitting()) return;
    this.errorMessage.set('');
    this.form.controls.password.markAsTouched();
    this.form.controls.confirmation.markAsTouched();

    if (this.form.controls.password.hasError('minlength')) {
      this.errorMessage.set('Use a password of at least 15 characters.');
      return;
    }
    if (this.form.hasError('mismatch')) {
      this.errorMessage.set('The passwords do not match.');
      return;
    }
    if (this.form.controls.password.invalid || this.form.controls.confirmation.invalid) {
      this.errorMessage.set('Enter and confirm your password.');
      return;
    }

    const raw = this.form.getRawValue();
    this.submitting.set(true);

    this.auth
      .initiateRegistration({
        name: raw.name.trim(),
        dateOfBirth: raw.dateOfBirth,
        email: raw.email.trim(),
        userName: raw.userName.trim(),
        password: raw.password,
        confirmation: raw.confirmation
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.submitting.set(false);
          this.statusMessage.set(res.message);
          this.step.set(4);
          this.saveDraft();
          this.startResendTimer();
        },
        error: (error: HttpErrorResponse) => {
          this.submitting.set(false);
          if (error.status === 0 || error.status === 502 || error.status === 504) {
            this.errorMessage.set('Cannot reach LifeOS Identity API (port 5151). Make sure the backend is running.');
            return;
          }
          const bodyError =
            error.error?.error ||
            error.error?.detail ||
            error.error?.title ||
            (typeof error.error === 'string' && error.error.trim().length > 0 && error.error.trim().length < 240
              ? error.error.trim()
              : '');
          const urlPath = error.url ? ` (${error.url.replace(/^https?:\/\/[^/]+/, '')})` : '';
          this.errorMessage.set(
            bodyError || `Could not start registration (HTTP ${error.status}${urlPath}). Check your details and try again.`
          );
        }
      });
  }

  verifyOtp(): void {
    if (this.verifying()) return;
    this.errorMessage.set('');
    this.otpControl.markAsTouched();
    if (this.otpControl.invalid) {
      this.errorMessage.set('Enter the 6-digit verification code sent to your email.');
      return;
    }

    const email = this.form.controls.email.value.trim();
    this.verifying.set(true);

    this.auth
      .verifyRegistration(email, this.otpControl.value.trim(), this.returnUrl)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.clearDraft();
          location.replace(res.returnUrl);
        },
        error: (error: HttpErrorResponse) => {
          this.verifying.set(false);
          this.errorMessage.set(error.error?.error || 'Invalid or expired verification code.');
        }
      });
  }

  resendCode(): void {
    if (this.resendCountdown() > 0 || this.submitting()) return;
    this.initiate();
  }

  private startResendTimer(): void {
    this.stopResendTimer();
    this.resendCountdown.set(45);
    this.countdownId = setInterval(() => {
      const current = this.resendCountdown();
      if (current <= 1) {
        this.stopResendTimer();
      } else {
        this.resendCountdown.set(current - 1);
      }
    }, 1000);
  }

  private stopResendTimer(): void {
    if (this.countdownId !== null) {
      clearInterval(this.countdownId);
      this.countdownId = null;
    }
    this.resendCountdown.set(0);
  }

  private saveDraft(): void {
    try {
      const raw = this.form.getRawValue();
      sessionStorage.setItem(
        DRAFT_KEY,
        JSON.stringify({
          name: raw.name,
          dateOfBirth: raw.dateOfBirth,
          email: raw.email,
          userName: raw.userName,
          step: this.step()
        })
      );
    } catch {
      // Ignore storage errors.
    }
  }

  private restoreDraft(): void {
    try {
      const saved = sessionStorage.getItem(DRAFT_KEY);
      if (!saved) return;
      const draft = JSON.parse(saved) as Partial<{
        name: string;
        dateOfBirth: string;
        email: string;
        userName: string;
        step: 1 | 2 | 3 | 4;
      }>;
      this.form.patchValue(
        {
          name: draft.name ?? '',
          dateOfBirth: draft.dateOfBirth ?? '',
          email: draft.email ?? '',
          userName: draft.userName ?? ''
        },
        { emitEvent: false }
      );
      if (draft.step === 2) {
        this.step.set(2);
      }
    } catch {
      // Ignore malformed draft.
    }
  }

  private clearDraft(): void {
    try {
      sessionStorage.removeItem(DRAFT_KEY);
    } catch {
      // Ignore storage errors.
    }
  }
}
