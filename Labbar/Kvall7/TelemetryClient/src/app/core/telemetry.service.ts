import { Injectable, OnDestroy, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { firstValueFrom } from 'rxjs';
import { AppConfig } from './app-config';
import { Reading, mergeReadings, toReading } from './reading-store';

export type ConnectionStatus = 'connecting' | 'live' | 'reconnecting' | 'offline';

/**
 * Historik från API:t + live från SignalR, sammanslagna till en sorterad lista utan dubbletter.
 *
 * Ordningen är viktig: vi ansluter till SignalR FÖRST och hämtar historiken sedan. Då kan inget
 * mätvärde falla mellan stolarna. De som kommer i båda flödena slås ihop på (deviceId, seq).
 * Efter en återanslutning hämtas historiken igen för att fylla luckan.
 */
@Injectable({ providedIn: 'root' })
export class TelemetryService implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly config = inject(AppConfig);

  private hub?: HubConnection;
  private started = false;

  /** Hur många timmar bakåt grafen visar. */
  readonly historyHours = 6;

  readonly readings = signal<Reading[]>([]);
  readonly status = signal<ConnectionStatus>('connecting');
  readonly error = signal<string | null>(null);
  readonly latest = computed(() => this.readings().at(-1) ?? null);
  readonly devices = computed(() => [...new Set(this.readings().map((r) => r.deviceId))].sort());

  async start(): Promise<void> {
    if (this.started) return;
    this.started = true;

    this.hub = new HubConnectionBuilder()
      // withCredentials: false - vi använder inga cookies. Med true kräver webbläsaren Access-Control-Allow-Credentials
      // från funktionen och negotiate slutar med "Failed to fetch".
      .withUrl(this.config.hubUrl(), { withCredentials: false })
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => Math.min(30_000, 1000 * 2 ** ctx.previousRetryCount) })
      .configureLogging(LogLevel.Warning)
      .build();

    // Metodnamnet "reading" måste matcha SignalRMessageAction("reading") i consumer-funktionen.
    this.hub.on('reading', (raw: unknown) => {
      const r = toReading(raw);
      if (r) this.add([r]);
    });
    this.hub.onreconnecting(() => this.status.set('reconnecting'));
    this.hub.onreconnected(() => {
      this.status.set('live');
      void this.loadHistory();
    });
    this.hub.onclose(() => this.status.set('offline'));

    await this.connect();
    await this.loadHistory();
  }

  private async connect(): Promise<void> {
    if (!this.hub) return;
    try {
      await this.hub.start();
      this.status.set('live');
    } catch (e) {
      this.status.set('offline');
      this.error.set(`Kunde inte ansluta till realtidstjänsten: ${describe(e)}`);
      // Försök igen. withAutomaticReconnect gäller bara efter en lyckad första anslutning.
      setTimeout(() => {
        if (this.hub?.state === HubConnectionState.Disconnected) void this.connect();
      }, 5000);
    }
  }

  async loadHistory(): Promise<void> {
    const from = new Date(Date.now() - this.historyHours * 3600_000).toISOString();
    try {
      const history = await firstValueFrom(
        this.http.get<Reading[]>(`${this.config.apiBaseUrl()}/api/telemetry`, { params: { from, limit: 5000 } }),
      );
      this.add(history);
      this.error.set(null);
    } catch (e) {
      this.error.set(`Kunde inte hämta historik: ${describe(e)}`);
    }
  }

  private add(incoming: Reading[]): void {
    this.readings.update((current) => mergeReadings(current, incoming));
  }

  ngOnDestroy(): void {
    void this.hub?.stop();
  }
}

function describe(e: unknown): string {
  return e instanceof Error ? e.message : String(e);
}
