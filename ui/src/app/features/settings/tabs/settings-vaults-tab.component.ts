import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService, type MaskedAppConfigItem, type OnboardedApp } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-settings-vaults-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SpotlightDirective],
  template: `
    @if (appsWithConfig().length === 0) {
      <article class="pub-tile w4" appSpotlight style="--tile:#38bdf8">
        <h2 class="pub-h3">No Configurable App Vaults</h2>
        <p>Connected applications with per-user vault keys (like HealthOS Intervals.icu API key) will appear here automatically.</p>
      </article>
    } @else {
      <div class="pub-bento topics-bento">
        @for (app of appsWithConfig(); track app.id) {
          <article class="pub-tile w3" appSpotlight style="--tile:#38bdf8">
            <div class="card-top">
              <span class="feature-icon" [class]="app.tone"><i class="pi" [class]="app.icon" aria-hidden="true"></i></span>
              <span class="status is-soon">{{ app.displayName }} Vault</span>
            </div>
            <div class="flex flex-wrap items-center justify-between gap-2 mb-1">
              <h2 class="pub-h3">{{ app.displayName }} Credentials</h2>
              @if (isExternalUrl(app.launchUrl)) {
                <a class="text-link text-xs" [href]="app.launchUrl">Open app <i class="pi pi-arrow-up-right" aria-hidden="true"></i></a>
              }
            </div>
            <p class="mb-4">Encrypted at rest in LifeOS and scoped exclusively to {{ app.displayName }}.</p>

            <div class="settings-form">
              @for (entry of configEntries(app); track entry.key) {
                <div class="rounded-xl border border-[var(--line)] p-3 bg-[var(--bg)]">
                  <div class="flex flex-wrap items-center justify-between gap-2 mb-1.5">
                    <label class="text-sm font-semibold m-0" [for]="draftKey(app.id, entry.key)">
                      {{ formatKeyLabel(entry.key) }}
                    </label>
                    @if (maskedValue(app.id, entry.key); as currentVal) {
                      <span class="saved-pill">Saved: {{ currentVal }}</span>
                    }
                  </div>
                  <input
                    [id]="draftKey(app.id, entry.key)"
                    [type]="entry.isSecret ? 'password' : 'text'"
                    [value]="appDrafts()[draftKey(app.id, entry.key)] || ''"
                    (input)="setAppDraft(app.id, entry.key, $any($event.target).value)"
                    [placeholder]="entry.isSecret ? 'Enter new secret value' : 'Enter value'"
                    autocomplete="off">
                  <div class="step-actions" style="margin-top:8px">
                    <button class="button button-primary" type="button" (click)="saveAppKey(app.id, entry.key)">Save</button>
                    @if (maskedValue(app.id, entry.key)) {
                      <button class="button button-secondary" type="button" (click)="removeConfig(app.id, entry.key)">Clear</button>
                    }
                  </div>
                </div>
              }
            </div>
          </article>
        }
      </div>
    }
  `
})
export class SettingsVaultsTabComponent {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly apps = input<OnboardedApp[]>([]);
  readonly notice = output<string>();
  readonly error = output<string>();

  readonly appConfigs = signal<Record<string, MaskedAppConfigItem[]>>({});
  readonly appDrafts = signal<Record<string, string>>({});
  readonly appsWithConfig = computed(() =>
    this.apps().filter(a => a.configKeys && Object.keys(a.configKeys).length > 0)
  );

  constructor() {
    effect(() => {
      for (const app of this.appsWithConfig()) {
        if (!this.appConfigs()[app.id]) {
          this.loadConfigsForApp(app.id);
        }
      }
    });
  }

  private loadConfigsForApp(appId: string): void {
    this.auth.getAppConfig(appId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.appConfigs.update(map => ({ ...map, [appId]: res.items })),
      error: () => {}
    });
  }

  configEntries(app: OnboardedApp): Array<{ key: string; isSecret: boolean }> {
    return Object.entries(app.configKeys ?? {}).map(([key, isSecret]) => ({ key, isSecret }));
  }

  formatKeyLabel(key: string): string {
    return key
      .split('_')
      .map(part => (part.toLowerCase() === 'api' || part.toLowerCase() === 'id' ? part.toUpperCase() : part.charAt(0).toUpperCase() + part.slice(1)))
      .join(' ');
  }

  isExternalUrl(url: string): boolean {
    return !!url && !url.startsWith('/');
  }

  draftKey(appId: string, key: string): string {
    return `${appId}:${key}`;
  }

  setAppDraft(appId: string, key: string, value: string): void {
    this.appDrafts.update(d => ({ ...d, [this.draftKey(appId, key)]: value }));
  }

  maskedValue(appId: string, key: string): string | null {
    return this.appConfigs()[appId]?.find(item => item.key === key)?.maskedValue ?? null;
  }

  saveAppKey(appId: string, key: string): void {
    const k = this.draftKey(appId, key);
    const val = (this.appDrafts()[k] ?? '').trim();
    if (!val) {
      this.error.emit(`Enter a value for ${this.formatKeyLabel(key)}.`);
      return;
    }
    this.notice.emit('');
    this.error.emit('');
    this.auth.saveAppConfig(appId, key, val).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.setAppDraft(appId, key, '');
        this.notice.emit(`Saved ${this.formatKeyLabel(key)} for ${appId}.`);
        this.loadConfigsForApp(appId);
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save setting.')
    });
  }

  removeConfig(appId: string, key: string): void {
    this.notice.emit('');
    this.error.emit('');
    this.auth.deleteAppConfig(appId, key).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Setting removed.');
        this.loadConfigsForApp(appId);
      },
      error: () => this.error.emit('Could not remove setting.')
    });
  }
}
