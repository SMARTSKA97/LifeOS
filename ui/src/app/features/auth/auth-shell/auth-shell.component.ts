import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { portalOrigin } from '../../../../portal-origin';
import { ThemeService } from '../../../core/services/theme.service';

@Component({
  selector: 'lifeos-auth-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auth-shell.component.html'
})
export class AuthShellComponent {
  readonly theme = inject(ThemeService);
  readonly headline = input('One account.\nEvery connected app.');
  readonly subtitle = input('Sign in once and open Finplanner from your LifeOS workspace.');
  readonly portalUrl = portalOrigin ? `${portalOrigin}/` : 'http://localhost:5150/';
}
