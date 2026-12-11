import { DestroyRef, Injectable, inject, signal } from '@angular/core';

const THEME_STORAGE_KEY = 'lifeos-theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly destroyRef = inject(DestroyRef);
  readonly dark = signal(false);

  constructor() {
    const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
    const saved = this.readSavedTheme();
    this.apply(saved ? saved === 'dark' : mediaQuery.matches);

    const onMediaChange = (event: MediaQueryListEvent) => {
      if (!this.readSavedTheme()) {
        this.apply(event.matches);
      }
    };
    mediaQuery.addEventListener('change', onMediaChange);
    this.destroyRef.onDestroy(() => mediaQuery.removeEventListener('change', onMediaChange));
  }

  toggle(): void {
    const nextDark = !this.dark();
    this.apply(nextDark);
    try {
      localStorage.setItem(THEME_STORAGE_KEY, nextDark ? 'dark' : 'light');
    } catch {
      // Theme can still toggle in memory when storage is unavailable.
    }
  }

  private readSavedTheme(): string | null {
    try {
      return localStorage.getItem(THEME_STORAGE_KEY);
    } catch {
      return null;
    }
  }

  private apply(dark: boolean): void {
    this.dark.set(dark);
    document.documentElement.dataset['theme'] = dark ? 'dark' : 'light';
  }
}
