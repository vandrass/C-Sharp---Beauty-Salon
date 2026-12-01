import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { catchError, map, of } from 'rxjs';

interface TableCount {
  table: string;
  legacy: number;
  imported: number;
  matched: number;
  alreadyImported: number;
  skipped: number;
}

interface MonthRevenue {
  month: string;
  legacy: number;
  imported: number;
  difference: number;
}

interface ImportIssue {
  table: string;
  key: string;
  kind: 'skipped' | 'adjusted' | 'info';
  message: string;
}

export interface ImportReport {
  source: string;
  startedAt: string;
  tables: TableCount[];
  revenue: MonthRevenue[];
  issues: ImportIssue[];
  legacyRevenue: number;
  importedRevenue: number;
  balanced: boolean;
}

const TABLE_LABELS: Record<string, string> = {
  services: 'Services',
  employees: 'Staff',
  customers: 'Customers',
  timetable: 'Appointments',
  checks: 'Receipts',
};

/** Reconciliation of the latest import from the old app (ADR 0010). The import itself runs from the command line. */
@Component({
  selector: 'app-data-import-panel',
  imports: [DatePipe, DecimalPipe, MatCardModule, MatIconModule],
  template: `
    <mat-card appearance="outlined" class="import">
      <h2>Data import from the old app</h2>
      @if (report(); as r) {
        <p class="import__status" [class.import__status--ok]="r.balanced">
          <mat-icon inline>{{ r.balanced ? 'check_circle' : 'warning' }}</mat-icon>
          {{
            r.balanced
              ? 'Balanced: everything was imported and revenue matches.'
              : 'Needs review: see skipped rows below.'
          }}
        </p>
        <p class="muted">{{ r.source }} · {{ r.startedAt | date: 'd MMM y, HH:mm' }}</p>

        <table class="import-table">
          <thead>
            <tr>
              <th scope="col">Data</th>
              <th scope="col" class="num">Old app</th>
              <th scope="col" class="num">In the new app</th>
              <th scope="col" class="num">Skipped</th>
            </tr>
          </thead>
          <tbody>
            @for (t of r.tables; track t.table) {
              <tr>
                <td>{{ label(t.table) }}</td>
                <td class="num">{{ t.legacy }}</td>
                <td class="num">{{ t.imported + t.matched + t.alreadyImported }}</td>
                <td class="num" [class.import__bad]="t.skipped > 0">{{ t.skipped }}</td>
              </tr>
            }
          </tbody>
        </table>

        <h3>Receipts by month</h3>
        <table class="import-table">
          <thead>
            <tr>
              <th scope="col">Month</th>
              <th scope="col" class="num">Old app</th>
              <th scope="col" class="num">New app</th>
              <th scope="col" class="num">Difference</th>
            </tr>
          </thead>
          <tbody>
            @for (m of r.revenue; track m.month) {
              <tr>
                <td>{{ m.month }}</td>
                <td class="num">{{ m.legacy | number: '1.2-2' }}</td>
                <td class="num">{{ m.imported | number: '1.2-2' }}</td>
                <td class="num" [class.import__bad]="m.difference !== 0">
                  {{ m.difference | number: '1.2-2' }}
                </td>
              </tr>
            }
          </tbody>
        </table>

        @if (problems().length) {
          <h3>To review</h3>
          <ul class="import-issues">
            @for (i of problems(); track $index) {
              <li>
                <span
                  class="pill"
                  [class.pill--open]="i.kind === 'skipped'"
                  [class.pill--partial]="i.kind === 'adjusted'"
                  >{{ i.kind }}</span
                >
                <span>{{ label(i.table) }} {{ i.key }}: {{ i.message }}</span>
              </li>
            }
          </ul>
        }
      } @else {
        <p class="muted">
          No import yet. Moving from the old desktop app is a one-time step run by an administrator;
          see the go-live runbook (docs/go-live.md). The result appears here.
        </p>
      }
    </mat-card>
  `,
  styles: `
    .import {
      padding: 16px 20px 20px;
    }
    h2 {
      font: var(--mat-sys-title-medium);
      margin: 0 0 12px;
    }
    h3 {
      font: var(--mat-sys-title-small);
      margin: 16px 0 8px;
    }
    .import__status {
      display: flex;
      flex-direction: row;
      align-items: center;
      gap: 6px;
      margin: 0 0 4px;
      color: var(--mat-sys-error);
      font: var(--mat-sys-title-small);
    }
    .import__status--ok {
      color: color-mix(in srgb, #2e7d32 80%, var(--mat-sys-on-surface));
    }
    .import-table {
      width: 100%;
      border-collapse: collapse;
    }
    .import-table th,
    .import-table td {
      padding: 6px 4px;
      text-align: left;
      border-bottom: 1px solid var(--mat-sys-outline-variant);
    }
    .import-table th {
      font: var(--mat-sys-label-medium);
      color: var(--mat-sys-on-surface-variant);
    }
    .import-table .num {
      text-align: right;
      font-variant-numeric: tabular-nums;
    }
    .import__bad {
      color: var(--mat-sys-error);
      font-weight: 600;
    }
    .import-issues {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .import-issues li {
      display: flex;
      flex-direction: row;
      gap: 8px;
      align-items: baseline;
      padding: 6px 0;
      border-bottom: 1px solid var(--mat-sys-outline-variant);
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DataImportPanel {
  readonly report = toSignal(
    inject(HttpClient)
      .get<ImportReport>('/api/v1/settings/data-import', { observe: 'response' })
      .pipe(
        map((r) => (r.status === 204 ? null : r.body)),
        catchError(() => of(null)),
      ),
    { initialValue: null },
  );

  /** Info notes (salon details, old logins) are in the CLI report; here only what needs a decision. */
  readonly problems = computed(() => this.report()?.issues.filter((i) => i.kind !== 'info') ?? []);

  label(table: string): string {
    return TABLE_LABELS[table] ?? table;
  }
}
