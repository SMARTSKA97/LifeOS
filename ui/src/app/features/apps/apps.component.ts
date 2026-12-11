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

  private readonly fallbackApps: OnboardedApp[] = [
    {
      id: 'finplanner',
      displayName: 'Finplanner',
      description: 'Manage accounts, credit cards, EMIs, budgets, and shared splits with real-available-cash clarity.',
      category: 'Finance',
      icon: 'pi-wallet',
      tone: 'mint',
      status: 'Available',
      launchUrl: '/finance'
    },
    {
      id: 'healthos',
      displayName: 'HealthOS',
      description: 'Track training, recovery, sleep, and wellness in a dedicated app with Intervals.icu integration.',
      category: 'Health',
      icon: 'pi-heart',
      tone: 'sky',
      status: 'Coming Soon',
      launchUrl: '/settings',
      settingsRoute: '/settings'
    },
    {
      id: 'focus',
      displayName: 'Focus & Habits',
      description: 'Daily rituals, deep-work blocks, and reflection modules designed to turn goals into consistent action.',
      category: 'Productivity',
      icon: 'pi-compass',
      tone: 'violet',
      status: 'Exploring',
      launchUrl: '/insights'
    },
    {
      id: 'feedback',
      displayName: 'Shared Feedback Hub',
      description: 'Submit ideas, report issues, and follow progress across every connected LifeOS app.',
      category: 'Platform',
      icon: 'pi-comments',
      tone: 'amber',
      status: 'Coming Soon',
      launchUrl: '/feedback'
    }
  ];

  ngOnInit(): void {
    this.auth
      .getApps()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.apps.set(res.apps.length > 0 ? res.apps : this.fallbackApps);
          this.loading.set(false);
        },
        error: () => {
          this.apps.set(this.fallbackApps);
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
    return (
      url === '/settings' ||
      url === '/insights' ||
      url === '/roadmap' ||
      url === '/features' ||
      url === '/feedback'
    );
  }
}
