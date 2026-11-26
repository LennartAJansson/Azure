import { Component } from '@angular/core';
import { Live } from './live/live';

@Component({
  selector: 'app-root',
  imports: [Live],
  template: `
    <header>
      <h1>Barometer – live</h1>
      <p>Sensor → Azure Functions → Service Bus → SQL + SignalR → webbläsare</p>
    </header>
    <main><app-live /></main>
  `,
  styles: `
    header { padding: 16px 24px 0; }
    h1 { margin: 0; font-size: 1.5rem; }
    header p { margin: 4px 0 0; color: var(--muted); font-size: 0.9rem; }
    main { padding: 16px 24px 24px; }
  `,
})
export class App {}
