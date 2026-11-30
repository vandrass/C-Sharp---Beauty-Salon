import { Injectable, OnDestroy, signal } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { Observable, Subject } from 'rxjs';

interface CalendarChanged {
  dates: string[];
}

/**
 * Live calendar updates over SignalR. The auth cookie is sent automatically (same origin).
 * Reconnects on its own; `connected` drives the small "live" indicator in the UI.
 */
@Injectable({ providedIn: 'root' })
export class CalendarLive implements OnDestroy {
  private connection?: HubConnection;
  private readonly changes = new Subject<string[]>();
  private users = 0;

  readonly connected = signal(false);

  /** Dates (yyyy-MM-dd) whose appointments, hours or time off changed. */
  readonly changed$: Observable<string[]> = this.changes.asObservable();

  /** Reference-counted: the connection is open while at least one page needs it. */
  async start(): Promise<void> {
    this.users++;
    if (this.connection) {
      return;
    }
    this.connection = new HubConnectionBuilder()
      .withUrl('/hubs/calendar')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();
    this.connection.on('calendarChanged', (event: CalendarChanged) =>
      this.changes.next(event.dates),
    );
    this.connection.onreconnecting(() => this.connected.set(false));
    this.connection.onreconnected(() => {
      this.connected.set(true);
      this.changes.next([]); // missed events while offline: ask listeners to refresh
    });
    this.connection.onclose(() => this.connected.set(false));
    try {
      await this.connection.start();
      this.connected.set(true);
    } catch {
      this.connected.set(false); // the page still works; it just won't update live
    }
  }

  async stop(): Promise<void> {
    this.users = Math.max(0, this.users - 1);
    if (this.users === 0 && this.connection) {
      const connection = this.connection;
      this.connection = undefined;
      this.connected.set(false);
      if (connection.state !== HubConnectionState.Disconnected) {
        await connection.stop();
      }
    }
  }

  ngOnDestroy(): void {
    void this.connection?.stop();
  }
}
