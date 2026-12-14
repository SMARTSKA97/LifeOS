import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService, type OnboardedApp } from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-apps',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './apps.component.html'
})
export class AppsComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly apps = signal<OnboardedApp[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');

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
}
