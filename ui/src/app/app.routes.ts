import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    title: 'LifeOS · One sign-in for your apps',
    loadComponent: () => import('./features/public/home/home.component').then(m => m.HomeComponent)
  },
  {
    path: 'features',
    title: 'Features · LifeOS',
    data: { path: '/features' },
    loadComponent: () =>
      import('./features/public/public-topic-page/public-topic-page.component').then(m => m.PublicTopicPageComponent)
  },
  {
    path: 'security',
    title: 'Security · LifeOS',
    data: { path: '/security' },
    loadComponent: () =>
      import('./features/public/public-topic-page/public-topic-page.component').then(m => m.PublicTopicPageComponent)
  },
  {
    path: 'roadmap',
    title: 'Roadmap · LifeOS',
    loadComponent: () => import('./features/public/roadmap/roadmap.component').then(m => m.RoadmapComponent)
  },
  {
    path: 'insights',
    title: 'Insights · LifeOS',
    data: { path: '/insights' },
    loadComponent: () =>
      import('./features/public/public-topic-page/public-topic-page.component').then(m => m.PublicTopicPageComponent)
  },
  {
    path: 'about',
    title: 'About · LifeOS',
    data: { path: '/about' },
    loadComponent: () =>
      import('./features/public/public-topic-page/public-topic-page.component').then(m => m.PublicTopicPageComponent)
  },
  {
    path: 'apps',
    title: 'My apps · LifeOS',
    loadComponent: () => import('./features/apps/apps.component').then(m => m.AppsComponent)
  },
  {
    path: 'settings',
    title: 'Settings · LifeOS',
    loadComponent: () => import('./features/settings/settings.component').then(m => m.SettingsComponent)
  },
  {
    path: 'feedback',
    title: 'Feedback Hub · LifeOS',
    loadComponent: () => import('./features/feedback/feedback.component').then(m => m.FeedbackComponent)
  },
  {
    path: 'blog',
    title: 'Blog & Changelog · LifeOS',
    loadComponent: () => import('./features/public/blog/blog.component').then(m => m.BlogComponent)
  },
  {
    path: 'blog/:slug',
    title: 'Blog · LifeOS',
    loadComponent: () => import('./features/public/blog/blog.component').then(m => m.BlogComponent)
  },
  {
    path: 'admin',
    title: 'Admin · LifeOS',
    loadComponent: () => import('./features/admin/admin.component').then(m => m.AdminComponent)
  },
  {
    path: 'login',
    title: 'Sign in · LifeOS',
    data: { authShell: true },
    loadComponent: () => import('./features/auth/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'register',
    title: 'Create account · LifeOS',
    data: { authShell: true },
    loadComponent: () => import('./features/auth/register.component').then(m => m.RegisterComponent)
  },
  {
    path: 'forgot-password',
    title: 'Forgot password · LifeOS',
    data: { authShell: true },
    loadComponent: () => import('./features/auth/forgot-password.component').then(m => m.ForgotPasswordComponent)
  },
  {
    path: 'reset-password',
    title: 'Reset password · LifeOS',
    data: { authShell: true },
    loadComponent: () => import('./features/auth/reset-password.component').then(m => m.ResetPasswordComponent)
  },
  {
    path: '**',
    redirectTo: ''
  }
];
