import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';

@Component({
  selector: 'lifeos-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  templateUrl: './footer.component.html'
})
export class FooterComponent {
  readonly feedbackUrl = `${portalOrigin}/finance/feedback`;
}
