import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { AppComponent } from './app/app';
import { portalOrigin } from './portal-origin';

const previewPath = location.pathname.replace(/\/+$/, '');
if (
  portalOrigin &&
  (previewPath === '/apps' ||
    previewPath === '/login' ||
    previewPath === '/register' ||
    previewPath === '/forgot-password' ||
    previewPath === '/reset-password' ||
    previewPath === '/finance' ||
    previewPath.startsWith('/finance/'))
) {
  location.replace(
    portalOrigin +
      (previewPath === '/login' ||
      previewPath === '/register' ||
      previewPath === '/forgot-password' ||
      previewPath === '/reset-password'
        ? '/apps'
        : location.pathname + location.search)
  );
} else {
  bootstrapApplication(AppComponent, appConfig);
}
