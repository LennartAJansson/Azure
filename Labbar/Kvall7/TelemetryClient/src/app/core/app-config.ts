import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

export interface AppConfigData {
  /** TelemetryApi (App Service), t.ex. https://app-azkurs-xxxx.azurewebsites.net */
  apiBaseUrl: string;
  /** Funktionsappens /api, där negotiate finns, t.ex. https://func-azkurs-xxxx.azurewebsites.net/api */
  hubUrl: string;
}

/**
 * Runtime-konfiguration: samma bygge i alla miljöer.
 * config.json hämtas vid start och skrivs över av 02-deploy-client.ps1.
 */
@Injectable({ providedIn: 'root' })
export class AppConfig {
  private readonly http = inject(HttpClient);
  private readonly data = signal<AppConfigData>({ apiBaseUrl: '', hubUrl: '' });

  readonly apiBaseUrl = () => this.data().apiBaseUrl.replace(/\/+$/, '');
  readonly hubUrl = () => this.data().hubUrl.replace(/\/+$/, '');

  async load(): Promise<void> {
    const cfg = await firstValueFrom(this.http.get<AppConfigData>('config.json'));
    this.data.set(cfg);
  }
}
