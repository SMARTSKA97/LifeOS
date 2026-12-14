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

      <article class="pub-tile w3" appSpotlight style="--tile:#10b981">
        <div class="card-top">
          <span class="feature-icon mint"><i class="pi pi-key" aria-hidden="true"></i></span>
          <span class="status is-available">Password</span>
        </div>
        <h2 class="pub-h3">Change Password</h2>
        <p class="mb-4">Use at least 15 characters. Changing your password signs out all other active devices.</p>
        <form [formGroup]="passwordForm" (ngSubmit)="changePassword()" class="settings-form">
          <label>
            Current Password
            <input formControlName="currentPassword" type="password" autocomplete="current-password">
          </label>
          <label>
            New Password
            <input formControlName="newPassword" type="password" autocomplete="new-password" placeholder="15+ characters">
          </label>
          <button class="button button-primary" type="submit">Update password</button>
        </form>
      </article>

      <article class="pub-tile w3" appSpotlight style="--tile:#ef4444">
        <div class="card-top">
          <span class="feature-icon amber"><i class="pi pi-database" aria-hidden="true"></i></span>
          <span class="status">Privacy</span>
        </div>
        <h2 class="pub-h3">Data Export &amp; Account Deletion</h2>
        <p class="mb-4">Download your LifeOS account metadata (excluding encrypted vault secrets) or permanently delete your account.</p>
        <div class="step-actions mb-4">
          <button class="button button-secondary" type="button" (click)="exportData()">Export my data (JSON)</button>
        </div>
        <form [formGroup]="deleteForm" (ngSubmit)="deleteAccount()" class="settings-form">
          <label>
            Confirm password to permanently delete account
            <input formControlName="password" type="password" autocomplete="current-password" placeholder="Current password">
          </label>
          <button class="button button-secondary" type="submit" style="border-color:rgba(239,68,68,0.5);color:#f87171">Delete my account</button>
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

  readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: ['', [Validators.required]],
    newPassword: ['', [Validators.required, Validators.minLength(15)]]
  });

  readonly deleteForm = this.fb.nonNullable.group({
    password: ['', [Validators.required]]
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

  changePassword(): void {
    if (this.passwordForm.invalid) {
      this.error.emit('Enter your current password and a new password (15+ characters).');
      return;
    }
    this.notice.emit('');
    this.error.emit('');
    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.passwordForm.reset();
        this.notice.emit(`Password updated. Signed out ${res.otherSessionsRevoked} other device(s).`);
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not update password.')
    });
  }

  exportData(): void {
    this.notice.emit('');
    this.error.emit('');
    this.auth.exportAccountData().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: data => {
        const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `lifeos-account-export-${new Date().toISOString().slice(0, 10)}.json`;
        a.click();
        URL.revokeObjectURL(url);
        this.notice.emit('Account export downloaded.');
      },
      error: () => this.error.emit('Could not export account data.')
    });
  }

  deleteAccount(): void {
    if (this.deleteForm.invalid) {
      this.error.emit('Enter your password to confirm account deletion.');
      return;
    }
    this.notice.emit('');
    this.error.emit('');
    this.auth.deleteAccount(this.deleteForm.controls.password.value).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        window.location.href = '/';
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not delete account.')
    });
  }
}
