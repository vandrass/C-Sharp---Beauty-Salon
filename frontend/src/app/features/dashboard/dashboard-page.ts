import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

interface RoadmapCard {
  icon: string;
  title: string;
  text: string;
  sprint: string;
}

@Component({
  selector: 'app-dashboard-page',
  imports: [MatCardModule, MatIconModule, MatButtonModule, RouterLink],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardPage {
  readonly user = inject(AuthService).currentUser;

  readonly upcoming: RoadmapCard[] = [
    {
      icon: 'calendar_month',
      title: "Today's appointments",
      text: 'Live calendar for the front desk.',
      sprint: 'Sprint 3',
    },
    {
      icon: 'groups',
      title: 'Customers',
      text: 'Profiles, visit history and notes.',
      sprint: 'Sprint 2',
    },
    {
      icon: 'receipt_long',
      title: 'Revenue today',
      text: 'Invoices, payments and receipts.',
      sprint: 'Sprint 4',
    },
  ];
}
