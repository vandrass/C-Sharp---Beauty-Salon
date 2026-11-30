import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

interface ReadyCard {
  icon: string;
  title: string;
  text: string;
  link: string;
  action: string;
}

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

  readonly ready: ReadyCard[] = [
    {
      icon: 'calendar_month',
      title: 'Calendar',
      text: "Today's appointments per staff member, live. Click a free time to book.",
      link: '/calendar',
      action: 'Open calendar',
    },
    {
      icon: 'receipt_long',
      title: 'Billing',
      text: 'Invoices with VAT, payments and PDF receipts.',
      link: '/billing',
      action: 'Open billing',
    },
    {
      icon: 'groups',
      title: 'Customers',
      text: 'Contact details, notes and search by name, phone or email.',
      link: '/customers',
      action: 'Open customers',
    },
    {
      icon: 'badge',
      title: 'Staff',
      text: 'Team members, weekly working hours and the services they perform.',
      link: '/staff',
      action: 'Open staff',
    },
    {
      icon: 'spa',
      title: 'Services',
      text: 'The service catalog: names, durations and prices.',
      link: '/services',
      action: 'Open services',
    },
  ];

  readonly upcoming: RoadmapCard[] = [
    {
      icon: 'bar_chart',
      title: 'Reports',
      text: 'Revenue per day, service and staff member.',
      sprint: 'Sprint 5',
    },
  ];
}
