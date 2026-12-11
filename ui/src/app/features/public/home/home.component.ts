import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';
import { RevealDirective, SpotlightDirective } from '../../../shared/directives/reveal.directive';
import { previewViews, type PreviewView } from '../../../../workspace-preview';

@Component({
  selector: 'lifeos-home',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './home.component.html'
})
export class HomeComponent {
  readonly appsHref = portalOrigin ? `${portalOrigin}/apps` : null;
  readonly previewViews = previewViews;
  readonly preview = signal<PreviewView>(previewViews[0]);

  readonly marquee = [
    ['pi-wallet', 'Finplanner · Live'],
    ['pi-heart', 'HealthOS · Coming Soon'],
    ['pi-compass', 'Habits & Focus · Exploring'],
    ['pi-sitemap', 'Independently Deployed'],
    ['pi-sparkles', 'One Seamless SSO'],
    ['pi-chart-line', 'Life Improvement Hub'],
    ['pi-comments', 'Shared Feedback'],
    ['pi-bolt', 'Endless Possibilities']
  ].flatMap(item => [item, item]);

  readonly bars = [38, 56, 48, 72, 66, 84, 76, 94];

  readonly architectureSteps = [
    { step: '1 · One Hub', title: 'Single Entry', body: 'Start at LifeOS with one account—no juggling separate logins across life tools.' },
    { step: '2 · Separate Apps', title: 'Independent Deploys', body: 'Finplanner, HealthOS, and future apps each run and evolve independently.' },
    { step: '3 · Quiet SSO', title: 'Seamless Handoff', body: 'Open any connected app via OAuth 2.1 + S256 PKCE without re-typing passwords.' },
    { step: '4 · Owned Data', title: 'Clean Boundaries', body: 'Every app owns its own database and integrations while sharing one calm launcher.' },
    { step: '5 · Your OS', title: 'Endless Growth', body: 'Add new life pillars as your goals evolve—from money to health to daily focus.' }
  ] as const;

  readonly lifePillars = [
    { name: 'Finplanner', detail: 'Real available cash, cards, EMIs & splits', status: 'Live', tone: '#10b981', icon: 'pi-wallet', active: true },
    { name: 'HealthOS', detail: 'Workouts, recovery & Intervals.icu', status: 'Coming Soon', tone: '#38bdf8', icon: 'pi-heart', active: false },
    { name: 'Focus & Habits', detail: 'Daily rituals, routines & reflection', status: 'Exploring', tone: '#818cf8', icon: 'pi-compass', active: false },
    { name: 'Shared Feedback', detail: 'Ideas & issues across every app', status: 'Coming Soon', tone: '#f59e0b', icon: 'pi-comments', active: false }
  ] as const;

  readonly faqs = [
    {
      q: 'What is LifeOS?',
      a: 'LifeOS is a unified personal operating system designed to bring every area of life improvement—finance, health, habits, and beyond—into one calm hub.'
    },
    {
      q: 'Is LifeOS a security product?',
      a: 'No. SSO is simply the bridge that connects your apps seamlessly. The mission of LifeOS is helping you build a better life across finance, health, and future pillars without login friction.'
    },
    {
      q: 'Why are Finplanner and HealthOS deployed separately?',
      a: 'Each life domain has deep, specialized needs. Deploying Finplanner, HealthOS, and upcoming modules independently keeps each app fast, focused, and easy to evolve without creating a bloated monolith.'
    },
    {
      q: 'What works right now?',
      a: 'Finplanner is live and connected today—covering accounts, credit cards, EMIs, budgets, and splits. HealthOS is next on the roadmap, with more life modules planned.'
    },
    {
      q: 'Do apps mix my financial and health data?',
      a: 'No. Each app maintains its own database and permissions. Cross-life insights in the future will always be opt-in.'
    },
    {
      q: 'How do I get started?',
      a: 'Create a single LifeOS account, verify your email, and launch Finplanner from My Apps. Every upcoming LifeOS app will automatically work with that same account.'
    }
  ] as const;
}
