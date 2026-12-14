import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type TwoFactorSetupInfo } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-settings-security-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective],
  template: `
    <div class="pub-bento topics-bento">
      <article class="pub-tile w3" appSpotlight style="--tile:#818cf8">
        <div class="card-top">
          <span class="feature-icon violet"><i class="pi pi-shield" aria-hidden="true"></i></span>
          <span class="status" [class.is-available]="twoFactor()?.isEnabled">
            {{ twoFactor()?.isEnabled ? '2FA Enabled' : '2FA Off' }}
          </span>
        </div>
        <h2 class="pub-h3">Authenticator App (TOTP)</h2>
        @if (twoFactor(); as tf) {
          @if (!tf.isEnabled) {
            <p>Add this setup key to your authenticator app, then enter the 6-digit code to enable 2FA:</p>
            <code class="totp-key">{{ tf.sharedKey }}</code>
            <form [formGroup]="twoFactorForm" (ngSubmit)="enableTwoFactor()" class="settings-form">
              <label>
                6-digit verification code
                <input formControlName="code" inputmode="numeric" maxlength="6" placeholder="000000">
              </label>
              <button class="button button-primary" type="submit">Enable 2FA</button>
            </form>
          } @else {
            <p>Two-factor authentication is active. Recovery codes remaining: <strong>{{ tf.recoveryCodesRemaining }}</strong>.</p>
            <form [formGroup]="twoFactorForm" (ngSubmit)="disableTwoFactor()" class="settings-form">
              <label>
                Enter TOTP or recovery code to disable
                <input formControlName="code" placeholder="Verification code">
              </label>
              <button class="button button-secondary" type="submit">Disable 2FA</button>
            </form>
          }
        }
        @if (recoveryCodes().length > 0) {
          <div class="recovery-box">
            <strong>Save these recovery codes:</strong>
            <div class="recovery-grid">
              @for (code of recoveryCodes(); track code) {
                <code>{{ code }}</code>
              }
            </div>
          </div>
        }
      </article>

      <article class="pub-tile w3" appSpotlight style="--tile:#f59e0b">
        <div class="card-top">
          <span class="feature-icon amber"><i class="pi pi-lock" aria-hidden="true"></i></span>
          <span class="status" [class.is-available]="hasPasscode()">
            {{ hasPasscode() ? 'Passcode Set' : 'Not Set' }}
          </span>
        </div>
        <h2 class="pub-h3">Server-Enforced Screen Lock</h2>
        <p class="mb-4">Locking marks your server session as <code>423 Locked</code>—it cannot be bypassed from DevTools.</p>
        <form [formGroup]="passcodeForm" (ngSubmit)="savePasscode()" class="settings-form">
          <label>
            6-digit Passcode
            <input formControlName="passcode" type="password" inputmode="numeric" maxlength="6" placeholder="••••••">
          </label>
          <div class="step-actions">
            @if (hasPasscode()) {
              <button class="button button-secondary" type="button" (click)="lockNow()">Lock screen now</button>
            }
            <button class="button button-primary" type="submit">Save passcode</button>
          </div>
        </form>
      </article>
    </div>
  `
})
export class SettingsSecurityTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly initialHasPasscode = input(false);
  readonly notice = output<string>();
  readonly error = output<string>();

  readonly twoFactor = signal<TwoFactorSetupInfo | null>(null);
  readonly recoveryCodes = signal<string[]>([]);
  readonly hasPasscode = signal(false);

  readonly twoFactorForm = this.fb.nonNullable.group({
    code: ['', [Validators.required]]
  });

  readonly passcodeForm = this.fb.nonNullable.group({
    passcode: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]]
  });

  ngOnInit(): void {
    this.hasPasscode.set(this.initialHasPasscode());
    this.loadTwoFactor();
  }

  private loadTwoFactor(): void {
    this.auth.getTwoFactorInfo().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: info => this.twoFactor.set(info),
      error: () => {}
    });
  }

  enableTwoFactor(): void {
    if (this.twoFactorForm.invalid) return;
    this.notice.emit('');
    this.error.emit('');
    this.auth.enableTwoFactor(this.twoFactorForm.controls.code.value.trim()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.recoveryCodes.set(res.recoveryCodes);
        this.twoFactorForm.reset();
        this.notice.emit('Two-factor authentication enabled. Save your recovery codes below.');
        this.loadTwoFactor();
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Invalid authenticator code.')
    });
  }

  disableTwoFactor(): void {
    if (this.twoFactorForm.invalid) return;
    this.notice.emit('');
    this.error.emit('');
    this.auth.disableTwoFactor(this.twoFactorForm.controls.code.value.trim()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.twoFactorForm.reset();
        this.recoveryCodes.set([]);
        this.notice.emit('Two-factor authentication disabled.');
        this.loadTwoFactor();
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not disable 2FA.')
    });
  }

  savePasscode(): void {
    if (this.passcodeForm.invalid) {
      this.error.emit('Passcode must be exactly 6 digits.');
      return;
    }
    this.notice.emit('');
    this.error.emit('');
    this.auth.setPasscode(this.passcodeForm.controls.passcode.value.trim()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.hasPasscode.set(true);
        this.passcodeForm.reset();
        this.notice.emit('Screen-lock passcode saved.');
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save passcode.')
    });
  }

  lockNow(): void {
    this.auth.lockSession().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => location.reload(),
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Set a 6-digit passcode first.')
    });
  }
}
