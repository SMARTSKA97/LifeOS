import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type AdminOnboardedApp } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin-apps-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#10b981">
      <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div>
          <h2 class="pub-h3">Connected Applications ({{ apps().length }})</h2>
          <p class="text-sm text-[var(--muted)]">Onboard apps and sync OpenIddict clients live without restarting.</p>
        </div>
        <button class="button button-primary" type="button" (click)="openNew()">
          <i class="pi pi-plus text-xs" aria-hidden="true"></i> Add Application
        </button>
      </div>

      <div class="sessions-list">
        @for (a of pagedApps(); track a.id) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ a.displayName }} ({{ a.id }})</b>
              <small>{{ a.status }} · {{ a.isEnabled ? 'Enabled' : 'Disabled' }} · {{ a.launchUrl }}</small>
            </span>
            <button class="button button-secondary" type="button" (click)="openEdit(a)">Edit</button>
            <button class="button button-secondary" type="button" (click)="remove(a.id)">Delete</button>
          </div>
        }
      </div>

      @if (totalPages() > 1) {
        <div class="flex items-center justify-between mt-4 text-xs text-[var(--muted)]">
          <span>Page {{ page() }} of {{ totalPages() }}</span>
          <div class="flex gap-2">
            <button class="button button-secondary" type="button" [disabled]="page() <= 1" (click)="page.set(page() - 1)">Prev</button>
            <button class="button button-secondary" type="button" [disabled]="page() >= totalPages()" (click)="page.set(page() + 1)">Next</button>
          </div>
        </div>
      }
    </article>

    @if (modalOpen()) {
      <div class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm" (click)="closeModal()">
        <div role="dialog" aria-modal="true"
          class="w-full max-w-2xl max-h-[90vh] overflow-y-auto rounded-2xl border border-[var(--line)] bg-[var(--surface)] p-6 shadow-2xl"
          (click)="$event.stopPropagation()">
          <div class="flex items-center justify-between gap-4 pb-3 mb-4 border-b border-[var(--line)]">
            <h3 class="text-lg font-bold text-[var(--text)]">{{ modalTitle() }}</h3>
            <button type="button" (click)="closeModal()" aria-label="Close modal" class="p-1.5 rounded-lg text-[var(--muted)] hover:text-[var(--text)] cursor-pointer">
              <i class="pi pi-times" aria-hidden="true"></i>
            </button>
          </div>

          <form [formGroup]="form" (ngSubmit)="save()" class="settings-form" style="grid-template-columns:repeat(auto-fit,minmax(200px,1fr))">
            <label>App ID <input formControlName="id" placeholder="e.g. healthos"></label>
            <label>Display Name <input formControlName="displayName" placeholder="e.g. HealthOS"></label>
            <label>Category <input formControlName="category" placeholder="Finance / Health"></label>
            <label>Status
              <select formControlName="status">
                <option value="Available">Available</option>
                <option value="Coming Soon">Coming Soon</option>
                <option value="Exploring">Exploring</option>
              </select>
            </label>
            <div style="grid-column:1 / -1">
              <div class="flex items-center justify-between gap-2" style="margin-bottom:6px">
                <span style="font-size:13px;font-weight:600">Application Icon</span>
                <span class="badge flex items-center gap-1">
                  <i class="pi" [class]="form.controls.icon.value" aria-hidden="true"></i>
                  <span>{{ form.controls.icon.value }}</span>
                </span>
              </div>
              <div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(40px,1fr));gap:6px;margin-bottom:8px">
                @for (iconName of availableIcons; track iconName) {
                  <button
                    type="button"
                    class="button button-secondary"
                    style="padding:8px;justify-content:center;border-radius:10px"
                    [style.border-color]="form.controls.icon.value === iconName ? 'var(--accent, #22c55e)' : null"
                    [style.background]="form.controls.icon.value === iconName ? 'rgba(34,197,94,0.14)' : null"
                    [attr.title]="iconName"
                    [attr.aria-label]="'Select icon ' + iconName"
                    (click)="selectIcon(iconName)">
                    <i class="pi" [class]="iconName" aria-hidden="true"></i>
                  </button>
                }
              </div>
              <input formControlName="icon" placeholder="pi-heart (or any PrimeIcon class)">
            </div>
            <label>Tone
              <select formControlName="tone">
                <option value="mint">mint</option>
                <option value="sky">sky</option>
                <option value="violet">violet</option>
                <option value="amber">amber</option>
              </select>
            </label>
            <label>Sort Order <input formControlName="sortOrder" type="number"></label>
            <label>OIDC Client Secret <input formControlName="clientSecret" type="password" placeholder="Leave blank to keep existing"></label>
            <label style="grid-column:1 / -1">Launch URL <input formControlName="launchUrl" placeholder="https://.../api/sso/login?returnUrl=%2Fapp%2Fdashboard"></label>
            <label style="grid-column:1 / -1">Description <input formControlName="description"></label>
            <label style="grid-column:1 / -1">Redirect URIs (comma-separated) <input formControlName="redirectUrisCsv" placeholder="http://localhost:4200/signin-lifeos"></label>
            <label style="grid-column:1 / -1">Post-Logout URIs (comma-separated) <input formControlName="postLogoutRedirectUrisCsv" placeholder="http://localhost:4300/apps"></label>
            <label style="grid-column:1 / -1">Vault Config Keys (key:secret|plain, comma-separated) <input formControlName="configKeysCsv" placeholder="intervals_icu_api_key:secret, intervals_icu_athlete_id:plain"></label>
            <label class="checkbox-row"><input type="checkbox" formControlName="isEnabled"> Enabled in My Apps</label>
            <div class="flex justify-end gap-2" style="grid-column:1 / -1">
              <button class="button button-secondary" type="button" (click)="closeModal()">Cancel</button>
              <button class="button button-primary" type="submit">Save &amp; Sync Application</button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class AdminAppsTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly notice = output<string>();
  readonly error = output<string>();

  readonly apps = signal<AdminOnboardedApp[]>([]);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly modalOpen = signal(false);
  readonly modalTitle = signal('Add Application');
  readonly availableIcons = [
    'pi-wallet', 'pi-heart', 'pi-compass', 'pi-comments', 'pi-chart-line',
    'pi-calendar', 'pi-bolt', 'pi-shield', 'pi-cog', 'pi-globe',
    'pi-book', 'pi-briefcase', 'pi-sparkles', 'pi-star', 'pi-users',
    'pi-home', 'pi-bell', 'pi-cloud', 'pi-database', 'pi-lock',
    'pi-box', 'pi-credit-card', 'pi-send', 'pi-sliders-h'
  ];

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.apps().length / this.pageSize)));
  readonly pagedApps = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.apps().slice(start, start + this.pageSize);
  });

  readonly form = this.fb.nonNullable.group({
    id: ['', [Validators.required, Validators.pattern(/^[a-z0-9_-]{2,64}$/)]],
    clientId: [''],
    clientSecret: [''],
    displayName: ['', [Validators.required, Validators.minLength(2)]],
    description: [''],
    category: ['App', [Validators.required]],
    icon: ['pi-box', [Validators.required]],
    tone: ['mint', [Validators.required]],
    status: ['Available', [Validators.required]],
    launchUrl: ['/', [Validators.required]],
    settingsRoute: [''],
    backChannelLogoutUri: [''],
    redirectUrisCsv: [''],
    postLogoutRedirectUrisCsv: [''],
    configKeysCsv: [''],
    isEnabled: [true],
    sortOrder: [10]
  });

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.auth.getAdminApps().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.apps.set(res.apps),
      error: () => {}
    });
  }

  selectIcon(iconName: string): void {
    this.form.controls.icon.setValue(iconName);
  }

  openNew(): void {
    this.form.reset({
      id: '',
      clientId: '',
      clientSecret: '',
      displayName: '',
      description: '',
      category: 'App',
      icon: 'pi-box',
      tone: 'mint',
      status: 'Available',
      launchUrl: '/',
      settingsRoute: '',
      backChannelLogoutUri: '',
      redirectUrisCsv: '',
      postLogoutRedirectUrisCsv: '',
      configKeysCsv: '',
      isEnabled: true,
      sortOrder: 10
    });
    this.modalTitle.set('Add Application');
    this.modalOpen.set(true);
  }

  openEdit(a: AdminOnboardedApp): void {
    const configKeysCsv = Object.entries(a.configKeys ?? {})
      .map(([k, secret]) => `${k}:${secret ? 'secret' : 'plain'}`)
      .join(', ');
    this.form.patchValue({
      id: a.id,
      clientId: a.clientId,
      clientSecret: '',
      displayName: a.displayName,
      description: a.description,
      category: a.category,
      icon: a.icon,
      tone: a.tone,
      status: a.status,
      launchUrl: a.launchUrl,
      settingsRoute: a.settingsRoute ?? '',
      backChannelLogoutUri: a.backChannelLogoutUri ?? '',
      redirectUrisCsv: a.redirectUris.join(', '),
      postLogoutRedirectUrisCsv: a.postLogoutRedirectUris.join(', '),
      configKeysCsv,
      isEnabled: a.isEnabled,
      sortOrder: a.sortOrder
    });
    this.modalTitle.set(`Edit ${a.displayName}`);
    this.modalOpen.set(true);
  }

  closeModal(): void {
    this.modalOpen.set(false);
  }

  save(): void {
    if (this.form.invalid) return;
    this.notice.emit('');
    this.error.emit('');
    const raw = this.form.getRawValue();
    const parseList = (csv: string) => csv.split(/[\n,]+/).map(s => s.trim()).filter(Boolean);
    const configKeys: Record<string, boolean> = {};
    for (const entry of parseList(raw.configKeysCsv)) {
      const [k, flag] = entry.split(':').map(s => s.trim());
      if (k) configKeys[k] = flag === 'secret' || flag === 'true';
    }

    this.auth
      .upsertAdminApp({
        id: raw.id.trim().toLowerCase(),
        clientId: raw.clientId.trim() || null,
        clientSecret: raw.clientSecret.trim() || null,
        displayName: raw.displayName.trim(),
        description: raw.description.trim(),
        category: raw.category.trim(),
        icon: raw.icon.trim(),
        tone: raw.tone,
        status: raw.status,
        launchUrl: raw.launchUrl.trim(),
        settingsRoute: raw.settingsRoute.trim() || null,
        backChannelLogoutUri: raw.backChannelLogoutUri.trim() || null,
        redirectUris: parseList(raw.redirectUrisCsv),
        postLogoutRedirectUris: parseList(raw.postLogoutRedirectUrisCsv),
        configKeys,
        isEnabled: raw.isEnabled,
        sortOrder: Number(raw.sortOrder)
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.notice.emit('Application saved and synced.');
          this.closeModal();
          this.load();
        },
        error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save application.')
      });
  }

  remove(id: string): void {
    this.auth.deleteAdminApp(id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Application removed.');
        this.load();
      }
    });
  }
}
