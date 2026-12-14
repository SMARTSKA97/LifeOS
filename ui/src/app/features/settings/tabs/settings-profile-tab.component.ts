import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type OnboardedApp, type SessionUser } from '../../../core/services/auth.service';
import { ThemeService } from '../../../core/services/theme.service';
import { DatePickerComponent } from '../../../shared/date-picker/date-picker.component';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-settings-profile-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective, DatePickerComponent],
  template: `
    <div class="pub-bento topics-bento">
      <article class="pub-tile w3" appSpotlight style="--tile:#10b981">
        <div class="card-top">
          <span class="feature-icon mint"><i class="pi pi-user" aria-hidden="true"></i></span>
          <span class="status is-available">Identity</span>
        </div>
        <h2 class="pub-h3">{{ user().name || user().userName }}</h2>
        <p class="mb-4">
          Username: <strong>{{ user().userName }}</strong>
          @if (user().email) { · {{ user().email }} }
        </p>

        <form [formGroup]="profileForm" (ngSubmit)="saveProfile()" class="settings-form">
          <label>
            Full Name
            <input formControlName="name" maxlength="100" placeholder="Your display name">
          </label>
          <div>
            <span class="block text-sm font-semibold mb-2">Date of Birth</span>
            <lifeos-date-picker
              inputId="settings-dob"
              formControlName="dateOfBirth"
              ariaLabel="Date of birth"
              placeholder="DD / MM / YYYY" />
          </div>
          <button class="button button-primary" type="submit">Update profile</button>
        </form>
      </article>

      <article class="pub-tile w3" appSpotlight style="--tile:#38bdf8">
        <div class="card-top">
          <span class="feature-icon sky"><i class="pi pi-sliders-h" aria-hidden="true"></i></span>
          <span class="status is-soon">Hub Defaults</span>
        </div>
        <h2 class="pub-h3">Global Preferences</h2>
        <p class="mb-4">Applied across your LifeOS Hub experience and default launch behavior.</p>

        <form [formGroup]="prefsForm" (ngSubmit)="savePreferences()" class="settings-form">
          <label>
            Default Theme
            <select formControlName="theme">
              <option value="system">System</option>
              <option value="light">Light</option>
              <option value="dark">Dark</option>
            </select>
          </label>
          <label>
            Default App
            <select formControlName="defaultApp">
              <option value="">LifeOS Hub (/apps)</option>
              @for (app of apps(); track app.id) {
                <option [value]="app.id">{{ app.displayName }}</option>
              }
            </select>
          </label>
          <label>
            Time Zone
            <select formControlName="timeZone">
              @for (tz of timeZones; track tz) {
                <option [value]="tz">{{ tz }}</option>
              }
            </select>
          </label>
          <label>
            Auto-Lock Timeout (minutes)
            <input formControlName="lockTimeoutMinutes" type="number" min="0" max="120">
          </label>
          <button class="button button-primary" type="submit">Save preferences</button>
        </form>
      </article>
    </div>
  `
})
export class SettingsProfileTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly theme = inject(ThemeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly timeZones: string[] = (() => {
    try {
      const supported = (Intl as unknown as { supportedValuesOf?: (k: string) => string[] }).supportedValuesOf?.('timeZone');
      if (supported && supported.length > 0) return ['UTC', ...supported.filter(z => z !== 'UTC')];
    } catch {
    }
    return ['UTC', 'Asia/Kolkata', 'America/New_York', 'America/Los_Angeles', 'Europe/London', 'Europe/Berlin', 'Asia/Singapore', 'Asia/Tokyo', 'Australia/Sydney'];
  })();

  readonly user = input.required<SessionUser>();
  readonly apps = input<OnboardedApp[]>([]);
  readonly notice = output<string>();
  readonly error = output<string>();
  readonly profileUpdated = output<string>();

  readonly profileForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    dateOfBirth: ['']
  });

  readonly prefsForm = this.fb.nonNullable.group({
    theme: ['system'],
    timeZone: ['UTC'],
    defaultApp: [''],
    lockTimeoutMinutes: [15, [Validators.min(0), Validators.max(120)]]
  });

  ngOnInit(): void {
    this.auth.getProfile().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: p => this.profileForm.patchValue({ name: p.name, dateOfBirth: p.dateOfBirth }),
      error: () => {}
    });

    this.auth.getPreferences().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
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

  saveProfile(): void {
    if (this.profileForm.invalid) return;
    this.notice.emit('');
    this.error.emit('');
    const { name, dateOfBirth } = this.profileForm.getRawValue();
    this.auth.saveProfile(name.trim(), dateOfBirth).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.profileUpdated.emit(name.trim());
        this.notice.emit('Profile updated.');
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not update profile.')
    });
  }

  savePreferences(): void {
    this.notice.emit('');
    this.error.emit('');
    const raw = this.prefsForm.getRawValue();
    this.auth.savePreferences({
      theme: raw.theme,
      timeZone: raw.timeZone,
      defaultApp: raw.defaultApp || null,
      lockTimeoutMinutes: Number(raw.lockTimeoutMinutes)
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.theme.setPreference(raw.theme);
        this.notice.emit('Global preferences saved.');
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save preferences.')
    });
  }
}
