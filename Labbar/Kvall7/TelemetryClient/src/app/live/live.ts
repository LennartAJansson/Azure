import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { TelemetryService } from '../core/telemetry.service';
import { LineChart } from './line-chart';
import { Reading } from '../core/reading-store';

@Component({
  selector: 'app-live',
  imports: [LineChart, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './live.html',
  styleUrl: './live.css',
})
export class Live implements OnInit {
  protected readonly telemetry = inject(TelemetryService);

  protected readonly temperature = (r: Reading) => r.temperatureC;
  protected readonly pressure = (r: Reading) => r.pressureHpa;
  protected readonly humidity = (r: Reading) => r.humidityPct;

  protected readonly statusText = {
    connecting: 'Ansluter…',
    live: 'Live',
    reconnecting: 'Återansluter…',
    offline: 'Offline',
  } as const;

  ngOnInit(): void {
    void this.telemetry.start();
  }
}
