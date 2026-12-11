import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';
import { publicNavigation } from '../../../../public-pages';
import { ThemeService } from '../../services/theme.service';

@Component({
  selector: 'lifeos-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './header.component.html'
})
export class HeaderComponent {
  readonly theme = inject(ThemeService);
  readonly navigation = publicNavigation;
  readonly appsHref = portalOrigin ? `${portalOrigin}/apps` : null;
}
