import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  AuthService,
  type MaskedAppConfigItem,
  type SessionUser,
  type TwoFactorSetupInfo,
  type UserSessionInfo
} from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './settings.component.html'
})
export class SettingsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly user = signal<SessionUser | null>(null);
  readonly healthConfigs = signal<MaskedAppConfigItem[]>([]);
  readonly sessions = signal<UserSessionInfo[]>([]);
  readonly twoFactor = signal<TwoFactorSetupInfo | null>(null);
  readonly recoveryCodes = signal<string[]>([]);
  readonly hasPasscode = signal(false);

  readonly saving = signal(false);
  readonly message = signal('');
  readonly errorMessage = signal('');

  readonly healthForm = this.fb.nonNullable.group({
    athleteId: ['', [Validators.maxLength(64)]],
    apiKey: ['', [Validators.maxLength(512)]]
  });

  readonly prefsForm = this.fb.nonNullable.group({
    theme: ['system'],
    timeZone: ['UTC'],
    defaultApp: [''],
    lockTimeoutMinutes: [15, [Validators.min(0), Validators.max(120)]]
  });

  readonly twoFactorForm = this.fb.nonNullable.group({
    code: ['', [Validators.required]]
  });

  readonly passcodeForm = this.fb.nonNullable.group({
    passcode: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]]
  });

  ngOnInit(): void {
    this.loadAll();
  }

  private loadAll(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: session => {
          this.user.set(session);
          this.hasPasscode.set(!!session.hasPasscode);
          this.loading.set(false);
          if (!session.isLocked) {
            this.loadHealthConfigs();
            this.loadSessions();
            this.loadTwoFactor();
            this.loadPreferences();
          }
        },
        error: () => {
          this.user.set(null);
          this.loading.set(false);
        }
      });
  }

  private loadHealthConfigs(): void {
    this.auth
      .getAppConfig('healthos')
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.healthConfigs.set(res.items), error: () => {} });
  }

  private loadSessions(): void {
    this.auth
      .getSessions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.sessions.set(res.sessions), error: () => {} });
  }

  private loadTwoFactor(): void {
    this.auth
      .getTwoFactorInfo()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: info => this.twoFactor.set(info), error: () => {} });
  }

  private loadPreferences(): void {
    this.auth
      .getPreferences()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: prefs =>
          this.prefsForm.patchValue({
            theme: prefs.theme,
            timeZone: prefs.timeZone,
            defaultApp: prefs.defaultApp ?? '',
            lockTimeoutMinutes: prefs.lockTimeoutMinutes
          }),
        error: () => {}
      });
  }

  maskedValue(key: string): string | null {
    return this.healthConfigs().find(item => item.key === key)?.maskedValue ?? null;
  }

  savePreferences(): void {
    this.message.set('');
    this.errorMessage.set('');
    const raw = this.prefsForm.getRawValue();
    this.auth
      .savePreferences({
        theme: raw.theme,
        timeZone: raw.timeZone,
        defaultApp: raw.defaultApp || null,
        lockTimeoutMinutes: Number(raw.lockTimeoutMinutes)
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.message.set('Global preferences saved.'),
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not save preferences.')
      });
  }

  enableTwoFactor(): void {
    if (this.twoFactorForm.invalid) return;
    this.message.set('');
    this.errorMessage.set('');
    this.auth
      .enableTwoFactor(this.twoFactorForm.controls.code.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.recoveryCodes.set(res.recoveryCodes);
          this.twoFactorForm.reset();
          this.message.set('Two-factor authentication enabled. Save your recovery codes below.');
          this.loadTwoFactor();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Invalid authenticator code.')
      });
  }

  disableTwoFactor(): void {
    if (this.twoFactorForm.invalid) return;
    this.message.set('');
    this.errorMessage.set('');
    this.auth
      .disableTwoFactor(this.twoFactorForm.controls.code.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.twoFactorForm.reset();
          this.recoveryCodes.set([]);
          this.message.set('Two-factor authentication disabled.');
          this.loadTwoFactor();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not disable 2FA.')
      });
  }

  savePasscode(): void {
    if (this.passcodeForm.invalid) {
      this.errorMessage.set('Passcode must be exactly 6 digits.');
      return;
    }
    this.message.set('');
    this.errorMessage.set('');
    this.auth
      .setPasscode(this.passcodeForm.controls.passcode.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.hasPasscode.set(true);
          this.passcodeForm.reset();
          this.message.set('Screen-lock passcode saved.');
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not save passcode.')
      });
  }

  lockNow(): void {
    this.auth
      .lockSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => location.reload(),
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Set a 6-digit passcode first.')
      });
  }

  revokeSession(sessionId: string): void {
    this.auth
      .revokeSession(sessionId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Device session revoked.');
          this.loadSessions();
        }
      });
  }

  revokeOthers(): void {
    this.auth
      .revokeOtherSessions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.message.set(`Signed out ${res.revoked} other device(s).`);
          this.loadSessions();
        }
      });
  }

  saveHealthOs(): void {
    if (this.saving()) return;
    const { athleteId, apiKey } = this.healthForm.getRawValue();
    if (!athleteId.trim() && !apiKey.trim()) {
      this.errorMessage.set('Enter an Athlete ID or Intervals.icu API key to save.');
      return;
    }

    this.saving.set(true);
    this.message.set('');
    this.errorMessage.set('');

    const tasks: Array<Promise<unknown>> = [];
    if (athleteId.trim()) {
      tasks.push(
        new Promise((resolve, reject) =>
          this.auth
            .saveAppConfig('healthos', 'intervals_icu_athlete_id', athleteId.trim())
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({ next: resolve, error: reject })
        )
      );
    }
    if (apiKey.trim()) {
      tasks.push(
        new Promise((resolve, reject) =>
          this.auth
            .saveAppConfig('healthos', 'intervals_icu_api_key', apiKey.trim())
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({ next: resolve, error: reject })
        )
      );
    }

    Promise.all(tasks)
      .then(() => {
        this.saving.set(false);
        this.healthForm.reset();
        this.message.set('HealthOS credentials encrypted and saved in LifeOS.');
        this.loadHealthConfigs();
      })
      .catch((error: HttpErrorResponse) => {
        this.saving.set(false);
        this.errorMessage.set(error.error?.error || 'Could not save settings.');
      });
  }

  removeConfig(key: string): void {
    this.auth
      .deleteAppConfig('healthos', key)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Setting removed.');
          this.loadHealthConfigs();
        },
        error: () => this.errorMessage.set('Could not remove setting.')
      });
  }
}
