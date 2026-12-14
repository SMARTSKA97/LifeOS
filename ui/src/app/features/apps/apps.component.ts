import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, HostListener, inject, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService, type OnboardedApp } from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';

const PINNED_KEY = 'lifeos-pinned-apps';
const RECENT_KEY = 'lifeos-recent-apps';

@Component({
  selector: 'lifeos-apps',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './apps.component.html'
})
export class AppsComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchBox');
  readonly apps = signal<OnboardedApp[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly query = signal('');
  readonly pinnedIds = signal<string[]>(this.readList(PINNED_KEY));
  readonly recentIds = signal<string[]>(this.readList(RECENT_KEY));

  readonly filteredApps = computed(() => {
    const q = this.query().trim().toLowerCase();
    const pinned = new Set(this.pinnedIds());
    const recent = this.recentIds();

    return this.apps()
      .filter(a =>
        !q ||
        a.displayName.toLowerCase().includes(q) ||
        a.category.toLowerCase().includes(q) ||
        a.description.toLowerCase().includes(q))
      .sort((a, b) => {
        const aPin = pinned.has(a.id) ? 0 : 1;
        const bPin = pinned.has(b.id) ? 0 : 1;
        if (aPin !== bPin) return aPin - bPin;

        const aRec = recent.indexOf(a.id);
        const bRec = recent.indexOf(b.id);
        if (aRec !== -1 || bRec !== -1) {
          if (aRec === -1) return 1;
          if (bRec === -1) return -1;
          return aRec - bRec;
        }
        return 0;
      });
  });

  ngOnInit(): void {
    this.auth
      .getApps()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.apps.set(res.apps);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Could not load connected applications.');
          this.loading.set(false);
        }
      });
  }

  @HostListener('window:keydown', ['$event'])
  onKeyDown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      this.searchInput()?.nativeElement.focus();
    }
  }

  isPinned(id: string): boolean {
    return this.pinnedIds().includes(id);
  }

  togglePin(id: string): void {
    const current = this.pinnedIds();
    const next = current.includes(id) ? current.filter(x => x !== id) : [id, ...current];
    this.pinnedIds.set(next);
    this.writeList(PINNED_KEY, next);
  }

  markLaunched(id: string): void {
    const next = [id, ...this.recentIds().filter(x => x !== id)].slice(0, 8);
    this.recentIds.set(next);
    this.writeList(RECENT_KEY, next);
  }

  isReadyToLaunch(app: OnboardedApp): boolean {
    return app.status === 'Available' || app.status === 'Live';
  }

  toneColor(tone: OnboardedApp['tone']): string {
    switch (tone) {
      case 'mint':
        return '#10b981';
      case 'sky':
        return '#38bdf8';
      case 'violet':
        return '#818cf8';
      case 'amber':
        return '#f59e0b';
    }
  }

  isInternalRoute(url: string): boolean {
    return url.startsWith('/');
  }

  private readList(key: string): string[] {
    try {
      const raw = localStorage.getItem(key);
      const parsed = raw ? JSON.parse(raw) : [];
      return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [];
    } catch {
      return [];
    }
  }

  private writeList(key: string, items: string[]): void {
    try {
      localStorage.setItem(key, JSON.stringify(items));
    } catch {
    }
  }
}
